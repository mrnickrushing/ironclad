// Sign in with Apple on Android through the stats worker: parked under the state, collected once with the secret.
// Run: node --test   (in Tools/stats-worker)
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "../worker.js";

const pair = await crypto.subtle.generateKey({ name: "RSASSA-PKCS1-v1_5", modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]), hash: "SHA-256" }, true, ["sign", "verify"]);
const jwk = await crypto.subtle.exportKey("jwk", pair.publicKey);
const realFetch = globalThis.fetch;
globalThis.fetch = async (url, init) => String(url) === "https://appleid.apple.com/auth/keys"
  ? new Response(JSON.stringify({ keys: [{ kty: "RSA", kid: "k1", alg: "RS256", n: jwk.n, e: jwk.e }] })) : realFetch(url, init);

const u64 = b => Buffer.from(b).toString("base64url");
const sha = async t => u64(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t))));
async function token(claims) {
  const t = Math.floor(Date.now() / 1000);
  const head = u64(JSON.stringify({ alg: "RS256", kid: "k1" }));
  const body = u64(JSON.stringify({ iss: "https://appleid.apple.com", aud: "com.rushingtech.ironclad.signin", sub: "001122.abc.3344", iat: t, exp: t + 600, ...claims }));
  return head + "." + body + "." + u64(await crypto.subtle.sign("RSASSA-PKCS1-v1_5", pair.privateKey, new TextEncoder().encode(head + "." + body)));
}

const db = new DatabaseSync(":memory:");
db.exec(readFileSync(new URL("../schema.sql", import.meta.url), "utf8"));
const stmt = (sql, a = []) => ({ bind: (...b) => stmt(sql, b), first: async () => db.prepare(sql).get(...a) ?? null, all: async () => ({ results: db.prepare(sql).all(...a) }), run: async () => db.prepare(sql).run(...a) });
const env = { DB: { prepare: sql => stmt(sql) } };

const arrive = form => worker.fetch(new Request("https://x/apple/arrive", { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: new URLSearchParams(form).toString() }), env);
const collect = secret => worker.fetch(new Request("https://x/apple/collect", { method: "POST", body: JSON.stringify({ secret }) }), env);
const back = async res => new URL(/url=([^"]+)"/.exec(await res.text())[1].replace(/&amp;/g, "&").replace("ironclad://", "https://h/"));

test("an answer is parked, the link back holds only the state, and only the secret collects it", async () => {
  const secret = u64(crypto.getRandomValues(new Uint8Array(32)));
  const state = await sha(secret), idToken = await token({ nonce: await sha("nonce:" + secret) });
  const link = await back(await arrive({ state, id_token: idToken, code: "abc", user: JSON.stringify({ name: { firstName: "Bea" } }) }));
  assert.deepEqual([...link.searchParams.keys()], ["state"]);
  assert.equal((await collect(state)).status, 404, "the state alone collects nothing");
  const got = await collect(secret);
  assert.equal(got.status, 200);
  assert.deepEqual(await got.json(), { token: idToken, given: "Bea", keep: "" }, "no key set up: nothing to keep");
  assert.equal((await collect(secret)).status, 200, "a phone whose connection dropped can ask again");
});

test("forged, foreign or mismatched answers are refused", async () => {
  const secret = u64(crypto.getRandomValues(new Uint8Array(32))), state = await sha(secret);
  assert.equal((await back(await arrive({ state, id_token: await token({ aud: "com.rushingtech.ironclad" }) }))).searchParams.get("error"), "failed");
  const forged = (await token({})).replace(/\.[^.]+$/, "." + u64(new Uint8Array(256)));
  assert.equal((await back(await arrive({ state, id_token: forged }))).searchParams.get("error"), "failed");
  assert.equal((await back(await arrive({ state, error: "user_cancelled_authorize" }))).searchParams.get("error"), "cancelled");
  await arrive({ state, id_token: await token({ nonce: "someone-else" }) });
  assert.equal((await collect(secret)).status, 404, "a token whose nonce isn't this secret's");
  const real = await token({ nonce: await sha("nonce:" + secret) });
  await arrive({ state, id_token: real });
  assert.equal((await (await collect(secret)).json()).token, real, "an answer squatting on the state doesn't push the real one out");
  const odd = await back(await arrive({ state: "<b>", id_token: await token({}) }));
  assert.equal(odd.searchParams.get("state"), "");
});

test("Android sign-in: Apple's code becomes a refresh token for the phone, and /unlink {keep} revokes it", async () => {
  const ec = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign"]);
  const pem = Buffer.from(await crypto.subtle.exportKey("pkcs8", ec.privateKey)).toString("base64");
  Object.assign(env, { APPLE_TEAM: "TEAM123456", APPLE_KEY_ID: "KEY1234567", APPLE_KEY: `-----BEGIN PRIVATE KEY-----\n${pem}\n-----END PRIVATE KEY-----` });
  const asked = [];
  const before = globalThis.fetch;
  globalThis.fetch = async (url, init) => {
    const u = String(url);
    if (u.endsWith("/auth/token") || u.endsWith("/auth/revoke")) {
      const f = new URLSearchParams(init.body.toString());
      asked.push({ u, f });
      if (u.endsWith("/auth/revoke")) return new Response("", { status: f.get("token") === "r.keep-me.0123456789" ? 200 : 400 });
      if (f.get("code") === "good-code-1") return new Response(JSON.stringify({ refresh_token: "r.keep-me.0123456789", id_token: await token({}) }));
      if (f.get("code") === "other-user") return new Response(JSON.stringify({ refresh_token: "r.not-yours.012345678", id_token: await token({ sub: "someone.else" }) }));
      return new Response("{}", { status: 400 });
    }
    return before(url, init);
  };
  try {
    const run = async (code, extra = {}) => {
      const secret = u64(crypto.getRandomValues(new Uint8Array(32)));
      await arrive({ state: await sha(secret), id_token: await token({ nonce: await sha("nonce:" + secret), ...extra }), code });
      return (await (await collect(secret)).json()).keep;
    };
    assert.equal(await run("good-code-1"), "r.keep-me.0123456789");
    const trade = asked.find(a => a.u.endsWith("/auth/token"));
    assert.equal(trade.f.get("client_id"), "com.rushingtech.ironclad.signin");
    assert.equal(trade.f.get("redirect_uri"), "https://x/apple/arrive");
    assert.equal(JSON.parse(Buffer.from(trade.f.get("client_secret").split(".")[1], "base64url")).sub, "com.rushingtech.ironclad.signin");
    assert.equal(await run("other-user"), "", "a token for another Apple user is not kept");
    const cHash = u64(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode("good-code-1"))).slice(0, 16));
    assert.equal(await run("good-code-1", { c_hash: cHash }), "r.keep-me.0123456789", "the code the answer names");
    const spent = asked.length;
    assert.equal(await run("good-code-1", { c_hash: "not-this-code" }), "");
    assert.equal(asked.length, spent, "a code the signed answer doesn't name is never sent to Apple");
    assert.equal(await run("refused-code"), "", "Apple saying no still signs in, without a token");

    const unlink = body => worker.fetch(new Request("https://x/unlink", { method: "POST", body: JSON.stringify(body) }), env);
    const ok = await unlink({ keep: "r.keep-me.0123456789" });
    assert.equal(ok.status, 200);
    assert.equal(asked.at(-1).f.get("client_id"), "com.rushingtech.ironclad.signin");
    assert.equal((await unlink({ keep: "r.wrong-token.000000" })).status, 502);
    assert.equal((await unlink({ keep: "<x>" })).status, 422);
  } finally {
    globalThis.fetch = before;
    delete env.APPLE_TEAM; delete env.APPLE_KEY_ID; delete env.APPLE_KEY;
  }
});
