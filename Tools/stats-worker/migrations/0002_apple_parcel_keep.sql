-- Sign in with Apple on Android: the refresh token traded from Apple's one-time code waits with the answer (same ten
-- minutes) and goes to the phone, which sends it back to /unlink when the player deletes their account.
-- Only for a database made before this: schema.sql already has the column (applied there, this fails on a duplicate).
ALTER TABLE apple_parcels ADD COLUMN keep TEXT NOT NULL DEFAULT '';
