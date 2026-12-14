-- Sign in with Apple on Android: Apple's answer waits here (ten minutes at most) for the phone that asked for it.
-- `state` is the SHA-256 of a secret only that phone holds; the phone collects with the secret. Rows go after ten minutes.
-- Keyed by state and token, so an unrelated answer posted under the same state can't push the real one out.
CREATE TABLE IF NOT EXISTS apple_parcels (state TEXT NOT NULL, token TEXT NOT NULL, given TEXT NOT NULL DEFAULT '', nonce TEXT NOT NULL DEFAULT '', at INTEGER NOT NULL, PRIMARY KEY (state, token));
