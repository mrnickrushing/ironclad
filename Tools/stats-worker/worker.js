// ironclad-stats: takes Ironclad's anonymous play statistics and files them in D1 (table `signals`, schema.sql).
//
//   POST /ingest   {"events": [{"name", "device", "sitting", "at", "test", "n", "data": {...}}, ...]}  (1-50 events)
//   GET  /ping     "ok"
//
// The game is Assets/Scripts/Game/App/PlayStats.cs. Nothing can be read back over HTTP (query with wrangler, see
// README.md) and nothing about the request itself (address, headers) is kept. A batch is filed whole or refused
// whole. Every night anything older than a year is cleared out (the privacy policy promises it).

const LIMITS = { bytes: 65536, events: 50, keys: 40, text: 160 };
const WORD = /^[A-Za-z][\w.-]{0,63}$/;
const DEVICE = /^[0-9a-f]{64}$/;
const COLUMNS = ["arrived", "made", "device", "sitting", "name", "test", "n", "line", "mile", "best_mile", "lines_open",
                 "minutes", "version", "platform", "model", "data"];
const INSERT = `INSERT INTO signals (${COLUMNS.join(", ")}) VALUES (${COLUMNS.map(() => "?").join(", ")})`;

const reply = (status, text) => new Response(text, { status, headers: { "content-type": "text/plain" } });

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    if (pathname === "/ping") return reply(200, "ok");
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
    const insert = env.DB.prepare(INSERT);
    await env.DB.batch(rows.map(r => insert.bind(...COLUMNS.map(c => r[c]))));
    return reply(200, String(rows.length));
  },

  async scheduled(_controller, env) {
    const cutoff = new Date(Date.now() - 365 * 86400 * 1000).toISOString();
    await env.DB.prepare("DELETE FROM signals WHERE arrived < ?").bind(cutoff).run();
    // Builds 8 and earlier wrote to the old events table; it empties itself the same way.
    await env.DB.prepare("DELETE FROM events WHERE received < ?").bind(cutoff).run().catch(() => {});
  },
};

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
