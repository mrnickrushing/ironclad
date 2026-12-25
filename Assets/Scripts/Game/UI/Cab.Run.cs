using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>The run: hull, mile, scrip, a chip for every car along the bottom, the whistle; the station; the end.</summary>
    public sealed partial class Cab
    {
        sealed class Chip { public int Car; public Image Back, Plate; public Text Rung, Cost; public Button Buy; public Image BuyImg; }

        /// <summary>A wagon's gift in a few words: "+25% fire", "-33% hits", "gift wasted".</summary>
        static string GiftText(Gift g)
        {
            var parts = new List<string>();
            if (g.Haste > 1e-6) parts.Add("<color=#2E7D32>+" + Mathf.RoundToInt((float)g.Haste * 100) + "% fire</color>");
            if (g.Shield > 1e-6) parts.Add("<color=#1F5F8B>-" + Mathf.RoundToInt((float)g.Shield * 100) + "% hits</color>");
            if (g.Damage > 1e-6) parts.Add("<color=#C8501E>+" + Mathf.RoundToInt((float)g.Damage * 100) + "% dmg</color>");
            if (g.Wasted) parts.Add("<color=#C8321E>gift wasted</color>");
            return string.Join("  ", parts);
        }

        /// <summary>What a move would change, in a few words for the tag under a wagon.</summary>
        static string ChangeText(List<GiftChange> changes)
        {
            if (changes.Count == 0) return "<color=#7A5A40>no change</color>";
            var parts = new List<string>();
            foreach (var c in changes)
            {
                if (Math.Abs(c.Haste) > 1e-6) parts.Add((c.Haste > 0 ? "<color=#2E7D32>" : "<color=#C8321E>") + Short(c.Type) + " " + (c.Haste > 0 ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs((float)c.Haste) * 100) + "% fire</color>");
                if (Math.Abs(c.Shield) > 1e-6) parts.Add((c.Shield > 0 ? "<color=#1F5F8B>" : "<color=#C8321E>") + Short(c.Type) + " " + (c.Shield > 0 ? "-" : "+") + Mathf.RoundToInt(Mathf.Abs((float)c.Shield) * 100) + "% hits</color>");
                if (Math.Abs(c.Damage) > 1e-6) parts.Add((c.Damage > 0 ? "<color=#C8501E>" : "<color=#C8321E>") + Short(c.Type) + " " + (c.Damage > 0 ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs((float)c.Damage) * 100) + "% dmg</color>");
            }
            if (parts.Count > 2) parts = parts.GetRange(0, 2);
            return string.Join("\n", parts);
        }
        readonly List<Chip> _chips = new List<Chip>();
        Image _hullFill, _mileFill, _whistleFill; Text _hullText, _mileText, _scripText, _steelText, _gemText, _speedText, _hintText, _lineText;
        RectTransform _hullBar, _hint; Button _whistle; bool _whistleCalled; Color _whistleTint = Color.white;
        float _hullFlash;

        public void HullHit()
        {
            _hullFlash = 1;
            if (Time.unscaledTime - _lastHullBuzz > 0.6f) { _lastHullBuzz = Time.unscaledTime; Footplate.Tap(); }      // felt, but not a constant buzz
        }
        float _lastHullBuzz;

        /// <summary>From the second run on the depot has steel to bring home while the player is away: the moment to
        /// ask, once, whether the game may say so with a notification.</summary>
        void AfterRun() { if (S.State.runs >= 2) LineNotices.AskLeave(); }

        const float AutoCollectAfter = 12;
        Text _collectLabel; float _overAuto; double _triedJotted = -1;

        /// <summary>With AUTO on, a finished run collects itself after a few seconds and the train sets off again.</summary>
        void UpdateOver()
        {
            var s = S;
            if (!s.State.auto || !s.RunEnded || Holding || s.Practice) return;
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p != null && p.press.isPressed) _overAuto = AutoCollectAfter;      // someone is here: let them choose
            _overAuto -= Time.unscaledDeltaTime;
            if (_collectLabel != null) _collectLabel.text = "COLLECT  <size=28>" + Mathf.CeilToInt(Mathf.Max(0, _overAuto)) + "</size>";
            if (_overAuto <= 0 && s.CloseRun()) { Calliope.Play("claim", 0.6f); IroncladGame.Instance.Save(true); AfterRun(); }
        }

        static string Short(string type)
        {
            switch (type)
            {
                case "engine": return "ENGINE"; case "gatling": return "GATLING"; case "cannon": return "CANNON"; case "supply": return "SUPPLY"; case "rifle": return "SHARPS";
                case "armour": return "ARMOUR"; case "flame": return "FURNACE"; case "mortar": return "MORTAR"; case "repair": return "FITTERS"; default: return "DYNAMO";
            }
        }

        /// <summary>The picture of a car, from the model itself.</summary>
        static Image CarPicture(Transform parent, string type)
        {
            var img = Plates.Swatch("Pic", parent, Color.white);
            if (Consist.Instance != null) img.sprite = Consist.Instance.Icon(type);
            img.preserveAspect = true;
            return img;
        }

        void BuildRun()
        {
            var r = S.Run;
            // Hull, top left.
            // One slim row along the top, the middle of the screen left to the fight: hull, pause and speed at the left,
            // the mile and the leg's route in the centre, scrip and steel at the right.
            _hullBar = Bar(_face, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(430, 58), Plates.Green, out _hullFill);
            _hullText = Plates.Lettering("T", _hullBar.parent, "", 28, Color.white); _hullText.rectTransform.Spread(); _hullText.Inked(2f);

            // The mile, top centre.
            var ribbon = Plates.Nameboard("Mile", _face, Plates.Coral); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(330, 78));
            _mileText = Plates.Lettering("T", ribbon.transform, "", 38, Color.white); _mileText.rectTransform.Spread(); _mileText.rectTransform.offsetMin = new Vector2(34, 17); _mileText.rectTransform.offsetMax = new Vector2(-34, 0); _mileText.Inked(2.5f);
            Bar(_face, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(300, 14), Plates.Gold, out _mileFill);
            // Only when there is something to say: the boss's mile, a branch being ridden, the weekly trial.
            _lineText = Plates.Lettering("Line", _face, "", 22, Color.white); _lineText.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -152), new Vector2(760, 30)); _lineText.Inked(2f);

            // Scrip, steel and gems, top right.
            _scripText = Pill(_face, new Vector2(1, 1), new Vector2(-20, -14), 230, Plates.Art("coin"), Color.white, null, 62);
            _steelText = Pill(_face, new Vector2(1, 1), new Vector2(-262, -14), 220, Plates.Art("steel"), Color.white, null, 62);
            _gemText = Pill(_face, new Vector2(1, 1), new Vector2(-20, -84), 180, Plates.Art("gem"), Color.white, null, 62);
            _gemText.transform.parent.gameObject.SetActive(false);      // gems aren't spent while rolling: kept off the run's screen

            // Running speed and giving up, under them.
            var quit = Plates.Button("Quit", _face, "II", Plates.Off, AskRetire, 28); ((RectTransform)quit.transform).Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(462, -14), new Vector2(78, 62));
            var sp = Plates.Button("Speed", _face, "", Plates.Blue, CycleSpeed, 28); ((RectTransform)sp.transform).Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(548, -14), new Vector2(112, 62));
            _speedText = sp.GetComponentInChildren<Text>();

            // A chip for every car, in the order they stand on screen: the engine on the right.
            // They keep to the lane between the firebox (bottom left) and the whistle (bottom right).
            _chipsFaceW = _face.rect.width;
            int n = r.cars.Count; float w = Mathf.Min(184, ChipLane(_chipsFaceW) / n), x0 = ChipMid - (n - 1) * w / 2;
            _chipsTight = w < 150;      // a long train on a notched phone: the level loses its "Lv" so the name keeps its room
            var gifts = S.TrainGifts();
            for (int i = 0; i < n; i++)
            {
                int car = i; var c = r.cars[i];
                var chip = new Chip { Car = i };
                chip.Back = Plates.Painted("Chip", _face, "card", Color.white, 26);
                chip.Back.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x0 + (n - 1 - i) * w, 12), new Vector2(w - 8, 146));
                var pic = CarPicture(chip.Back.transform, c.type); pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 46), new Vector2(Mathf.Min(w - 24, 100), Mathf.Min(w - 24, 100)));
                float rungW = _chipsTight ? 30 : w * 0.3f, nameW = (w - 8) - 24 - rungW - 4;     // name and level side by side inside the chip, never over each other
                var name = Plates.Lettering("N", chip.Back.transform, Short(c.type), 22, Plates.Ink); name.rectTransform.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -40), new Vector2(nameW, 26)); name.alignment = TextAnchor.MiddleLeft;
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 14; name.resizeTextMaxSize = 22;
                chip.Rung = Plates.Lettering("L", chip.Back.transform, "", 22, Plates.Dim, TextAnchor.MiddleRight); chip.Rung.rectTransform.Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -40), new Vector2(rungW, 26));
                chip.Rung.resizeTextForBestFit = true; chip.Rung.resizeTextMinSize = 14; chip.Rung.resizeTextMaxSize = 22;
                Image plate; Bar(chip.Back.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(w - 30, 12), Plates.Blue, out plate); chip.Plate = plate;
                if (i == 0) plate.transform.parent.gameObject.SetActive(false);
                chip.Buy = Plates.Button("Buy", chip.Back.transform, "", Plates.Green, () => BuyField(car), 28);
                ((RectTransform)chip.Buy.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(w - 24, 56));
                chip.Cost = chip.Buy.GetComponentInChildren<Text>(); chip.BuyImg = chip.Buy.GetComponent<Image>();
                {
                    // The price is in scrip: its coin sits at the left of the button.
                    var coin = Plates.Swatch("Coin", chip.Buy.transform, Color.white); coin.sprite = Plates.Art("coin"); coin.preserveAspect = true; coin.raycastTarget = false;
                    coin.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(36, 36));
                    chip.Cost.rectTransform.offsetMin = new Vector2(chip.Cost.rectTransform.offsetMin.x + 34, chip.Cost.rectTransform.offsetMin.y);
                    chip.Cost.resizeTextForBestFit = true; chip.Cost.resizeTextMinSize = 16; chip.Cost.resizeTextMaxSize = 28;
                }
                chip.Buy.gameObject.AddComponent<HoldRepeat>().Tap = () => BuyField(car);
                // What its neighbours give it, over the chip.
                if (i > 0 && i - 1 < gifts.Length)
                {
                    string gt = GiftText(gifts[i - 1]);
                    if (gt.Length > 0)
                    {
                        var tag = Plates.Painted("Gift", chip.Back.transform, "plate", new Color(1, 1, 1, 0.92f), 20); tag.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(w - 8, 42));      // above the wagon's picture, not over it
                        var tl = Plates.Lettering("T", tag.transform, gt, 22, Plates.Ink); tl.rectTransform.Spread(); tl.rectTransform.offsetMin = new Vector2(10, 9); tl.rectTransform.offsetMax = new Vector2(-10, -5);      // clear of the bubble's lip
                        tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 12; tl.resizeTextMaxSize = 22; tl.verticalOverflow = VerticalWrapMode.Truncate;
                    }
                }
                _chips.Add(chip);
            }

            // The whistle, bottom right.
            _whistle = Plates.Button("Whistle", _face, "WHISTLE", Plates.Gold, SoundWhistle, 30); _whistleTint = _whistle.image.color;
            ((RectTransform)_whistle.transform).Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 14), new Vector2(184, 128));
            _whistleFill = Plates.Swatch("Cool", _whistle.transform, new Color(0.1f, 0.06f, 0.04f, 0.6f), true); _whistleFill.rectTransform.Spread(6);
            _whistleFill.type = Image.Type.Filled; _whistleFill.fillMethod = Image.FillMethod.Vertical; _whistleFill.sprite = Plates.Rounded;

            // The junction ahead, the leg's route under the mile, and the firebox.
            _junctionTime = null;
            BuildJunction();
            BuildStrip();
            BuildFirebox();
            BuildStakes();

            // One line of help while the game is new.
            var hint = Plates.Painted("Hint", _face, "plate", Plates.Ink, 36); _hint = hint.rectTransform;
            _hint.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -154), new Vector2(880, 54));      // under the route, over the ground ahead: never across the train
            _hintText = Plates.Lettering("T", _hint, "", 26, Color.white, TextAnchor.MiddleCenter, false); _hintText.rectTransform.Spread(8); _hintText.rectTransform.offsetMin = new Vector2(10, 10); _hintText.rectTransform.offsetMax = new Vector2(-10, -4);
            _hintText.resizeTextForBestFit = true; _hintText.resizeTextMinSize = 16; _hintText.resizeTextMaxSize = 26;      // one line inside the plate, never spilling out
            UpdateRun();
        }

        // The firebox takes 16 + 262 at the left, the whistle 184 + 20 at the right; the chips have what is left of the
        // face. The canvas is never narrower than 1920, but the face is: it stays inside the safe area, so a notched phone
        // has about 1750 (measured, not assumed: a full train used to run under the firebox and the whistle there).
        static float ChipLane(float faceWidth) { return Mathf.Max(600, (faceWidth > 0 ? faceWidth : 1920) - 16 - 262 - 20 - 184 - 40); }
        const float ChipMid = (16 + 262 - 184 - 20) / 2f;
        float _chipsFaceW; bool _chipsTight;

        void BuyField(int car)
        {
            if (S.FieldUpgrade(car)) { Calliope.Play("build", 0.5f, 1 + Mathf.Min(0.6f, S.Run.cars[car].field * 0.03f)); Footplate.Tap(); }
            else Calliope.Play("error", 0.3f);
        }

        void SoundWhistle()
        {
            if (S.Whistle()) { Calliope.Play("whistle", 0.9f); Footplate.Thud(); if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.4f); if (Consist.Instance != null) Consist.Instance.WhistleFx(); }
            else Calliope.Play("error", 0.3f);
        }

        void CycleSpeed()
        {
            if (S.SpeedsOpen <= 1) { Wire("Build the Regulator in the workshop to run faster"); return; }
            S.SetSpeed((S.State.speed + 1) % S.SpeedsOpen);
        }

        void AskRetire()
        {
            // The pause menu: the fight stands still while it is open (IroncladGame holds the clock while a card is up).
            Confirm("PAUSED", "The train is stopped. Carry on, or end the run here and keep the steel earned so far: " + Readout.Count(S.RunSteel) + ".", "END RUN", Plates.Coral, () => { S.Retire(); IroncladGame.Instance.Save(); }, "RESUME");
        }

        // ---- a boss rides in: its name across the screen, a moment of slow time, a punch and a bell ----

        RectTransform _bossCard; CanvasGroup _bossFade; float _bossAge = -1; long _bossFor = -1;
        const float BossHold = 2.4f;

        void UpdateBossIntro(RunState r, EnemyState boss)
        {
            long key = r.practice ? -2 : r.route * 100000L + r.mile;
            if (boss != null && key != _bossFor && _shown == Face.Run && !CardUp)
            {
                _bossFor = key;
                var d = Roster.Enemy(boss.kind);
                if (_bossCard != null) Destroy(_bossCard.gameObject);
                var board = Plates.Nameboard("BossIntro", _fxLayer, Plates.Coral);
                _bossCard = board.rectTransform; _bossCard.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1180, 150));
                board.raycastTarget = false;
                _bossFade = board.gameObject.AddComponent<CanvasGroup>(); _bossFade.blocksRaycasts = false;
                var name = Plates.Lettering("N", _bossCard, d.Name.ToUpperInvariant(), 64, Color.white); name.rectTransform.Spread(); name.rectTransform.offsetMin = new Vector2(90, 30); name.rectTransform.offsetMax = new Vector2(-90, 0);
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 34; name.resizeTextMaxSize = 64; name.Inked(3f);
                if (d.Hint != null)
                {
                    var how = Plates.Lettering("H", _bossCard, d.Hint, 26, new Color(1f, 0.93f, 0.75f), TextAnchor.MiddleCenter, false);
                    how.rectTransform.Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(1100, 56)); how.resizeTextForBestFit = true; how.resizeTextMinSize = 18; how.resizeTextMaxSize = 26; how.Inked(2f);
                }
                _bossAge = 0;
                SlowMo.Hit(0.6f, 0.35f);
                if (TrackCamera.Instance != null) { TrackCamera.Instance.Punch(0.12f); TrackCamera.Instance.Shake(0.5f); }
                Calliope.Play("clang", 0.9f, 0.7f); Calliope.Play("boom", 0.6f, 0.6f); Footplate.Thud();
            }
            if (_bossCard == null || _bossAge < 0) return;
            _bossAge += Time.unscaledDeltaTime;
            // In with a slam (big and sliding down), hold, then away.
            float t = _bossAge, inT = Mathf.Clamp01(t / 0.22f);
            float scale = Mathf.LerpUnclamped(1.6f, 1f, 1f - (1f - inT) * (1f - inT));
            _bossCard.localScale = Vector3.one * scale;
            _bossFade.alpha = t < 0.22f ? inT : t > BossHold ? Mathf.Clamp01(1f - (t - BossHold) / 0.4f) : 1f;
            if (t > BossHold + 0.4f || _shown != Face.Run) { Destroy(_bossCard.gameObject); _bossCard = null; _bossAge = -1; }
        }

        static string EliteHint(Elite e)
        {
            switch (e)
            {
                case Elite.Armoured: return "only crits hit it in full";
                case Elite.Swift: return "rides in fast, so meet it early";
                default: return "a bounty on its head, and the toughest of them";
            }
        }

        string Hint()
        {
            var s = S; var r = s.Run;
            if (r == null || r.phase == (int)Stage.Station) return null;
            // A boss says how to beat it, until the player has beaten a few.
            if (s.State.bosses < 12)
            {
                // The boss of this leg first; any other boss still riding after it.
                EnemyState pick = null;
                foreach (var e in r.enemies)
                    if (e.hp > 0 && Roster.Enemy(e.kind).Boss && Roster.Enemy(e.kind).Hint != null && (pick == null || e.kind == r.bossKind)) pick = e;
                if (pick != null) return Roster.Enemy(pick.kind).Name + ": " + Roster.Enemy(pick.kind).Hint + GroundHint(pick.kind);
            }
            if (s.BoilerChoked) return "THE BOILER'S CHOKED: no steam for the guns or the whistle until it clears";
            if (!s.Saw("foe:saboteur")) foreach (var e in r.enemies) if (e.hp > 0 && e.kind == "saboteur") return "SABOTEUR: it runs past the wagons for the firebox. Tap it so every gun takes it first";
            if (s.Signed != null && !r.trial && r.mile <= r.startMile + 1) return "CONTRACT · " + s.Signed.Name + ": " + s.Signed.Tag.ToLowerInvariant();
            // The line's own rule: named as the run sets off, and called out while it blows.
            var line = Roster.Routes[r.route];
            if (s.DustUp) return "DUST STORM: the guns reach less, the raiders ride slower";
            if (s.SurgeOn) return "THEY CHARGE: raiders from every side";
            if (line.Rule != null && r.mile <= 2 && !r.trial) return line.RuleName + ": " + line.RuleText;
            bool baron = line.Rule == "baron";
            if (r.mile < (baron ? 6 : Roster.EliteFrom + 6))
                foreach (var e in r.enemies)
                    if (e.hp > 0 && e.elite > 0) return "ELITE " + ((Elite)e.elite).ToString().ToUpperInvariant() + ": " + EliteHint((Elite)e.elite) + ". Elites pay triple";
            // The junctions and the firebox, until the player has used them.
            if (s.Junction != null && s.State.junctions == 0 && s.State.runs < 8) return "Junction ahead: tap a branch to switch to it";
            if (s.Arena != null && s.State.arenas == 0 && s.State.runs < 20) return s.Arena.Name + ": " + s.Arena.Tag.ToLowerInvariant();
            if (s.State.perfects < 3 && s.State.runs < 8 && (r.mile > 1 || r.mileTime >= 8 || s.State.runs > 0) && s.Junction == null) return "Tap STOKE when the needle hits gold: your guns fire faster";
            if (PlayerPrefs.GetInt(LegendSeen, 0) == 0 && s.State.runs >= 1 && s.State.runs < 15 && r.leg.Exists(id => id != Roster.MainLine) && s.Junction == null) return "Tap the route to see what each sign means";
            if (s.State.runs >= 3) { if (s.State.runs < 12) for (int i = 1; i < r.cars.Count; i++) if (r.cars[i].Out) return r.scrip >= s.FieldCost(i) ? "A wagon is out: tap FIX to patch it" : "A wagon with no plating stops firing until fixed"; return null; }
            bool canBuy = false; for (int i = 0; i < r.cars.Count; i++) if (r.scrip >= s.FieldCost(i)) canBuy = true;
            for (int i = 1; i < r.cars.Count; i++) if (r.cars[i].Out) return r.scrip >= s.FieldCost(i) ? "A wagon is out: tap FIX to patch it" : "A wagon with no plating stops firing until fixed";
            if (canBuy) return "Got scrip: tap a green button to power up a wagon";
            if (s.State.whistles == 0 && s.WhistleReady && r.enemies.Count >= 6) return "Too many? Sound the WHISTLE to throw them back";
            if (s.State.runs == 0 && r.mile <= 2) return "Your guns fire by themselves. Raiders drop scrip";
            if (s.State.runs == 0 && r.mark == 0 && r.enemies.Count >= 4 && r.mile >= 4) return "Tap a raider to focus every gun on it";
            return null;
        }

        void UpdateRun()
        {
            var s = S; var r = s.Run;
            if (r == null || _hullFill == null) return;
            float hull = Mathf.Clamp01((float)(r.hull / r.hullMax));
            _hullFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, hull), 1);
            _hullFlash = Mathf.MoveTowards(_hullFlash, 0, Time.unscaledDeltaTime * 3);
            _hullFill.color = Color.Lerp(hull > 0.5f ? Plates.Green : hull > 0.25f ? Plates.Gold : Plates.Coral, Color.white, _hullFlash);
            _hullText.text = "HULL  " + Readout.Count(Math.Ceiling(r.hull)) + " / " + Readout.Count(r.hullMax);
            _mileText.text = "MILE " + r.mile;
            // On the Baron's mile the bar under the ribbon is his carriage's health; otherwise how far through the mile.
            EnemyState boss = null; foreach (var e in r.enemies) if (e.hp > 0 && Roster.Enemy(e.kind).Boss) { boss = e; break; }
            float bar = boss != null ? (float)(boss.hp / boss.hpMax) : (float)(r.mileTime / s.MileLength);
            UpdateBossIntro(r, boss);
            _mileFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(bar, 0.02f, 1), 1);
            _mileFill.color = boss != null ? Plates.Coral : Plates.Gold;
            bool rollingFace = _shown == Face.Run;
            var onBranch = s.OnBranch;
            bool gift = s.PresentAboard && r.mile <= Railroad.PresentMile;
            bool say = rollingFace && (r.trial || r.practice || s.BossMile || gift || (onBranch != null && onBranch.Id != Roster.MainLine));
            if (_lineText.gameObject.activeSelf != say) _lineText.gameObject.SetActive(say);
            if (_mileFill.transform.parent.gameObject.activeSelf != rollingFace) _mileFill.transform.parent.gameObject.SetActive(rollingFace);
            _hint.anchoredPosition = new Vector2(0, say ? -188 : -154);
            if (r.practice) _lineText.text = "<color=#9FE3FF>REMATCH  ·  PRACTICE</color>  ·  <color=#FFB347>" + Roster.Enemy(Railroad.BossKind(r.mile, r.route)).Name.ToUpperInvariant() + "</color>";
            else if (r.trial) _lineText.text = (r.dispatchDay >= 0 ? "<color=#D9B8FF>TODAY'S DISPATCH</color>  ·  " + s.TrialRunning.Name + (s.Signed != null ? "  ·  " + s.Signed.Hard : "") + (s.DispatchBest > 0 ? "  ·  best today " + s.DispatchBest : "") : "<color=#D9B8FF>WEEKLY TRIAL</color>  ·  " + s.TrialRunning.Name + (s.TrialBest > 0 ? "  ·  best this week " + s.TrialBest : "")) + (s.BossMile ? "  ·  <color=#FFB347>" + Roster.Enemy(Railroad.BossKind(r.mile, r.route)).Name.ToUpperInvariant() + "</color>" : "");
            else
            {
                var br = s.OnBranch;
                _lineText.text = (br != null && br.Id != Roster.MainLine ? "<color=#FFD36A>" + br.Name + "</color>" + (s.BossMile || gift ? "  ·  " : "") : "")
                    + (s.BossMile ? "<color=#FFB347>" + Roster.Enemy(Railroad.BossKind(r.mile, r.route)).Name.ToUpperInvariant() + "</color>" : "")
                    + (gift && !s.BossMile ? "<color=#FF8A80>A PRESENT ON BOARD</color>: deliver it at mile " + Railroad.PresentMile : "");
            }
            UpdateJunction();
            // A new player's first junction: the fight slows right down until the switch is thrown (or the train is there).
            SlowMo.Hold = rollingFace && s.Junction != null && s.State.junctions == 0 && s.State.runs < 2 && r.switchTo == 0 && !r.trial ? 0.4f : 1;
            UpdateStrip();
            if (Mathf.Abs(_face.rect.width - _chipsFaceW) > 1) _dirty = true;      // the screen's shape changed: lay the chips out again
            UpdateFirebox();
            _scripText.text = Readout.Count(r.scrip);
            _steelText.text = Readout.Count(r.steel);
            _gemText.text = s.State.gems.ToString();
            _speedText.text = "x" + s.Speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            // Wagons in danger glow on their chips: the ones a branch on the thrown switch puts at risk, and the three the
            // Long Gun's shot will land on while it aims.
            var risk = rollingFace && s.Junction != null ? s.OutlookOf(s.SwitchedTo) : null;
            int aimAt = -1;
            foreach (var e in r.enemies) if (e.hp > 0 && e.windup > 0) { aimAt = e.aimCar; break; }
            float glow = 0.35f + 0.35f * Mathf.PingPong(Time.unscaledTime * 3, 1);
            foreach (var c in _chips)
            {
                if (c.Car >= r.cars.Count) continue;
                var car = r.cars[c.Car];
                double cost = s.FieldCost(c.Car); bool can = r.scrip >= cost;
                c.Cost.text = (car.Out ? "FIX " : "") + Readout.Count(cost);
                c.BuyImg.color = can ? (car.Out ? Plates.Gold : Plates.Green) : Plates.Off;
                c.Rung.text = car.Out ? "<color=#C8321E>OUT</color>" : (_chipsTight ? "" : "Lv ") + (car.field + 1);
                if (car.platingMax > 0) { float p = Mathf.Clamp01((float)(car.plating / car.platingMax)); c.Plate.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, p), 1); c.Plate.color = car.Out ? Plates.Coral : Plates.Blue; }
                c.Back.color = car.Out ? new Color(1f, 0.7f, 0.66f) : Color.white;
                if ((aimAt >= 0 && Mathf.Abs(c.Car - aimAt) <= 1) || (risk != null && risk.AtRisk.Contains(c.Car))) c.Back.color = Color.Lerp(Color.white, Plates.Coral, glow);
            }
            // The Long Gun is aiming and the whistle is ready: the whistle calls for it, with its own sound.
            bool call = rollingFace && aimAt >= 0 && s.WhistleReady;
            if (call && !_whistleCalled) { Calliope.Play("cue", 0.9f); Footplate.Alarm(); }
            _whistleCalled = call;
            if (_whistle != null)
            {
                _whistle.transform.localScale = Vector3.one * (call ? 1 + 0.09f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7)) : 1);
                _whistle.image.color = call ? Color.Lerp(_whistleTint, Plates.Coral, Mathf.PingPong(Time.unscaledTime * 4, 1)) : _whistleTint;
            }
            float cool = s.WhistleEvery > 0 ? Mathf.Clamp01((float)(r.whistleIn / s.WhistleEvery)) : 0;
            _whistleFill.fillAmount = cool;
            UpdateStakes();
            string hint = _shown == Face.Run ? Hint() : null;
            if (_hint.gameObject.activeSelf != (hint != null)) _hint.gameObject.SetActive(hint != null);
            if (hint != null) _hintText.text = hint;
            // Left alone at a station with AUTO on, the train takes the rarest card and rolls on.
            // The wait starts again at every touch and stands still while a wagon is being moved.
            if (_shown == Face.Station && s.State.auto && !r.practice)
            {
                var pointer = UnityEngine.InputSystem.Pointer.current;
                if (_shuntFrom >= 0 || Holding || pointer != null && pointer.press.isPressed) _stationIdle = 0;
                else _stationIdle += Time.unscaledDeltaTime;
                if (_stationIdle > 12) { _stationIdle = 0; s.PassStation(); }
            }
        }

        /// <summary>A card on the station table: rarity band and glow, its picture, name, what it does, which wagons it
        /// helps and, for a card that changes how the train fights, a ribbon that says so.</summary>
        void CardFace(RectTransform p, Pick pick, Vector2 at, float cw, Action take)
        {
            var def = Roster.Card(pick.card); var s = S;
            const float ch = 384;
            if (pick.rarity > 0)
            {
                var glow = Plates.Painted("Glow", p, "card", RarityColors[pick.rarity] * new Color(1, 1, 1, pick.rarity == 2 ? 0.95f : 0.7f), 26);
                glow.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(cw + 22, ch + 22));
                if (pick.rarity == 2) glow.gameObject.AddComponent<Throb>();
            }
            var card = Plates.Painted("Card", p, "card", Color.white, 26); card.raycastTarget = true;
            card.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(cw, ch));
            var band = Plates.Swatch("Band", card.transform, RarityColors[pick.rarity], true); band.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(cw - 40, 46));
            Plates.Lettering("R", band.transform, RarityNames[pick.rarity], 26, Color.white).rectTransform.Spread();

            // Its picture: painted art if there is any for it, else its glyph on a disc of the rarity's colour.
            var art = Resources.Load<Texture2D>("UI/Cards/" + def.Id);
            float picX = def.Behaviour ? -cw / 2 + 70 : 0;
            if (art != null)
            {
                var a = Plates.Swatch("Art", card.transform, Color.white); a.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, 0.5f)); a.preserveAspect = true;
                a.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(picX, -64), new Vector2(70, 70));
            }
            else
            {
                var disc = Plates.Swatch("Disc", card.transform, Color.Lerp(RarityColors[pick.rarity], Plates.Ink, 0.25f), true); disc.sprite = Plates.Rounded;
                disc.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(picX, -64), new Vector2(70, 70));
                var g = Plates.Swatch("Glyph", disc.transform, Color.white); g.sprite = Plates.Ic(def.Icon ?? "star"); g.preserveAspect = true; g.rectTransform.Spread(14);
            }
            if (def.Behaviour)
            {
                var tag = Plates.Painted("Tactic", card.transform, "tag", Plates.Coral, 20); tag.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(40, -68), new Vector2(cw - 140, 62));
                var tl = Plates.Lettering("T", tag.transform, "CHANGES HOW\nIT FIGHTS", 22, Color.white); tl.rectTransform.Spread(6); tl.lineSpacing = 0.9f; tl.Inked(1.5f);
                tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 14; tl.resizeTextMaxSize = 22;
            }
            var nm = Plates.Lettering("N", card.transform, def.Name, 38, Plates.Ink); nm.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(cw - 30, 44));
            nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 22; nm.resizeTextMaxSize = 38;
            var bl = Plates.Lettering("B", card.transform, Roster.Blurb(def, (Rarity)pick.rarity), 26, Plates.Dim, TextAnchor.MiddleCenter, false); bl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(cw - 40, 86));
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 14; bl.resizeTextMaxSize = 26; bl.lineSpacing = 0.9f;

            // Which of the wagons coupled on it helps.
            var helps = CardHelps(def);
            if (helps.Count > 0)
            {
                float ps = 38, row = 90 + helps.Count * (ps + 4);
                var hl = Plates.Lettering("H", card.transform, "HELPS", 18, Plates.Dim, TextAnchor.MiddleLeft); hl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-row / 2, -268), new Vector2(84, ps));
                for (int j = 0; j < helps.Count; j++)
                {
                    var pic = CarPicture(card.transform, helps[j]); pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-row / 2 + 86 + j * (ps + 4), -268), new Vector2(ps, ps));
                }
            }
            var tb = Plates.Button("Take", card.transform, "TAKE", Plates.Green, take, 36);
            ((RectTransform)tb.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(cw - 80, 64));
        }

        static string Pct(double x) { return Mathf.RoundToInt((float)(x * 100)) + "%"; }

        /// <summary>The wagons in the train a card works on (at most four, the engine for the hull).</summary>
        List<string> CardHelps(CardDef def)
        {
            var r = S.Run; var list = new List<string>();
            if (r == null) return list;
            Func<CarDef, bool> pick;
            switch (def.Id)
            {
                case "hull": pick = c => c.Id == "engine"; break;
                case "plate": case "mend": pick = c => c.Id != "engine"; break;
                case "decoy": { var last = r.cars[r.cars.Count - 1].type; pick = c => c.Id == last; break; }
                case "splash": case "cluster": pick = c => c.Splash > 0; break;
                case "arc": pick = c => c.Chain > 0; break;
                case "ricochet": pick = c => c.Id == "gatling"; break;
                case "damage": case "rate": case "crit": case "range": case "glass": case "recharge": pick = c => !c.Support; break;
                default: return list;
            }
            foreach (var c in r.cars) { var d = Roster.Car(c.type); if (pick(d) && !list.Contains(c.type)) list.Add(c.type); if (list.Count == 4) break; }
            return list;
        }

        // ---- the station ----

        int _shuntFrom = -1, _stationShownFor = -1; float _stationIdle; double _overShownFor = -1;

        void BuildStation()
        {
            var s = S; var r = s.Run;
            var panel = Plates.Painted("Station", _face, "panel", Color.white, 60); panel.raycastTarget = true;
            panel.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(1500, r.offer.Count > 0 ? 540 : 600));
            if (_stationShownFor != r.mile * 2 + (r.offer.Count > 0 ? 1 : 0)) { _stationShownFor = r.mile * 2 + (r.offer.Count > 0 ? 1 : 0); panel.gameObject.AddComponent<SpringIn>(); }
            var p = panel.rectTransform;
            var ribbon = Plates.Nameboard("R", p, Plates.Gold); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(760, 110));
            var t = Plates.Lettering("T", ribbon.transform, r.practice ? "REMATCH  ·  MILE " + (r.mile + 1) : "STATION  ·  MILE " + r.mile, 46, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Inked(2.5f);

            if (r.offer.Count > 0)
            {
                var sub = Plates.Lettering("S", p, "Plating made good, hull +" + Mathf.RoundToInt((float)Roster.StationHull * 100) + "%. Take one card for the rest of this run.", 28, Plates.Dim, TextAnchor.MiddleCenter, false); sub.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -54), new Vector2(1000, 40));      // left of the deal button
                sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 20; sub.resizeTextMaxSize = 28; sub.verticalOverflow = VerticalWrapMode.Truncate;
                for (int i = 0; i < r.offer.Count; i++)
                {
                    int k = i; var pick = r.offer[i];
                    int nc = r.offer.Count; float cw = nc <= 3 ? 410 : nc == 4 ? 340 : 276, gap = cw + 22;
                    CardFace(p, pick, new Vector2((i - (nc - 1) * 0.5f) * gap, -54), cw, () => { if (S.TakeCard(k)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); if (Roster.Card(pick.card).Behaviour) PlayStats.Jot("Card.tactic", ("Card.id", pick.card)); } });
                }
                // The first deal of other cards at each station is free; after that it costs gems.
                // A weekly trial deals once more free and no more, so every attempt is played on the same terms.
                bool trialDone = s.Trial && !s.FreeReroll;
                bool free = s.FreeReroll, canRoll = free || !trialDone && s.State.gems >= Railroad.RerollGems;
                var roll = Plates.Button("Roll", p, trialDone ? "NO MORE DEALS IN A TRIAL" : s.State.run.offer.Count + " OTHER CARDS  ·  " + (free ? "FREE" : Railroad.RerollGems + " gems"), free ? Plates.Green : canRoll ? Plates.Grape : Plates.Off,
                    canRoll ? (Action)(() => { if (S.RerollCards()) { Calliope.Play("open", 0.7f); _stationShownFor = -1; } }) : null, 26);
                ((RectTransform)roll.transform).Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -20), new Vector2(330, 62));
                var co = s.CardOdds;
                var odds = Plates.Lettering("Odds", p, "Odds for each card:  Common " + Pct(co[0]) + "  ·  Rare " + Pct(co[1]) + "  ·  Epic " + Pct(co[2]), 24, Plates.Ink, TextAnchor.MiddleCenter, false);
                odds.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -90), new Vector2(1000, 28));      // clear of the cards' tops
                _stationIdle = 0;
                return;
            }

            // The card is taken: recouple the wagons if wanted, then roll on.
            if (r.trial) _shuntFrom = -1;      // a trial's train is fixed: nothing to pick up
            var help = Plates.Lettering("S", p, r.trial ? "A trial's train is the same for everyone, in this order. Under each wagon: what its neighbours give it." : _shuntFrom >= 0 ? "Now tap where it should go: under each wagon is what the move would change." : r.practice ? "Practice, for nothing: the boss's mile again, with your train as it rolled in. Change something, then fight it." : "Tap a wagon, then where it should go. Under each: what its neighbours give it. Raiders from behind reach the last wagon first.", 26, Plates.Dim, TextAnchor.MiddleCenter, false);
            help.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(1400, 40));
            help.resizeTextForBestFit = true; help.resizeTextMinSize = 18; help.resizeTextMaxSize = 26; help.verticalOverflow = VerticalWrapMode.Truncate;      // one line: a second would land on the wagons
            TrainRow(p, new Vector2(0, -110), true);
            if (r.practice) RematchPlan(p, -310); else if (!r.trial) SpareRow(p, new Vector2(0, -352));
            if (!r.trial) FormationButtons(p, new Vector2(-560, 44));
            var go = Plates.Button("Go", p, r.practice ? "FIGHT THE BOSS" : "DEPART", Plates.Green, () =>
            {
                bool practice = S.Practice; string ground = S.RematchGround;
                if (S.Depart()) { Calliope.Play("dispatch", 0.8f); Footplate.Thud(); if (practice) PlayStats.Jot("Rematch.rolled", ("Rematch.ground", ground), ("Rematch.try", S.State.rematch.tries.ToString())); }
            }, 48);
            ((RectTransform)go.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(460, 110));
        }

        /// <summary>A rematch's two suggestions under the train: the swap the lost run argues for (made in one tap), how to
        /// take this boss, and the ground to meet it on (tap to change).</summary>
        void RematchPlan(RectTransform p, float y)
        {
            var s = S; var r = s.Run;
            var sw = s.RematchSwap;
            var one = Plates.Lettering("Swap", p, "<b>1.</b> " + (sw != null ? sw.Why : "Tap two wagons to try them in another order."), 24, Plates.Ink, TextAnchor.MiddleLeft, false);
            one.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(sw != null ? -170 : 0, y), new Vector2(sw != null ? 1060 : 1400, 62));
            one.resizeTextForBestFit = true; one.resizeTextMinSize = 16; one.resizeTextMaxSize = 24;
            if (sw != null)
            {
                var b = Plates.Button("DoSwap", p, "MAKE THE SWAP", Plates.Gold, () => { if (S.TakeRematchSwap()) { Calliope.Play("build", 0.7f); Footplate.Thud(); PlayStats.Jot("Rematch.swapped"); } _shuntFrom = -1; _dirty = true; }, 26);
                ((RectTransform)b.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(540, y + 4), new Vector2(300, 70));
            }
            var two = Plates.Lettering("Plan", p, "<b>2.</b> " + Railroad.BossPlan(r.bossKind), 24, Plates.Ink, TextAnchor.MiddleLeft, false);
            two.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y - 70), new Vector2(1400, 62));
            two.resizeTextForBestFit = true; two.resizeTextMinSize = 16; two.resizeTextMaxSize = 24;
            // The ground: the main line or one of the boss's grounds, tap to go round them.
            var grounds = s.RematchGrounds; string at = s.RematchGround;
            var gb = Plates.Button("Ground", p, "GROUND: " + Railroad.BranchName(Roster.Branch(at)).ToUpperInvariant() + "\n<size=18>tap to change</size>", Plates.Coral, () =>
            {
                var list = S.RematchGrounds; int k = list.IndexOf(S.RematchGround);
                if (S.ChooseRematchGround(list[(k + 1) % list.Count])) { Calliope.Play("clang", 0.5f, 1.2f); Footplate.Tap(); }
            }, 24);
            ((RectTransform)gb.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(520, 44), new Vector2(340, 84));
        }

        /// <summary>The wagons as they are coupled, engine on the right: tap two to swap; ✕ uncouples.</summary>
        void TrainRow(RectTransform p, Vector2 at, bool compact)
        {
            var s = S; var order = s.RideOrder; int n = order.Count; float w = Mathf.Min(170, 1250f / (n + 1));
            var gifts = s.TrainGifts();      // the same wagons as `order`: the run's own (a trial's fixed train) or the campaign's
            bool movable = s.CanRecouple;
            float x0 = -(n) * w / 2;
            var eng = Plates.Painted("Engine", p, "card", new Color(0.86f, 0.8f, 0.7f), 26); eng.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + n * w, at.y), new Vector2(w - 8, 110));
            var el = Plates.Lettering("N", eng.transform, "ENGINE", 20, Plates.Ink, TextAnchor.LowerCenter); el.rectTransform.Spread(6); el.rectTransform.offsetMin = new Vector2(6, 14);
            CarPicture(eng.transform, "engine").rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(92, 92));
            for (int i = 0; i < n; i++)
            {
                int place = i; bool picked = _shuntFrom == i;
                var b = Plates.Button("W", p, Short(order[i]), picked ? Plates.Gold : Plates.Blue, !movable ? null : (Action)(() =>
                {
                    if (_shuntFrom < 0) _shuntFrom = place;
                    else { if (_shuntFrom != place && S.Shunt(_shuntFrom, place)) Calliope.Play("build", 0.5f); _shuntFrom = -1; }
                    _dirty = true;
                }), 24);
                ((RectTransform)b.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + (n - 1 - i) * w, at.y), new Vector2(w - 8, 110));
                var bl = b.GetComponentInChildren<Text>(); bl.alignment = TextAnchor.LowerCenter; bl.fontSize = 20;
                var bp = CarPicture(b.transform, order[i]); bp.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(92, 92));
                string tagText = _shuntFrom < 0 ? (i < gifts.Length ? GiftText(gifts[i]) : "") : picked ? "<color=#7A5A40>moving…</color>" : ChangeText(s.ShuntPreview(_shuntFrom, i));
                if (tagText.Length > 0)
                {
                    var tg = Plates.Lettering("Tag", p, tagText, 24, Plates.Ink, TextAnchor.UpperCenter, true); tg.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + (n - 1 - i) * w, at.y - 112), new Vector2(w + 6, 70));
                    tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 12; tg.resizeTextMaxSize = 24; tg.verticalOverflow = VerticalWrapMode.Truncate; tg.lineSpacing = 0.85f;
                }
                if (n > 1 && picked && movable)
                {
                    var x = Plates.Button("X", b.transform, "✕", Plates.Coral, () => { _shuntFrom = -1; if (S.Uncouple(place)) Calliope.Play("close", 0.5f); _dirty = true; }, 24);
                    ((RectTransform)x.transform).Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8, -6), new Vector2(54, 54));
                }
            }
        }

        /// <summary>One tap to couple up a saved formation (saved on the TRAIN screen).</summary>
        void FormationButtons(RectTransform p, Vector2 at)
        {
            var s = S; int k = 0;
            for (int i = 0; i < Railroad.Formations; i++)
            {
                if (s.State.formations[i].cars.Count == 0) continue;
                int slot = i;
                var b = Plates.Button("F", p, "USE " + (char)('A' + i), Plates.Blue, () => { if (S.UseFormation(slot)) { Calliope.Play("build", 0.6f); PlayStats.Jot("Formation.used", ("Formation.slot", slot.ToString())); } _shuntFrom = -1; _dirty = true; }, 26);
                ((RectTransform)b.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), at + new Vector2(k * 150, 0), new Vector2(140, 76));
                k++;
            }
        }

        /// <summary>Wagons built that could be coupled on (the same kind may ride twice).</summary>
        void SpareRow(RectTransform p, Vector2 at)
        {
            var s = S;
            bool room = s.State.train.Count < s.Slots;
            var lab = Plates.Lettering("L", p, room ? "Room for " + (s.Slots - s.State.train.Count) + " more: couple on" : "The train is full (" + s.Slots + " wagons). Longer Train in the workshop adds a place.", 26, Plates.Dim, TextAnchor.MiddleCenter, false);
            lab.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, at.y + 34), new Vector2(1300, 34));
            if (!room) return;
            var built = s.State.cars.FindAll(c => c.id != "engine");
            float w = Mathf.Min(170, 1300f / built.Count), x0 = -(built.Count - 1) * w / 2;
            for (int i = 0; i < built.Count; i++)
            {
                string id = built[i].id;
                var b = Plates.Button("S", p, "+ " + Short(id), Plates.Green, () => { if (S.Couple(id)) Calliope.Play("build", 0.5f); _dirty = true; }, 22);
                ((RectTransform)b.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * w, at.y - 6), new Vector2(w - 8, 76));
            }
        }

        // ---- the end of the run ----

        void BuildOver()
        {
            var s = S; var r = s.Run;
            if (r.practice) { BuildRematchOver(); return; }
            var dim = Plates.Swatch("Dim", _face, new Color(0.14f, 0.07f, 0.04f, 0.5f)); dim.raycastTarget = true; dim.rectTransform.Flood();   // past the safe area, to the screen's edges
            // The card is 900 tall and its ribbon rises 50 above it: on a phone, once the home bar's inset is taken off, that
            // is more than the screen. A holder scales the whole card to fit and the card sits centred, ribbon and all.
            var fit = Plates.Rect("Fit", _face); fit.Spread(); fit.gameObject.AddComponent<FitsInside>().Need = new Vector2(1040, 950);
            var panel = Plates.Painted("Over", fit, "panel", Color.white, 60); panel.raycastTarget = true;
            var p = panel.rectTransform; p.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -25), new Vector2(1040, 900));
            if (_overShownFor != r.time) { _overShownFor = r.time; panel.gameObject.AddComponent<SpringIn>(); if (!r.trial) FrontierBoards.ReportRun(r.mile, s.Week); else if (r.dispatchDay >= 0) { if (r.dispatchDay == s.DispatchDay) FrontierBoards.ReportDispatch(Railroad.Cleared(r), r.dispatchDay); } else if ((r.trialWeek < 0 || r.trialWeek == s.Week)) FrontierBoards.ReportTrial(Railroad.Cleared(r), s.Week); }      // a trial that crossed Monday counts for its own week here only: Game Center's board has moved on
            var ribbon = Plates.Nameboard("R", p, Plates.Coral); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(700, 116));
            var t = Plates.Lettering("T", ribbon.transform, "END OF THE LINE", 50, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Inked(2.5f);
            bool best = Railroad.Cleared(r) >= s.State.best[r.route] && Railroad.Cleared(r) > 0;
            Plates.Lettering("M", p, r.trial ? "MILE " + Railroad.Cleared(r) : "MILE " + r.mile, 88, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(900, 100));
            if (r.trial) Plates.Lettering("L", p, "<color=#7A3FB0>" + (r.dispatchDay >= 0 ? "TODAY'S DISPATCH" : "WEEKLY TRIAL") + "</color>  ·  " + s.TrialRunning.Name, 30, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(900, 38));
            else Plates.Lettering("L", p, s.Route.Name + (best ? "  ·  <color=#C8501E>your furthest yet</color>" : "  ·  best " + s.State.best[r.route]), 30, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(900, 38));
            // How close it came: the thing that makes the next run feel winnable.
            var miss = s.NearMiss;
            if (miss != null) { var ml = Plates.Lettering("Miss", p, miss, 34, Plates.Coral); ml.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -212), new Vector2(940, 44)); }
            Plates.Lettering("K", p, Readout.Count(r.kills) + " raiders turned back  ·  " + r.cards.Count + (r.cards.Count == 1 ? " card" : " cards") + (r.seals > 0 ? "  ·  <color=#7A3FB0>+" + r.seals + (r.seals == 1 ? " seal" : " seals") + "</color>" : ""), 26, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, miss != null ? -254 : -216), new Vector2(900, 36));
            var steel = Plates.Painted("Steel", p, "well", Color.white, 30); steel.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -296), new Vector2(620, 104));
            if (r.trial && r.dispatchDay >= 0) DispatchOver(p, steel.transform, r);
            else if (r.trial)
            {
                int reached = Railroad.Cleared(r), wk = r.trialWeek < 0 || r.trialWeek == s.Week ? Mathf.Max(s.TrialBest, reached) : reached;
                var tl = Plates.Lettering("S", steel.transform, "Reached mile " + reached + "  <size=30>best this week " + wk + "</size>", 44, Plates.Ink); tl.rectTransform.Spread(8); tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 24; tl.resizeTextMaxSize = 44;
                // The next mark this week, and how far off it is.
                int mark = -1; for (int i = 0; i < Railroad.TrialMarks.Length; i++) if (wk < Railroad.TrialMarks[i]) { mark = i; break; }
                string prize = mark < 0 ? null : Railroad.TrialTitles[mark] != null ? "the title " + Railroad.TrialTitles[mark] : "the Proving Ground theme";
                Plates.Lettering("N", p, mark < 0 ? "<color=#2E7D32>Every mark this week is yours</color>" : "Next mark: mile " + Railroad.TrialMarks[mark] + " for " + prize, 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 38));
                if (mark >= 0)
                {
                    Image tf; var tbar = Bar(p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -458), new Vector2(600, 42), new Color(0.55f, 0.35f, 0.75f), out tf);
                    tf.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)wk / Railroad.TrialMarks[mark], 0.03f, 1), 1);
                    var tt = Plates.Lettering("T", tbar.parent, "mile " + wk + " of " + Railroad.TrialMarks[mark], 30, Color.white); tt.rectTransform.Spread(); tt.Inked(2f);
                }
            }
            else
            {
                var sl = Plates.Lettering("S", steel.transform, "+" + Readout.Count(s.RunSteel) + " steel" + (r.doubled ? "  (doubled)" : ""), 52, Plates.Ink); sl.rectTransform.Spread(8);
                // What the branches paid over the main line, or the best branch passed up: route choices that show up in the pay.
                string paid = s.RoutePaid;
                if (paid != null)
                {
                    sl.rectTransform.offsetMin = new Vector2(8, 40); sl.fontSize = 46;
                    var pl = Plates.Lettering("Paid", steel.transform, paid, 24, Plates.Dim, TextAnchor.MiddleCenter, false); pl.rectTransform.Spread(8); pl.rectTransform.offsetMax = new Vector2(-8, -64);
                    pl.resizeTextForBestFit = true; pl.resizeTextMinSize = 16; pl.resizeTextMaxSize = 24; pl.verticalOverflow = VerticalWrapMode.Truncate;
                }
            }
            // What the next run can open, and how far there is to go.
            var unbuilt = s.Unbuilt; var next = s.NextUnlock;
            var tried = s.ExperimentResult;
            // The tip comes with one thing to do about it: fight the boss again for practice, or try the swap on the next run.
            var brief = s.Debrief;
            string tipText = brief != null ? brief.Tip : ""; Action act = null; string actLabel = null; Color actColour = Plates.Blue;
            if (brief != null && !r.retired)
            {
                if (s.CanRematch)
                {
                    actLabel = "REMATCH THE BOSS\n<size=20>free practice</size>"; actColour = Plates.Coral;
                    act = () => { string boss = S.Run.bossKind; if (S.StartRematch()) { Calliope.Play("dispatch", 0.8f); Footplate.Thud(); IroncladGame.Instance.Save(true); PlayStats.Jot("Rematch.started", ("Boss.kind", boss)); } };
                }
                else
                {
                    var sw = s.ExperimentSwap;
                    if (sw != null)
                    {
                        tipText = sw.Why; actLabel = "SWAP & RETRY";
                        act = () => { string what = S.ExperimentSwap != null ? S.ExperimentSwap.Short : ""; if (S.TryExperiment()) { Calliope.Play("build", 0.8f); Footplate.Thud(); IroncladGame.Instance.Save(true); PlayStats.Jot("Experiment.started", ("Experiment.what", what)); } };
                    }
                }
            }
            float exX = act != null ? -150 : 0, exW = act != null ? 640 : 940;
            if (tried != null && _triedJotted != r.time) { _triedJotted = r.time; PlayStats.Jot("Experiment.finished", ("Experiment.what", s.State.experiment.what), ("Experiment.miles", tried[0].Better.ToString())); }
            if (r.trial) { }
            else if (tried != null)
            {
                // The experiment's run: how it went against the run before.
                var hd = Plates.Lettering("ExH", p, "<color=#2F6FB0>YOUR EXPERIMENT:</color> " + s.State.experiment.what, 26, Plates.Ink, TextAnchor.MiddleCenter, false);
                hd.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(exX, -404), new Vector2(exW, 34)); hd.resizeTextForBestFit = true; hd.resizeTextMinSize = 16; hd.resizeTextMaxSize = 26;
                for (int i = 0; i < tried.Count; i++)
                {
                    var row = tried[i];
                    var rl = Plates.Lettering("ExR", p, row.Label + ":  " + row.Before + "  then  " + Better(row.Now, row.Better), 26, Plates.Ink, TextAnchor.MiddleCenter, false);
                    rl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(exX, -442 - i * 34), new Vector2(exW, 32)); rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 16; rl.resizeTextMaxSize = 26;
                }
            }
            else if (unbuilt.Count > 0) Plates.Lettering("N", p, "<color=#2E7D32>Unlocked: the " + unbuilt[0].Name + ". Build it in TRAIN</color>", 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -414), new Vector2(940, 40));
            else if (next != null && next.Where != "on any line" && next.Where != "on " + Roster.Routes[r.route].Name && r.startBest > 0)
            {
                // The next unlock is on another line: a bar for that line said nothing about this run. Measure the run
                // against this line's best instead, and name the unlock under it.
                int lineBest = Mathf.Max(s.State.best[r.route], r.mile);
                bool record = r.mile > r.startBest;
                Plates.Lettering("N", p, record ? "<color=#2E7D32>A new best on " + Roster.Routes[r.route].Name + "!</color>" : "Your best on " + Roster.Routes[r.route].Name + ": mile " + lineBest, 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 36));
                Image fill; var bar = Bar(p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -458), new Vector2(600, 42), record ? Plates.Green : Plates.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)r.mile / Mathf.Max(1, lineBest), 0.03f, 1), 1);
                var bt = Plates.Lettering("T", bar.parent, record ? "mile " + r.mile + ", up from " + r.startBest : "mile " + r.mile + " of " + lineBest, 30, Color.white); bt.rectTransform.Spread(); bt.Inked(2f);
            }
            else if (next != null)
            {
                Plates.Lettering("N", p, "Next unlock at mile " + next.Mile + " " + next.Where + ": " + next.Name, 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 38));
                Image fill; var bar = Bar(p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -458), new Vector2(600, 42), Plates.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)next.Have / Mathf.Max(1, next.Mile), 0.03f, 1), 1);
                var bt = Plates.Lettering("T", bar.parent, "mile " + next.Have + " of " + next.Mile, 30, Color.white); bt.rectTransform.Spread(); bt.Inked(2f);
            }

            // One thing to try next time, and the whole story behind WHY?
            if (brief != null && !r.retired)
            {
                if (tried == null)
                {
                    var tip = Plates.Lettering("Tip", p, "<b>Try:</b> " + tipText, 26, Plates.Ink, TextAnchor.MiddleCenter, false);
                    tip.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(act != null ? -150 : 0, -508), new Vector2(act != null ? 640 : 940, 70));
                    tip.resizeTextForBestFit = true; tip.resizeTextMinSize = 18; tip.resizeTextMaxSize = 26;
                }
                if (act != null)
                {
                    var ab = Plates.Button("TryIt", p, actLabel, actColour, act, 26);
                    ((RectTransform)ab.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(330, tried != null ? -436 : -508), new Vector2(300, 84));
                }
                // The guns that did the work, with their pictures: the run's story at a glance.
                if (tried == null && brief.Weapons.Count > 0 && !s.CanRevive)      // the revive buttons take this room when they show
                {
                    int shown = Mathf.Min(3, brief.Weapons.Count); float slot = 300;
                    for (int i = 0; i < shown; i++)
                    {
                        var w = brief.Weapons[i]; float x = (i - (shown - 1) * 0.5f) * slot;
                        if (Consist.Instance != null)
                        {
                            var pic = Plates.Swatch("Gun", p, Color.white); pic.sprite = Consist.Instance.Icon(w.Type); pic.preserveAspect = true;
                            pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x - 80, -592), new Vector2(92, 92));
                        }
                        var share = Plates.Lettering("Share", p, (i == 0 ? "<color=#C8501E>TOP GUN</color>\n" : "\n") + Roster.Car(w.Type).Name.Replace(" Car", "") + "  <b>" + Mathf.RoundToInt((float)w.Part * 100) + "%</b>", 24, Plates.Ink, TextAnchor.MiddleLeft, false);
                        share.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x + 52, -592), new Vector2(170, 80)); share.resizeTextForBestFit = true; share.resizeTextMinSize = 16; share.resizeTextMaxSize = 24;
                    }
                }
                var why = Plates.Button("Why", p, "WHY?", Plates.Blue, () => ShowDebrief(), 30);
                ((RectTransform)why.transform).Pin(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -84), new Vector2(170, 80));
            }

            float y = 190;
            if (s.CanRevive)
            {
                bool ad = AdReady(PrizeKind.Revive), gems = s.State.gems >= Railroad.ReviveGems;
                if (ad)
                {
                    var b = Plates.Button("Revive", p, AdLabel("BACK ON THE RAILS"), Plates.Blue, () => WatchAd(PrizeKind.Revive, () => { Calliope.Play("star", 0.8f); Footplate.Cheer(); }), 32);
                    ((RectTransform)b.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, y), new Vector2(470, 120));
                }
                var g = Plates.Button("ReviveGems", p, "BACK ON THE RAILS\n<size=24>" + Railroad.ReviveGems + " gems</size>", gems ? Plates.Grape : Plates.Off, gems ? (Action)(() => { if (S.Revive(true)) { Calliope.Play("star", 0.8f); IroncladGame.Instance.Save(); } }) : null, 32);
                ((RectTransform)g.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(ad ? 250 : 0, y), new Vector2(470, 120));
            }
            bool dbl = !r.trial && AdReady(PrizeKind.DoubleRun);
            if (dbl)
            {
                var d = Plates.Button("Double", p, AdLabel("DOUBLE THE STEEL"), Plates.Gold, () => WatchAd(PrizeKind.DoubleRun, () => { Calliope.Play("coin", 0.9f); Footplate.Cheer(); }), 32);
                ((RectTransform)d.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, 44), new Vector2(470, 120));
            }
            var c = Plates.Button("Collect", p, "COLLECT", Plates.Green, () =>
            {
                int mile = S.Run.mile; bool trial = S.Run.trial;
                if (trial) PlayStats.Jot(S.Dispatch ? "Dispatch.finished" : "Trial.finished", ("Trial.name", S.TrialRunning.Name), ("Trial.mile", S.ClearedMile.ToString()));
                if (S.CloseRun()) { Calliope.Play("claim", 0.9f); Footplate.Cheer(); IroncladGame.Instance.Save(true); if (mile >= 20) RateSoon(); AfterRun(); }
            }, 44);
            ((RectTransform)c.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(dbl ? 250 : 0, 44), new Vector2(470, 120));
            _collectLabel = c.GetComponentInChildren<Text>(); _overAuto = AutoCollectAfter;
        }
    }

    public sealed partial class Cab
    {
        static string Better(string now, int better) { return better > 0 ? "<color=#2E7D32>" + now + " (better)</color>" : better < 0 ? "<color=#C8321E>" + now + " (worse)</color>" : now; }

        /// <summary>The end of a rematch: won or not, how it went against the last try, and AGAIN or DONE. Nothing is paid.</summary>
        void BuildRematchOver()
        {
            var s = S; var r = s.Run; bool won = s.RematchWon;
            var dim = Plates.Swatch("Dim", _face, new Color(0.14f, 0.07f, 0.04f, 0.5f)); dim.raycastTarget = true; dim.rectTransform.Flood();
            var fit = Plates.Rect("Fit", _face); fit.Spread(); fit.gameObject.AddComponent<FitsInside>().Need = new Vector2(1040, 820);
            var panel = Plates.Painted("Over", fit, "panel", Color.white, 60); panel.raycastTarget = true;
            var p = panel.rectTransform; p.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -25), new Vector2(1040, 760));
            if (_overShownFor != r.time) { _overShownFor = r.time; panel.gameObject.AddComponent<SpringIn>(); PlayStats.Jot("Rematch.finished", ("Rematch.won", won ? "1" : "0"), ("Rematch.try", s.State.rematch.tries.ToString())); if (won) { Calliope.Play("star", 0.8f); Footplate.Cheer(); } }
            var ribbon = Plates.Nameboard("R", p, won ? Plates.Green : Plates.Coral); ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(700, 116));
            var t = Plates.Lettering("T", ribbon.transform, won ? "BOSS BEATEN" : "NOT THIS TIME", 50, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Inked(2.5f);
            Plates.Lettering("B", p, Roster.Enemy(Railroad.BossKind(r.mile, r.route)).Name.ToUpperInvariant(), 60, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(940, 76));
            Plates.Lettering("Sub", p, "Rematch at mile " + r.mile + ", try " + s.State.rematch.tries + "  ·  practice: nothing paid, nothing lost", 26, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(940, 36));
            // Before and now, side by side.
            var rows = s.RematchResult;
            var well = Plates.Painted("Well", p, "well", Color.white, 30); well.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -206), new Vector2(900, 236));
            var w = well.rectTransform;
            Plates.Lettering("H0", w, s.State.rematch.last.mile > 0 ? "AGAINST YOUR LAST TRY" : "AGAINST THE RUN YOU LOST", 22, Plates.Dim, TextAnchor.MiddleLeft).rectTransform.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -14), new Vector2(420, 30));
            Plates.Lettering("H1", w, "BEFORE", 22, Plates.Dim).rectTransform.Pin(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(560, -14), new Vector2(220, 30));
            Plates.Lettering("H2", w, "NOW", 22, Plates.Dim).rectTransform.Pin(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(770, -14), new Vector2(220, 30));
            for (int i = 0; i < rows.Count; i++)
            {
                float y = -58 - i * 56;
                var row = rows[i];
                Plates.Lettering("L", w, row.Label, 28, Plates.Ink, TextAnchor.MiddleLeft).rectTransform.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, y), new Vector2(420, 44));
                var b = Plates.Lettering("Be", w, row.Before, 28, Plates.Dim); b.rectTransform.Pin(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(560, y), new Vector2(220, 44)); b.resizeTextForBestFit = true; b.resizeTextMinSize = 16; b.resizeTextMaxSize = 28;
                var n = Plates.Lettering("No", w, row.Now, 28, row.Better > 0 ? new Color(0.18f, 0.49f, 0.2f) : row.Better < 0 ? Plates.Red : Plates.Ink); n.rectTransform.Pin(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(770, y), new Vector2(220, 44)); n.resizeTextForBestFit = true; n.resizeTextMinSize = 16; n.resizeTextMaxSize = 28;
            }
            bool moved = s.RematchReordered;
            string lesson = won ? (moved ? "That worked. USE THIS ORDER couples your train this way for the real run; DONE leaves it as it was." : "That worked. Your train is ready for the real run.")
                                : moved ? "Change one thing and go again. Practice changes stay in the practice unless you tap USE THIS ORDER."
                                        : "Change one thing and go again: the order of the wagons, or the ground the boss is met on.";
            var ll = Plates.Lettering("Lesson", p, lesson, 26, Plates.Ink, TextAnchor.MiddleCenter, false); ll.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -470), new Vector2(940, 70));
            ll.resizeTextForBestFit = true; ll.resizeTextMinSize = 18; ll.resizeTextMaxSize = 26;
            var again = Plates.Button("Again", p, "AGAIN", Plates.Blue, () => { if (S.RematchAgain()) { Calliope.Play("dispatch", 0.8f); Footplate.Thud(); } }, 40);
            var done = Plates.Button("Done", p, "DONE", Plates.Green, () => { if (S.CloseRun()) { Calliope.Play("claim", 0.7f); IroncladGame.Instance.Save(true); } }, 44);
            if (moved)
            {
                ((RectTransform)again.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-320, 50), new Vector2(300, 120));
                var keep = Plates.Button("Keep", p, "USE THIS ORDER", Plates.Gold, () => { if (S.KeepRematchFormation()) { Calliope.Play("build", 0.7f); Footplate.Thud(); PlayStats.Jot("Rematch.kept"); _dirty = true; } }, 30);
                ((RectTransform)keep.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(300, 120));
                ((RectTransform)done.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(320, 50), new Vector2(300, 120));
            }
            else
            {
                ((RectTransform)again.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, 50), new Vector2(440, 120));
                ((RectTransform)done.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(250, 50), new Vector2(440, 120));
            }
        }

        /// <summary>The breakdown of the run: each gun's share, what went first, the worst raiders and the tip.</summary>
        void ShowDebrief()
        {
            var d = S.Debrief; if (d == null) return;
            PlayStats.Jot("Debrief.opened", ("Debrief.tip", d.TipId));
            var card = Placard(1300, 920, "WHAT HAPPENED");
            float y = -110;
            Plates.Lettering("H", card, "WHO DID THE WORK", 28, Plates.Dim).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1100, 36));
            y -= 46;
            int shown = 0; string route = S.RouteStory;
            foreach (var w in d.Weapons)
            {
                if (shown++ >= (route != null ? 5 : 6)) break;
                var pic = CarPicture(card, w.Type); pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-500, y + 6), new Vector2(64, 64));
                var nm = Plates.Lettering("N", card, Roster.Car(w.Type).Name, 28, Plates.Ink, TextAnchor.MiddleLeft); nm.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-300, y), new Vector2(330, 50));
                Image fill; var bar = Bar(card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(180, y - 6), new Vector2(560, 38), Plates.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)w.Part, 0.02f, 1), 1);
                var bt = Plates.Lettering("T", bar.parent, Mathf.RoundToInt((float)w.Part * 100) + "%  ·  " + Readout.Count(w.Damage), 24, Color.white); bt.rectTransform.Spread(); bt.Inked(2f);
                y -= 62;
            }
            y -= 10;
            if (route != null)
            {
                var rl = Plates.Lettering("Route", card, "<b>The route:</b> " + route, 26, Plates.Ink, TextAnchor.MiddleCenter, false); rl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y + 4), new Vector2(1150, 76));
                rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 20; rl.resizeTextMaxSize = 26; rl.verticalOverflow = VerticalWrapMode.Truncate; y -= 80;
            }
            if (d.FirstOut != null) { Plates.Lettering("F", card, "First knocked out: " + d.FirstOut, 28, Plates.Ink, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 40)); y -= 44; }
            if (d.Danger != null) { Plates.Lettering("D", card, "Most dangerous: <b>" + d.Danger + "</b>, " + Mathf.RoundToInt((float)d.DangerPart * 100) + "% of the damage the train took", 28, Plates.Ink, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 40)); y -= 50; }
            var tipBox = Plates.Painted("TipBox", card, "well", Color.white, 30); tipBox.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 110));
            var tl = Plates.Lettering("T", tipBox.transform, "<b>Try:</b> " + d.Tip, 28, Plates.Ink, TextAnchor.MiddleCenter, false); tl.rectTransform.Spread(14); tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 18; tl.resizeTextMaxSize = 28;
            var ok = Plates.Button("Ok", card, "GOT IT", Plates.Green, CloseCard, 40); ((RectTransform)ok.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(360, 104));
        }
    }

    /// <summary>Breathes a glow in and out (the epic card's).</summary>
    public sealed class Throb : MonoBehaviour
    {
        Image _img; Color _c;
        void Awake() { _img = GetComponent<Image>(); _c = _img.color; }
        void Update() { float k = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.2f); _img.color = new Color(_c.r, _c.g, _c.b, _c.a * k); transform.localScale = Vector3.one * (1 + 0.012f * k); }
    }

    /// <summary>A button that keeps buying while it is held down.</summary>
    public sealed class HoldRepeat : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Action Tap;
        bool _down; float _next;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { _down = true; _next = Time.unscaledTime + 0.4f; }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { _down = false; }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { _down = false; }
        void Update() { if (_down && Time.unscaledTime >= _next) { _next = Time.unscaledTime + 0.09f; if (Tap != null) Tap(); } }
    }
}
