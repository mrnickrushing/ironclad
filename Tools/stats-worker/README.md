# ironclad-stats

Ironclad's own statistics worker. The game (`Assets/Scripts/Game/App/PlayStats.cs`) sends batches of anonymous
events to `POST /ingest`; `worker.js` checks them and files them in the D1 table `signals` (`schema.sql`). There is no
way to read them over HTTP: ask D1 with wrangler.

Columns lifted out of each event's `data` for quick questions: `line` (the line being played), `mile` (mile of the run
in progress), `best_mile`, `lines_open`, `minutes` (played in all), `version`, `platform`, `model`. Everything sent is
in `data` as JSON. (TestFlight builds up to 8 wrote to the older `events` table, which is kept as it was.)

```bash
cd Tools/stats-worker
npx wrangler d1 execute ironclad-stats --remote --file schema.sql     # once: the table
npx wrangler deploy
npx wrangler d1 execute ironclad-stats --remote --command "SELECT best_mile / 10 * 10 AS miles, COUNT(DISTINCT device) FROM signals WHERE test = 0 AND name = 'Run.ended' GROUP BY 1 ORDER BY 1"
```

## Questions the 1.0.1 events answer

Every event carries `Player.cohort` (0-99, fixed per save), `Player.starter` (which way the Fireman's Pack test goes:
`later_day` or `first_boss`), `Player.pass` and `Player.adsWatched`.

```bash
Q() { npx wrangler d1 execute ironclad-stats --remote --command "$1"; }

# The Fireman's Pack test: offers shown and bought, by variant.
Q "SELECT json_extract(data,'$.\"Player.starter\"') AS variant,
          COUNT(DISTINCT CASE WHEN name='Offer.viewed' AND json_extract(data,'$.\"Offer.product\"')='ironclad.starter' THEN device END) AS shown,
          COUNT(DISTINCT CASE WHEN name='Purchase.completed' AND json_extract(data,'$.\"Purchase.product\"')='ironclad.starter' THEN device END) AS bought
   FROM signals WHERE test = 0 GROUP BY 1"

# Conductor's Pass economics: ads watched a day by players without it, against how many buy it.
Q "SELECT date(arrived) AS day, COUNT(*) AS ads, COUNT(DISTINCT device) AS watchers FROM signals
   WHERE test = 0 AND name = 'Ad.watched' GROUP BY 1 ORDER BY 1 DESC LIMIT 30"
Q "SELECT COUNT(DISTINCT device) FROM signals WHERE test = 0 AND name = 'Purchase.completed'
   AND json_extract(data,'$.\"Purchase.product\"') = 'ironclad.pass'"
# Pass price x buyers against (ads a day x ad revenue per ad x days played) for the same players before they bought:
# keep the $4.99 price and the benefit unless the ads given up are worth clearly more than what the pass brings.

# Which cards are taken (and at what rarity) - build variety.
Q "SELECT json_extract(data,'$.\"Card.id\"') AS card, COUNT(*) FROM signals WHERE test = 0 AND name = 'Card.taken' GROUP BY 1 ORDER BY 2 DESC"

# Shop offers seen against bought, by product.
Q "SELECT json_extract(data,'$.\"Offer.product\"') AS product, COUNT(*) FROM signals WHERE test = 0 AND name = 'Offer.viewed' GROUP BY 1"

# The tutorial: how many reach each step.
Q "SELECT n AS step, COUNT(DISTINCT device) FROM signals WHERE test = 0 AND name = 'Tutorial.step' GROUP BY 1 ORDER BY 1"

# Return rates: players seen again 1 and 7 days after their first day.
Q "WITH f AS (SELECT device, MIN(date(arrived)) AS d0 FROM signals WHERE test = 0 GROUP BY device)
   SELECT COUNT(*) AS players,
          SUM(EXISTS(SELECT 1 FROM signals e WHERE e.device = f.device AND date(e.arrived) = date(f.d0, '+1 day'))) AS day1,
          SUM(EXISTS(SELECT 1 FROM signals e WHERE e.device = f.device AND date(e.arrived) = date(f.d0, '+7 day'))) AS day7
   FROM f"
```

Other events: `Formation.used`, `Debrief.opened` (with the tip shown), `Ad.offered` / `Ad.unfinished` /
`Ad.skippedWithPass`.
