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
  assert.deepEqual(await got.json(), { token: idToken, given: "Bea" });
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
