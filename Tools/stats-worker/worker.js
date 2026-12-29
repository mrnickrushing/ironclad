// ironclad-stats: takes Ironclad's anonymous play statistics and files them in D1 (table `signals`, schema.sql).
//
//   POST /ingest   {"events": [{"name", "device", "sitting", "at", "test", "n", "data": {...}}, ...]}  (1-50 events)
//   GET  /ping     "ok"
//   POST /erase    {"device": "<64 hex>"}   Delete account: every row that device sent goes, at once
//   POST /unlink   {"code": "<Apple authorization code>"}   Delete account: ends Sign in with Apple for the game (iPhone)
//                  {"keep": "<refresh token from /apple/collect>"}   the same for a sign-in made on Android
//   POST /apple/arrive   (form, from Apple)   Sign in with Apple on Android: Apple's answer, parked for the phone
//   POST /apple/collect  {"secret": "<43 chars>"}   the phone picks its answer up, once
//
// /unlink needs the secrets APPLE_TEAM, APPLE_KEY_ID and APPLE_KEY (the .p8's text) from a Sign in with Apple key
// that covers com.rushingtech.ironclad; without them it answers 501 and the game tells the player where to remove
// the app in iPhone Settings. The code is used once with Apple and nothing about it is kept.
//
// The game is Assets/Scripts/Game/App/PlayStats.cs. Nothing can be read back over HTTP (query with wrangler, see
// README.md) and nothing about the request itself (address, headers) is kept. A batch is filed whole or refused
// whole. Every night anything older than a year is cleared out (the privacy policy promises it).

const LIMITS = { bytes: 65536, events: 50, keys: 40, text: 160 };
const WORD = /^[A-Za-z][\w.-]{0,63}$/;
const DEVICE = /^[0-9a-f]{64}$/;
const COLUMNS = ["arrived", "made", "device", "sitting", "name", "test", "n", "line", "mile", "best_mile", "lines_open",
                 "minutes", "version", "platform", "model", "data"];
const INSERT = `INSERT INTO signals (${COLUMNS.join(", ")}) SELECT ${COLUMNS.map(() => "?").join(", ")} `;

const reply = (status, text) => new Response(text, { status, headers: { "content-type": "text/plain" } });

// All the games' servers share one Cloudflare account and its free daily allowance of database writes, so each game
// files at most a day's share (many times what its players send). Rows are numbered in the order they arrive: there is
// room while the last DAY_SHARE numbers reach back before today. Each insert checks it, so posts that overlap can't slip
// past. What doesn't fit is dropped with a 200: the game resends a refused batch at once, for as long as it is refused.
// shortcut: this table reuses the numbers of rows erased at its end, so erasing makes room again; count days in a table
// of their own if that is ever abused.
const DAY_SHARE = 3000;
const ROOM = `WHERE COALESCE((SELECT MAX(id) FROM signals), 0) < ${DAY_SHARE} ` +
  `OR (SELECT arrived FROM signals WHERE id > (SELECT MAX(id) FROM signals) - ${DAY_SHARE} ORDER BY id LIMIT 1) < ?`;

// Posts from one address: 30 a minute (GATE in wrangler.toml). The address is only counted inside Cloudflare's limiter
// for that minute; it is not stored.
const busy = async (req, env) => req.method === "POST" && env.GATE
  && !(await env.GATE.limit({ key: req.headers.get("cf-connecting-ip") || "" })).success;

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    if (pathname === "/ping") return reply(200, "ok");
    if (await busy(request, env)) return pathname === "/ingest" ? reply(200, "0") : reply(429, "slow down");
    if (pathname === "/apple/arrive") return arrive(request, env);
    if (pathname === "/apple/collect") return collect(request, env);
    if (pathname === "/erase" || pathname === "/unlink") {
      if (request.method !== "POST") return reply(405, "send a POST");
      const text = await request.text();
      if (text.length > 4096) return reply(413, "too big");
      let asked;
      try { asked = JSON.parse(text); } catch { return reply(400, "not JSON"); }
      if (asked === null || typeof asked !== "object") return reply(400, "not JSON");
      return pathname === "/erase" ? erase(asked, env) : typeof asked.keep === "string" ? unlinkWeb(asked, env) : unlink(asked, env);
    }
    if (pathname !== "/ingest") return reply(404, "nothing here");
    if (request.method !== "POST") return reply(405, "send a POST");

    const raw = await request.text();
    if (raw.length > LIMITS.bytes) return reply(413, "batch too big");
    let batch;
    try { batch = JSON.parse(raw); } catch { return reply(400, "not JSON"); }
    const list = batch && Array.isArray(batch.events) ? batch.events : null;
    if (!list || list.length < 1 || list.length > LIMITS.events) return reply(422, `send 1 to ${LIMITS.events} events`);

    const arrived = new Date().toISOString();
    const rows = [];
    for (const item of list) {
      const row = tidy(item, arrived);
      if (row.problem) return reply(422, row.problem);
      rows.push(row);
    }
    const insert = env.DB.prepare(INSERT + ROOM);
    await env.DB.batch(rows.map(r => insert.bind(...COLUMNS.map(c => r[c]), arrived.slice(0, 10))));
    return reply(200, String(rows.length));
  },

  async scheduled(_controller, env) {
    await env.DB.prepare("DELETE FROM apple_parcels WHERE at < ?").bind(Math.floor(Date.now() / 1000) - PARCEL_LIFE).run().catch(() => {});
    const cutoff = new Date(Date.now() - 365 * 86400 * 1000).toISOString();
    await env.DB.prepare("DELETE FROM signals WHERE arrived < ?").bind(cutoff).run();
    // Builds 8 and earlier wrote to the old events table; it empties itself the same way.
    await env.DB.prepare("DELETE FROM events WHERE received < ?").bind(cutoff).run().catch(() => {});
  },
};

// Delete account, the statistics half: the device id is a hash only that install ever knew, so naming it is the proof.
async function erase(asked, env) {
  if (typeof asked.device !== "string" || !DEVICE.test(asked.device)) return reply(422, "device");
  await env.DB.prepare("DELETE FROM signals WHERE device = ?").bind(asked.device).run();
  return reply(200, "erased");
}

// Delete account, the Apple half: trades the one-time code for a refresh token and has Apple revoke it, which takes
// the game off the player's "Sign in with Apple" list. 200 "unlinked", 501 when the key isn't set up, 502 if Apple says no.
const APP = "com.rushingtech.ironclad", APPLE = "https://appleid.apple.com";

async function unlink(asked, env) {
  if (typeof asked.code !== "string" || asked.code.length < 8 || asked.code.length > 1024) return reply(422, "code");
  if (!env.APPLE_TEAM || !env.APPLE_KEY_ID || !env.APPLE_KEY) return reply(501, "not set up");
  let secret;
  try { secret = await clientSecret(env, APP); } catch { return reply(501, "not set up"); }
  const traded = await fetch(APPLE + "/auth/token", form({ client_id: APP, client_secret: secret, code: asked.code, grant_type: "authorization_code" }));
  if (!traded.ok) return reply(502, "apple refused the code");
  const tokens = await traded.json().catch(() => null);
  if (!tokens || typeof tokens.refresh_token !== "string") return reply(502, "apple sent no token");
  const revoked = await fetch(APPLE + "/auth/revoke", form({ client_id: APP, client_secret: secret, token: tokens.refresh_token, token_type_hint: "refresh_token" }));
  return revoked.ok ? reply(200, "unlinked") : reply(502, "apple refused the revoke");
}

const form = fields => ({ method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: new URLSearchParams(fields) });

// Delete account for a sign-in made on Android: Apple's one-time code from that sign-in was traded at /apple/arrive
// for a refresh token, which only the phone has kept since. Revoking it takes the game off the player's list.
async function unlinkWeb(asked, env) {
  if (!/^[\w.-]{16,512}$/.test(asked.keep)) return reply(422, "keep");
  if (!env.APPLE_TEAM || !env.APPLE_KEY_ID || !env.APPLE_KEY) return reply(501, "not set up");
  let secret;
  try { secret = await clientSecret(env, WEB_ID); } catch { return reply(501, "not set up"); }
  const revoked = await fetch(APPLE + "/auth/revoke", form({ client_id: WEB_ID, client_secret: secret, token: asked.keep, token_type_hint: "refresh_token" }));
  return revoked.ok ? reply(200, "unlinked") : reply(502, "apple refused the revoke");
}

// At /apple/arrive: trades the code Apple sent with the answer (it lasts five minutes) for a refresh token, so a later
// Delete account on that phone can revoke it. Kept only when Apple's reply names the same user as the checked answer.
// "" when the key isn't set up or Apple says no; the sign-in goes ahead either way.
async function tradeWebCode(code, claims, origin, env) {
  if (typeof code !== "string" || code.length < 8 || code.length > 1024 || !env.APPLE_TEAM || !env.APPLE_KEY_ID || !env.APPLE_KEY) return "";
  // The signed answer names its code by hash (c_hash): a code posted beside someone else's answer isn't spent.
  if (claims.c_hash !== undefined) {
    const half = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(code))).slice(0, 16);
    if (btoa(String.fromCharCode(...half)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "") !== claims.c_hash) return "";
  }
  try {
    const traded = await fetch(APPLE + "/auth/token", form({ client_id: WEB_ID, client_secret: await clientSecret(env, WEB_ID), code,
      grant_type: "authorization_code", redirect_uri: origin + "/apple/arrive" }));
    if (!traded.ok) return "";
    const tokens = await traded.json();
    const keep = tokens && typeof tokens.refresh_token === "string" ? tokens.refresh_token : "";
    return keep && /^[\w.-]{16,512}$/.test(keep) && claimsOf(tokens.id_token).sub === claims.sub ? keep : "";
  } catch { return ""; }
}

// The short-lived ES256 token Apple wants as the client's password, signed with the .p8 key: `client` is the app on
// iPhone and the Services ID for a sign-in made on Android.
async function clientSecret(env, client) {
  const url64 = bytes => btoa(String.fromCharCode(...new Uint8Array(bytes))).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  const part = obj => url64(new TextEncoder().encode(JSON.stringify(obj)));
  const pem = String(env.APPLE_KEY).replace(/-----[A-Z ]+-----/g, "").replace(/\s+/g, "");
  const key = await crypto.subtle.importKey("pkcs8", Uint8Array.from(atob(pem), c => c.charCodeAt(0)), { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
  const at = Math.floor(Date.now() / 1000);
  const said = part({ alg: "ES256", kid: env.APPLE_KEY_ID }) + "." + part({ iss: env.APPLE_TEAM, iat: at, exp: at + 300, aud: APPLE, sub: client });
  const mark = await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, key, new TextEncoder().encode(said));
  return said + "." + url64(mark);
}

// ---- Sign in with Apple on Android ----
// Android has no Sign in with Apple of its own, so the game opens Apple's page in the browser for the Services ID below.
// The phone makes a secret and keeps it; Apple sees only state = SHA-256(secret) and nonce = SHA-256("nonce:" + secret).
// Apple posts its answer to /apple/arrive: the identity token is checked (Apple's signature, issuer, this Services ID,
// expiry) and parked under the state; the page then sends the browser back to the game through ironclad://pass?state=
// with nothing else in it. The game collects the token with the secret; the nonce inside must match it, so an answer
// from any other sign-in can't be collected. Apple's one-time code is traded for a refresh token that waits with the
// answer and goes to the phone with it (for Delete account, /unlink {"keep"}). Nothing else from Apple is kept.
const WEB_ID = "com.rushingtech.ironclad.signin", PARCEL_LIFE = 600;
const URL64 = /^[A-Za-z0-9_-]{43}$/;

async function arrive(request, env) {
  if (request.method !== "POST") return reply(405, "send a POST");
  const text = await request.text();
  if (text.length > 16384) return reply(413, "too big");
  const answer = new URLSearchParams(text);
  const state = URL64.test(answer.get("state") || "") ? answer.get("state") : "";
  await env.DB.prepare("DELETE FROM apple_parcels WHERE at < ?").bind(Math.floor(Date.now() / 1000) - PARCEL_LIFE).run();
  let outcome = "failed";
  if (answer.get("error") === "user_cancelled_authorize") outcome = "cancelled";
  else if (state && await appleSays(answer.get("id_token"))) {
    let given = "";
    try { given = String(JSON.parse(answer.get("user") || "{}").name?.firstName || "").slice(0, 40); } catch { given = ""; }
    const now = Math.floor(Date.now() / 1000);
    const claims = claimsOf(answer.get("id_token"));
    const keep = await tradeWebCode(answer.get("code"), claims, new URL(request.url).origin, env);
    // Apple posting the same answer twice: a token from either post is kept, whichever lands first.
    await env.DB.prepare("INSERT INTO apple_parcels (state, token, given, nonce, at, keep) VALUES (?, ?, ?, ?, ?, ?) "
      + "ON CONFLICT (state, token) DO UPDATE SET keep = excluded.keep WHERE apple_parcels.keep = ''")
      .bind(state, answer.get("id_token"), given, String(claims.nonce || ""), now, keep).run();
    outcome = "ok";
  }
  const back = "ironclad://pass?state=" + encodeURIComponent(state) + (outcome === "ok" ? "" : "&error=" + outcome);
  const safe = back.replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;");
  return new Response(`<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="refresh" content="0;url=${safe}"><title>Ironclad</title>
<style>body{margin:0;padding:72px 24px;background:#1d1712;color:#f3e6cf;font:18px Georgia,serif;text-align:center}a{display:inline-block;margin-top:18px;padding:14px 30px;border:2px solid #c99a4a;border-radius:6px;color:#f3e6cf;text-decoration:none;letter-spacing:1px}</style>
</head><body><p>All aboard&hellip; taking you back to Ironclad.</p><a href="${safe}">BACK TO IRONCLAD</a></body></html>`,
    { headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store", "referrer-policy": "no-referrer" } });
}

async function collect(request, env) {
  if (request.method !== "POST") return reply(405, "send a POST");
  const text = await request.text();
  if (text.length > 1024) return reply(413, "too big");
  let asked;
  try { asked = JSON.parse(text); } catch { return reply(400, "not JSON"); }
  if (!asked || typeof asked.secret !== "string" || !URL64.test(asked.secret)) return reply(422, "secret");
  const state = await digest64(asked.secret), nonce = await digest64("nonce:" + asked.secret);
  // Not deleted here: a phone whose connection dropped asks again with the same secret (which only it holds); rows go
  // after PARCEL_LIFE, at the next answer or the nightly sweep.
  const now = Math.floor(Date.now() / 1000);
  await env.DB.prepare("DELETE FROM apple_parcels WHERE at < ?").bind(now - PARCEL_LIFE).run();
  const rows = (await env.DB.prepare("SELECT token, given, at, keep FROM apple_parcels WHERE state = ? AND nonce = ? LIMIT 4").bind(state, nonce).all()).results || [];
  const parcel = rows.find(r => { const c = claimsOf(r.token); return c.nonce === nonce && c.exp > now - 60; });
  if (!parcel) return reply(404, "nothing waiting");
  return new Response(JSON.stringify({ token: parcel.token, given: parcel.given, keep: parcel.keep || "" }), { headers: { "content-type": "application/json", "cache-control": "no-store" } });
}

async function digest64(text) {
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
  return btoa(String.fromCharCode(...bytes)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

const unpad64 = seg => { const b = seg.replace(/-/g, "+").replace(/_/g, "/"); return Uint8Array.from(atob(b + "===".slice((b.length + 3) % 4)), c => c.charCodeAt(0)); };
const segment = seg => { try { return JSON.parse(new TextDecoder().decode(unpad64(seg))) || {}; } catch { return {}; } };
const claimsOf = jwt => segment(String(jwt).split(".")[1] || "");

// True when Apple signed this identity token for the Services ID and it hasn't expired.
let appleKeys = null, appleKeysAt = 0;
async function appleSays(jwt) {
  if (typeof jwt !== "string" || jwt.length > 4000) return false;
  const parts = jwt.split(".");
  if (parts.length !== 3) return false;
  const head = segment(parts[0]);
  const claims = claimsOf(jwt), now = Math.floor(Date.now() / 1000);
  if (head.alg !== "RS256" || claims.iss !== APPLE || claims.aud !== WEB_ID || !(claims.exp > now - 60) || typeof claims.sub !== "string") return false;
  for (let fresh = 0; fresh < 2; fresh++) {
    if (!appleKeys || fresh || Date.now() - appleKeysAt > 3600_000) {
      const got = await fetch(APPLE + "/auth/keys");
      if (!got.ok) return false;
      appleKeys = (await got.json()).keys || []; appleKeysAt = Date.now();
    }
    const jwk = appleKeys.find(k => k.kid === head.kid);
    if (!jwk) continue;
    const key = await crypto.subtle.importKey("jwk", { kty: "RSA", n: jwk.n, e: jwk.e, alg: "RS256", ext: true }, { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, false, ["verify"]);
    try { return await crypto.subtle.verify("RSASSA-PKCS1-v1_5", key, unpad64(parts[2]), new TextEncoder().encode(parts[0] + "." + parts[1])); }
    catch { return false; }
  }
  return false;
}

// One event: checked, trimmed, and the commonly asked-about fields lifted into their own columns.
function tidy(item, arrived) {
  if (item === null || typeof item !== "object" || Array.isArray(item)) return { problem: "an event must be an object" };
  if (typeof item.name !== "string" || !WORD.test(item.name)) return { problem: "event name" };
  if (typeof item.device !== "string" || !DEVICE.test(item.device)) return { problem: "device" };
  const given = item.data === undefined ? {} : item.data;
  if (given === null || typeof given !== "object" || Array.isArray(given)) return { problem: "data must be an object" };
  const names = Object.keys(given);
  if (names.length > LIMITS.keys) return { problem: "too many data fields" };
  const data = {};
  for (const key of names) {
    const value = given[key];
    if (!WORD.test(key)) return { problem: `data field ${JSON.stringify(key).slice(0, 40)}` };
    if (!["string", "number", "boolean"].includes(typeof value)) return { problem: "data values: text, numbers or true/false" };
    data[key] = typeof value === "string" ? value.slice(0, LIMITS.text) : value;
  }
  const whole = v => (Number.isFinite(Number.parseInt(v, 10)) ? Number.parseInt(v, 10) : null);
  const text = (v, n) => (typeof v === "string" ? v.slice(0, n) : null);
  return {
    arrived,
    made: text(item.at, 32),
    device: item.device,
    sitting: text(item.sitting, 64),
    name: item.name,
    test: item.test === true ? 1 : 0,
    n: typeof item.n === "number" && Number.isFinite(item.n) ? item.n : null,
    line: text(data["Game.line"], 40),
    mile: whole(data["Game.mile"]),
    best_mile: whole(data["Game.bestMile"]),
    lines_open: whole(data["Game.lines"]),
    minutes: whole(data["Game.minutesPlayed"]),
    version: text(data["App.version"], 24),
    platform: text(data["Device.platform"], 24),
    model: text(data["Device.model"], 48),
    data: JSON.stringify(data),
  };
}
