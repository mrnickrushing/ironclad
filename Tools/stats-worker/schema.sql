-- ironclad-stats: one row per statistic the game sends (worker.js). Nothing that names a person: `device` is a
-- SHA-256 made on the phone from a random id, and no address or request detail is stored.
CREATE TABLE IF NOT EXISTS signals (
  id         INTEGER PRIMARY KEY,
  arrived    TEXT NOT NULL,      -- when the worker filed it (UTC, ISO 8601)
  made       TEXT,               -- when the phone made it
  device     TEXT NOT NULL,
  sitting    TEXT,               -- one play session
  name       TEXT NOT NULL,      -- e.g. Run.ended, Card.taken
  test       INTEGER NOT NULL,   -- 1 from TestFlight and debug builds
  n          REAL,               -- the event's number, if it has one
  line       TEXT,               -- the line being played
  mile       INTEGER,            -- mile of the run in progress
  best_mile  INTEGER,            -- best mile on any line
  lines_open INTEGER,
  minutes    INTEGER,            -- minutes played in all
  version    TEXT,
  platform   TEXT,
  model      TEXT,
  data       TEXT NOT NULL       -- every field sent, as JSON
);
CREATE INDEX IF NOT EXISTS signals_by_name ON signals (name, arrived);
CREATE INDEX IF NOT EXISTS signals_by_device ON signals (device, arrived);
CREATE TABLE IF NOT EXISTS apple_parcels (state TEXT NOT NULL, token TEXT NOT NULL, given TEXT NOT NULL DEFAULT '', nonce TEXT NOT NULL DEFAULT '', at INTEGER NOT NULL, keep TEXT NOT NULL DEFAULT '', PRIMARY KEY (state, token));
