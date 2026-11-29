using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>The run: hull, mile, scrip, a chip for every car along the bottom, the whistle; the station; the end.</summary>
    public sealed partial class Hud
    {
        sealed class Chip { public int Car; public Image Back, Plate; public Text Level, Cost; public Button Buy; public Image BuyImg; }

        /// <summary>A wagon's gift in a few words: "+25% fire", "-33% hits", "gift wasted".</summary>
        static string GiftText(Gift g)
        {
            var parts = new List<string>();
            if (g.Haste > 1e-6) parts.Add("<color=#2E7D32>+" + Mathf.RoundToInt((float)g.Haste * 100) + "% fire</color>");
            if (g.Shield > 1e-6) parts.Add("<color=#1F5F8B>-" + Mathf.RoundToInt((float)g.Shield * 100) + "% hits</color>");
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
            }
            if (parts.Count > 2) parts = parts.GetRange(0, 2);
            return string.Join("\n", parts);
        }
        readonly List<Chip> _chips = new List<Chip>();
        Image _hullFill, _mileFill, _whistleFill; Text _hullText, _mileText, _scripText, _steelText, _gemText, _speedText, _hintText, _lineText;
        RectTransform _hullBar, _hint; Button _whistle;
        float _hullFlash;

        public void HullHit()
        {
            _hullFlash = 1;
            if (Time.unscaledTime - _lastHullBuzz > 0.6f) { _lastHullBuzz = Time.unscaledTime; Haptics.Light(); }      // felt, but not a constant buzz
        }
        float _lastHullBuzz;

        /// <summary>From the second run on the depot has steel to bring home while the player is away: the moment to
        /// ask, once, whether the game may say so with a notification.</summary>
        void AfterRun() { if (S.State.runs >= 2) Reminders.AskOnce(); }

        const float AutoCollectAfter = 12;
        Text _collectLabel; float _overAuto;

        /// <summary>With AUTO on, a finished run collects itself after a few seconds and the train sets off again.</summary>
        void UpdateOver()
        {
            var s = S;
            if (!s.State.auto || !s.RunEnded || ModalOpen) return;
            var p = UnityEngine.InputSystem.Pointer.current;
            if (p != null && p.press.isPressed) _overAuto = AutoCollectAfter;      // someone is here: let them choose
            _overAuto -= Time.unscaledDeltaTime;
            if (_collectLabel != null) _collectLabel.text = "COLLECT  <size=28>" + Mathf.CeilToInt(Mathf.Max(0, _overAuto)) + "</size>";
            if (_overAuto <= 0 && s.CloseRun()) { Sfx.Play("claim", 0.6f); GameRoot.Instance.Save(true); AfterRun(); }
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
            var img = Ui.Img("Pic", parent, Color.white);
            if (TrainView.Instance != null) img.sprite = TrainView.Instance.Icon(type);
            img.preserveAspect = true;
            return img;
        }

        void BuildRun()
        {
            var r = S.Run;
            // Hull, top left.
            // One slim row along the top, the middle of the screen left to the fight: hull, pause and speed at the left,
            // the mile and the leg's route in the centre, scrip and steel at the right.
            _hullBar = Bar(_face, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(430, 58), Ui.Green, out _hullFill);
            _hullText = Ui.Label("T", _hullBar.parent, "", 28, Color.white); _hullText.rectTransform.Fill(); _hullText.Stroke(2f);

            // The mile, top centre.
            var ribbon = Ui.Ribbon("Mile", _face, Ui.Coral); ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(330, 78));
            _mileText = Ui.Label("T", ribbon.transform, "", 38, Color.white); _mileText.rectTransform.Fill(); _mileText.rectTransform.offsetMin = new Vector2(34, 17); _mileText.rectTransform.offsetMax = new Vector2(-34, 0); _mileText.Stroke(2.5f);
            Bar(_face, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(300, 14), Ui.Gold, out _mileFill);
            // Only when there is something to say: the boss's mile, a branch being ridden, the weekly trial.
            _lineText = Ui.Label("Line", _face, "", 22, Color.white); _lineText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -152), new Vector2(760, 30)); _lineText.Stroke(2f);

            // Scrip, steel and gems, top right.
            _scripText = Pill(_face, new Vector2(1, 1), new Vector2(-20, -14), 230, Ui.Art("coin"), Color.white, null, 62);
            _steelText = Pill(_face, new Vector2(1, 1), new Vector2(-262, -14), 220, Ui.Art("steel"), Color.white, null, 62);
            _gemText = Pill(_face, new Vector2(1, 1), new Vector2(-20, -84), 180, Ui.Art("gem"), Color.white, null, 62);
            _gemText.transform.parent.gameObject.SetActive(false);      // gems aren't spent while rolling: kept off the run's screen

            // Running speed and giving up, under them.
            var quit = Ui.Button("Quit", _face, "II", Ui.Off, AskRetire, 28); ((RectTransform)quit.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(462, -14), new Vector2(78, 62));
            var sp = Ui.Button("Speed", _face, "", Ui.Blue, CycleSpeed, 28); ((RectTransform)sp.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(548, -14), new Vector2(112, 62));
            _speedText = sp.GetComponentInChildren<Text>();

            // A chip for every car, in the order they stand on screen: the engine on the right.
            // They keep to the lane between the firebox (bottom left) and the whistle (bottom right).
            int n = r.cars.Count; float w = Mathf.Min(184, ChipLane / n), x0 = ChipMid - (n - 1) * w / 2;
            var gifts = S.TrainGifts();
            for (int i = 0; i < n; i++)
            {
                int car = i; var c = r.cars[i];
                var chip = new Chip { Car = i };
                chip.Back = Ui.ArtImg("Chip", _face, "card", Color.white, 26);
                chip.Back.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x0 + (n - 1 - i) * w, 12), new Vector2(w - 8, 146));
                var pic = CarPicture(chip.Back.transform, c.type); pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 46), new Vector2(Mathf.Min(w - 24, 100), Mathf.Min(w - 24, 100)));
                var name = Ui.Label("N", chip.Back.transform, Short(c.type), 22, Ui.Ink); name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -40), new Vector2(w * 0.62f, 26)); name.alignment = TextAnchor.MiddleLeft;
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 14; name.resizeTextMaxSize = 22;
                chip.Level = Ui.Label("L", chip.Back.transform, "", 22, Ui.Dim, TextAnchor.MiddleRight); chip.Level.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -40), new Vector2(w * 0.32f, 26));
                Image plate; Bar(chip.Back.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(w - 30, 12), Ui.Blue, out plate); chip.Plate = plate;
                if (i == 0) plate.transform.parent.gameObject.SetActive(false);
                chip.Buy = Ui.Button("Buy", chip.Back.transform, "", Ui.Green, () => BuyField(car), 28);
                ((RectTransform)chip.Buy.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(w - 24, 56));
                chip.Cost = chip.Buy.GetComponentInChildren<Text>(); chip.BuyImg = chip.Buy.GetComponent<Image>();
                {
                    // The price is in scrip: its coin sits at the left of the button.
                    var coin = Ui.Img("Coin", chip.Buy.transform, Color.white); coin.sprite = Ui.Art("coin"); coin.preserveAspect = true; coin.raycastTarget = false;
                    coin.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(36, 36));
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
                        var tag = Ui.ArtImg("Gift", chip.Back.transform, "plate", new Color(1, 1, 1, 0.92f), 20); tag.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(w - 8, 42));      // above the wagon's picture, not over it
                        var tl = Ui.Label("T", tag.transform, gt, 22, Ui.Ink); tl.rectTransform.Fill(); tl.rectTransform.offsetMin = new Vector2(10, 9); tl.rectTransform.offsetMax = new Vector2(-10, -5);      // clear of the bubble's lip
                        tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 12; tl.resizeTextMaxSize = 22; tl.verticalOverflow = VerticalWrapMode.Truncate;
                    }
                }
                _chips.Add(chip);
            }

            // The whistle, bottom right.
            _whistle = Ui.Button("Whistle", _face, "WHISTLE", Ui.Gold, SoundWhistle, 30);
            ((RectTransform)_whistle.transform).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 14), new Vector2(184, 128));
            _whistleFill = Ui.Img("Cool", _whistle.transform, new Color(0.1f, 0.06f, 0.04f, 0.6f), true); _whistleFill.rectTransform.Fill(6);
            _whistleFill.type = Image.Type.Filled; _whistleFill.fillMethod = Image.FillMethod.Vertical; _whistleFill.sprite = Ui.Round;

            // The junction ahead, the leg's route under the mile, and the firebox.
            _junctionTime = null;
            BuildJunction();
            BuildStrip();
            BuildFirebox();

            // One line of help while the game is new.
            var hint = Ui.ArtImg("Hint", _face, "plate", Ui.Ink, 36); _hint = hint.rectTransform;
            _hint.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -154), new Vector2(880, 54));      // under the route, over the ground ahead: never across the train
            _hintText = Ui.Label("T", _hint, "", 26, Color.white, TextAnchor.MiddleCenter, false); _hintText.rectTransform.Fill(8); _hintText.rectTransform.offsetMin = new Vector2(10, 10); _hintText.rectTransform.offsetMax = new Vector2(-10, -4);
            _hintText.resizeTextForBestFit = true; _hintText.resizeTextMinSize = 16; _hintText.resizeTextMaxSize = 26;      // one line inside the plate, never spilling out
            UpdateRun();
        }

        // The canvas is never narrower than 1920: the firebox takes 16 + 262 at the left, the whistle 184 + 20 at the right.
        const float ChipLane = 1920 - 16 - 262 - 20 - 184 - 40, ChipMid = (16 + 262 - 184 - 20) / 2f;

        void BuyField(int car)
        {
            if (S.FieldUpgrade(car)) { Sfx.Play("build", 0.5f, 1 + Mathf.Min(0.6f, S.Run.cars[car].field * 0.03f)); Haptics.Light(); }
            else Sfx.Play("error", 0.3f);
        }

        void SoundWhistle()
        {
            if (S.Whistle()) { Sfx.Play("whistle", 0.9f); Haptics.Medium(); if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.4f); if (TrainView.Instance != null) TrainView.Instance.WhistleFx(); }
            else Sfx.Play("error", 0.3f);
        }

        void CycleSpeed()
        {
            if (S.SpeedsOpen <= 1) { Toast("Build the Regulator in the workshop to run faster"); return; }
            S.SetSpeed((S.State.speed + 1) % S.SpeedsOpen);
        }

        void AskRetire()
        {
            Confirm("END THE RUN?", "The train stops here. You keep the steel earned so far: " + Format.Money(S.RunSteel) + ".", "END RUN", Ui.Coral, () => { S.Retire(); GameRoot.Instance.Save(); }, "KEEP GOING");
        }

        string Hint()
        {
            var s = S; var r = s.Run;
            if (r == null || r.phase == (int)Phase.Station) return null;
            // A boss says how to beat it, until the player has beaten a few.
            if (s.State.bosses < 12)
            {
                // The boss of this leg first; any other boss still riding after it.
                EnemyState pick = null;
                foreach (var e in r.enemies)
                    if (e.hp > 0 && Content.Enemy(e.kind).Boss && Content.Enemy(e.kind).Hint != null && (pick == null || e.kind == r.bossKind)) pick = e;
                if (pick != null) return Content.Enemy(pick.kind).Name + ": " + Content.Enemy(pick.kind).Hint;
            }
            // The junctions and the firebox, until the player has used them.
            if (s.Junction != null && s.State.junctions == 0 && s.State.runs < 8) return "Junction ahead: tap a branch to switch to it";
            if (s.Arena != null && s.State.arenas == 0 && s.State.runs < 20) return s.Arena.Name + ": " + s.Arena.Tag.ToLowerInvariant();
            if (s.State.perfects < 3 && s.State.runs < 8 && (r.mile > 1 || r.mileTime >= 8 || s.State.runs > 0) && s.Junction == null) return "Tap STOKE when the needle hits gold: your guns fire faster";
            if (PlayerPrefs.GetInt(LegendSeen, 0) == 0 && s.State.runs >= 1 && s.State.runs < 15 && r.leg.Exists(id => id != Content.MainLine) && s.Junction == null) return "Tap the route to see what each sign means";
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
            _hullFill.color = Color.Lerp(hull > 0.5f ? Ui.Green : hull > 0.25f ? Ui.Gold : Ui.Coral, Color.white, _hullFlash);
            _hullText.text = "HULL  " + Format.Money(Math.Ceiling(r.hull)) + " / " + Format.Money(r.hullMax);
            _mileText.text = "MILE " + r.mile;
            // On the Baron's mile the bar under the ribbon is his carriage's health; otherwise how far through the mile.
            EnemyState boss = null; foreach (var e in r.enemies) if (e.hp > 0 && Content.Enemy(e.kind).Boss) { boss = e; break; }
            float bar = boss != null ? (float)(boss.hp / boss.hpMax) : (float)(r.mileTime / s.MileLength);
            _mileFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(bar, 0.02f, 1), 1);
            _mileFill.color = boss != null ? Ui.Coral : Ui.Gold;
            bool rollingFace = _shown == Face.Run;
            var onBranch = s.OnBranch;
            bool say = rollingFace && (r.trial || s.BossMile || (onBranch != null && onBranch.Id != Content.MainLine));
            if (_lineText.gameObject.activeSelf != say) _lineText.gameObject.SetActive(say);
            if (_mileFill.transform.parent.gameObject.activeSelf != rollingFace) _mileFill.transform.parent.gameObject.SetActive(rollingFace);
            _hint.anchoredPosition = new Vector2(0, say ? -188 : -154);
            if (r.trial) _lineText.text = "<color=#D9B8FF>WEEKLY TRIAL</color>  ·  " + s.TrialNow.Name + (s.TrialBest > 0 ? "  ·  best this week " + s.TrialBest : "") + (s.BossMile ? "  ·  <color=#FFB347>" + Content.Enemy(Sim.BossKind(r.mile)).Name.ToUpperInvariant() + "</color>" : "");
            else
            {
                var br = s.OnBranch;
                _lineText.text = (br != null && br.Id != Content.MainLine ? "<color=#FFD36A>" + br.Name + "</color>" + (s.BossMile ? "  ·  " : "") : "")
                    + (s.BossMile ? "<color=#FFB347>" + Content.Enemy(Sim.BossKind(r.mile)).Name.ToUpperInvariant() + "</color>" : "");
            }
            UpdateJunction();
            // A new player's first junction: the fight slows right down until the switch is thrown (or the train is there).
            SlowMo.Hold = rollingFace && s.Junction != null && s.State.junctions == 0 && s.State.runs < 2 && r.switchTo == 0 && !r.trial ? 0.4f : 1;
            UpdateStrip();
            UpdateFirebox();
            _scripText.text = Format.Money(r.scrip);
            _steelText.text = Format.Money(r.steel);
            _gemText.text = s.State.gems.ToString();
            _speedText.text = "x" + s.Speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            foreach (var c in _chips)
            {
                if (c.Car >= r.cars.Count) continue;
                var car = r.cars[c.Car];
                double cost = s.FieldCost(c.Car); bool can = r.scrip >= cost;
                c.Cost.text = (car.Out ? "FIX " : "") + Format.Money(cost);
                c.BuyImg.color = can ? (car.Out ? Ui.Gold : Ui.Green) : Ui.Off;
                c.Level.text = car.Out ? "<color=#C8321E>OUT</color>" : "Lv " + (car.field + 1);
                if (car.platingMax > 0) { float p = Mathf.Clamp01((float)(car.plating / car.platingMax)); c.Plate.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, p), 1); c.Plate.color = car.Out ? Ui.Coral : Ui.Blue; }
                c.Back.color = car.Out ? new Color(1f, 0.7f, 0.66f) : Color.white;
            }
            float cool = s.WhistleEvery > 0 ? Mathf.Clamp01((float)(r.whistleIn / s.WhistleEvery)) : 0;
            _whistleFill.fillAmount = cool;
            string hint = _shown == Face.Run ? Hint() : null;
            if (_hint.gameObject.activeSelf != (hint != null)) _hint.gameObject.SetActive(hint != null);
            if (hint != null) _hintText.text = hint;
            // Left alone at a station with AUTO on, the train takes the rarest card and rolls on.
            if (_shown == Face.Station && s.State.auto) { _stationIdle += Time.unscaledDeltaTime; if (_stationIdle > 12) { _stationIdle = 0; s.PassStation(); } }
        }

        /// <summary>A card on the station table: rarity band and glow, its picture, name, what it does, which wagons it
        /// helps and, for a card that changes how the train fights, a ribbon that says so.</summary>
        void CardFace(RectTransform p, Pick pick, Vector2 at, float cw, Action take)
        {
            var def = Content.Card(pick.card); var s = S;
            const float ch = 384;
            if (pick.rarity > 0)
            {
                var glow = Ui.ArtImg("Glow", p, "card", RarityColors[pick.rarity] * new Color(1, 1, 1, pick.rarity == 2 ? 0.95f : 0.7f), 26);
                glow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(cw + 22, ch + 22));
                if (pick.rarity == 2) glow.gameObject.AddComponent<Throb>();
            }
            var card = Ui.ArtImg("Card", p, "card", Color.white, 26); card.raycastTarget = true;
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, new Vector2(cw, ch));
            var band = Ui.Img("Band", card.transform, RarityColors[pick.rarity], true); band.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(cw - 40, 46));
            Ui.Label("R", band.transform, RarityNames[pick.rarity], 26, Color.white).rectTransform.Fill();

            // Its picture: painted art if there is any for it, else its glyph on a disc of the rarity's colour.
            var art = Resources.Load<Texture2D>("UI/Cards/" + def.Id);
            float picX = def.Behaviour ? -cw / 2 + 70 : 0;
            if (art != null)
            {
                var a = Ui.Img("Art", card.transform, Color.white); a.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, 0.5f)); a.preserveAspect = true;
                a.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(picX, -64), new Vector2(70, 70));
            }
            else
            {
                var disc = Ui.Img("Disc", card.transform, Color.Lerp(RarityColors[pick.rarity], Ui.Ink, 0.25f), true); disc.sprite = Ui.Round;
                disc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(picX, -64), new Vector2(70, 70));
                var g = Ui.Img("Glyph", disc.transform, Color.white); g.sprite = Ui.Ic(def.Icon ?? "star"); g.preserveAspect = true; g.rectTransform.Fill(14);
            }
            if (def.Behaviour)
            {
                var tag = Ui.ArtImg("Tactic", card.transform, "tag", Ui.Coral, 20); tag.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(40, -68), new Vector2(cw - 140, 62));
                var tl = Ui.Label("T", tag.transform, "CHANGES HOW\nIT FIGHTS", 22, Color.white); tl.rectTransform.Fill(6); tl.lineSpacing = 0.9f; tl.Stroke(1.5f);
                tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 14; tl.resizeTextMaxSize = 22;
            }
            var nm = Ui.Label("N", card.transform, def.Name, 38, Ui.Ink); nm.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(cw - 30, 44));
            nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 22; nm.resizeTextMaxSize = 38;
            var bl = Ui.Label("B", card.transform, Content.Blurb(def, (Rarity)pick.rarity), 26, Ui.Dim, TextAnchor.MiddleCenter, false); bl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(cw - 40, 86));
            bl.resizeTextForBestFit = true; bl.resizeTextMinSize = 14; bl.resizeTextMaxSize = 26; bl.lineSpacing = 0.9f;

            // Which of the wagons coupled on it helps.
            var helps = CardHelps(def);
            if (helps.Count > 0)
            {
                float ps = 38, row = 90 + helps.Count * (ps + 4);
                var hl = Ui.Label("H", card.transform, "HELPS", 18, Ui.Dim, TextAnchor.MiddleLeft); hl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-row / 2, -268), new Vector2(84, ps));
                for (int j = 0; j < helps.Count; j++)
                {
                    var pic = CarPicture(card.transform, helps[j]); pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-row / 2 + 86 + j * (ps + 4), -268), new Vector2(ps, ps));
                }
            }
            var tb = Ui.Button("Take", card.transform, "TAKE", Ui.Green, take, 36);
            ((RectTransform)tb.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(cw - 80, 64));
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
            foreach (var c in r.cars) { var d = Content.Car(c.type); if (pick(d) && !list.Contains(c.type)) list.Add(c.type); if (list.Count == 4) break; }
            return list;
        }

        // ---- the station ----

        int _shuntFrom = -1, _stationShownFor = -1; float _stationIdle; double _overShownFor = -1;

        void BuildStation()
        {
            var s = S; var r = s.Run;
            var panel = Ui.ArtImg("Station", _face, "panel", Color.white, 60); panel.raycastTarget = true;
            panel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(1500, r.offer.Count > 0 ? 540 : 600));
            if (_stationShownFor != r.mile * 2 + (r.offer.Count > 0 ? 1 : 0)) { _stationShownFor = r.mile * 2 + (r.offer.Count > 0 ? 1 : 0); panel.gameObject.AddComponent<PopIn>(); }
            var p = panel.rectTransform;
            var ribbon = Ui.Ribbon("R", p, Ui.Gold); ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(760, 110));
            var t = Ui.Label("T", ribbon.transform, "STATION  ·  MILE " + r.mile, 46, Color.white); t.rectTransform.Fill(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Stroke(2.5f);

            if (r.offer.Count > 0)
            {
                var sub = Ui.Label("S", p, "Plating made good, hull +" + Mathf.RoundToInt((float)Content.StationHull * 100) + "%. Take one card for the rest of this run.", 28, Ui.Dim, TextAnchor.MiddleCenter, false); sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -54), new Vector2(1000, 40));      // left of the deal button
                sub.resizeTextForBestFit = true; sub.resizeTextMinSize = 20; sub.resizeTextMaxSize = 28; sub.verticalOverflow = VerticalWrapMode.Truncate;
                for (int i = 0; i < r.offer.Count; i++)
                {
                    int k = i; var pick = r.offer[i];
                    int nc = r.offer.Count; float cw = nc <= 3 ? 410 : nc == 4 ? 340 : 276, gap = cw + 22;
                    CardFace(p, pick, new Vector2((i - (nc - 1) * 0.5f) * gap, -54), cw, () => { if (S.TakeCard(k)) { Sfx.Play("claim", 0.8f); Haptics.Success(); if (Content.Card(pick.card).Behaviour) Telemetry.Log("Card.tactic", ("Card.id", pick.card)); } });
                }
                // The first deal of other cards at each station is free; after that it costs gems.
                bool free = s.FreeReroll, canRoll = free || s.State.gems >= Sim.RerollGems;
                var roll = Ui.Button("Roll", p, s.State.run.offer.Count + " OTHER CARDS  ·  " + (free ? "FREE" : Sim.RerollGems + " gems"), free ? Ui.Green : canRoll ? Ui.Grape : Ui.Off,
                    canRoll ? (Action)(() => { if (S.RerollCards()) { Sfx.Play("open", 0.7f); _stationShownFor = -1; } }) : null, 26);
                ((RectTransform)roll.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -20), new Vector2(330, 62));
                var co = s.CardOdds;
                var odds = Ui.Label("Odds", p, "Odds for each card:  Common " + Pct(co[0]) + "  ·  Rare " + Pct(co[1]) + "  ·  Epic " + Pct(co[2]), 24, Ui.Ink, TextAnchor.MiddleCenter, false);
                odds.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -90), new Vector2(1000, 28));      // clear of the cards' tops
                _stationIdle = 0;
                return;
            }

            // The card is taken: recouple the wagons if wanted, then roll on.
            var help = Ui.Label("S", p, _shuntFrom >= 0 ? "Now tap where it should go: under each wagon is what the move would change." : "Tap a wagon, then where it should go. Under each: what its neighbours give it. Raiders from behind reach the last wagon first.", 26, Ui.Dim, TextAnchor.MiddleCenter, false);
            help.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(1400, 40));
            TrainRow(p, new Vector2(0, -110), true);
            SpareRow(p, new Vector2(0, -352));
            FormationButtons(p, new Vector2(-560, 44));
            var go = Ui.Button("Go", p, "DEPART", Ui.Green, () => { if (S.Depart()) { Sfx.Play("dispatch", 0.8f); Haptics.Medium(); } }, 48);
            ((RectTransform)go.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(460, 110));
        }

        /// <summary>The wagons as they are coupled, engine on the right: tap two to swap; ✕ uncouples.</summary>
        void TrainRow(RectTransform p, Vector2 at, bool compact)
        {
            var s = S; int n = s.State.train.Count; float w = Mathf.Min(170, 1250f / (n + 1));
            var gifts = s.TrainGifts();
            float x0 = -(n) * w / 2;
            var eng = Ui.ArtImg("Engine", p, "card", new Color(0.86f, 0.8f, 0.7f), 26); eng.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + n * w, at.y), new Vector2(w - 8, 110));
            var el = Ui.Label("N", eng.transform, "ENGINE", 20, Ui.Ink, TextAnchor.LowerCenter); el.rectTransform.Fill(6); el.rectTransform.offsetMin = new Vector2(6, 14);
            CarPicture(eng.transform, "engine").rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(92, 92));
            for (int i = 0; i < n; i++)
            {
                int place = i; bool picked = _shuntFrom == i;
                var b = Ui.Button("W", p, Short(s.State.train[i]), picked ? Ui.Gold : Ui.Blue, () =>
                {
                    if (_shuntFrom < 0) _shuntFrom = place;
                    else { if (_shuntFrom != place && S.Shunt(_shuntFrom, place)) Sfx.Play("build", 0.5f); _shuntFrom = -1; }
                    _dirty = true;
                }, 24);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + (n - 1 - i) * w, at.y), new Vector2(w - 8, 110));
                var bl = b.GetComponentInChildren<Text>(); bl.alignment = TextAnchor.LowerCenter; bl.fontSize = 20;
                var bp = CarPicture(b.transform, s.State.train[i]); bp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(92, 92));
                string tagText = _shuntFrom < 0 ? GiftText(gifts[i]) : picked ? "<color=#7A5A40>moving…</color>" : ChangeText(s.ShuntPreview(_shuntFrom, i));
                if (tagText.Length > 0)
                {
                    var tg = Ui.Label("Tag", p, tagText, 24, Ui.Ink, TextAnchor.UpperCenter, true); tg.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + (n - 1 - i) * w, at.y - 112), new Vector2(w + 6, 70));
                    tg.resizeTextForBestFit = true; tg.resizeTextMinSize = 12; tg.resizeTextMaxSize = 24; tg.verticalOverflow = VerticalWrapMode.Truncate; tg.lineSpacing = 0.85f;
                }
                if (n > 1 && picked)
                {
                    var x = Ui.Button("X", b.transform, "✕", Ui.Coral, () => { _shuntFrom = -1; if (S.Uncouple(place)) Sfx.Play("close", 0.5f); _dirty = true; }, 24);
                    ((RectTransform)x.transform).Place(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8, -6), new Vector2(54, 54));
                }
            }
        }

        /// <summary>One tap to couple up a saved formation (saved on the TRAIN screen).</summary>
        void FormationButtons(RectTransform p, Vector2 at)
        {
            var s = S; int k = 0;
            for (int i = 0; i < Sim.Formations; i++)
            {
                if (s.State.formations[i].cars.Count == 0) continue;
                int slot = i;
                var b = Ui.Button("F", p, "USE " + (char)('A' + i), Ui.Blue, () => { if (S.UseFormation(slot)) { Sfx.Play("build", 0.6f); Telemetry.Log("Formation.used", ("Formation.slot", slot.ToString())); } _shuntFrom = -1; _dirty = true; }, 26);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), at + new Vector2(k * 150, 0), new Vector2(140, 76));
                k++;
            }
        }

        /// <summary>Wagons built that could be coupled on (the same kind may ride twice).</summary>
        void SpareRow(RectTransform p, Vector2 at)
        {
            var s = S;
            bool room = s.State.train.Count < s.Slots;
            var lab = Ui.Label("L", p, room ? "Room for " + (s.Slots - s.State.train.Count) + " more: couple on" : "The train is full (" + s.Slots + " wagons). Longer Train in the workshop adds a place.", 26, Ui.Dim, TextAnchor.MiddleCenter, false);
            lab.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, at.y + 34), new Vector2(1300, 34));
            if (!room) return;
            var built = s.State.cars.FindAll(c => c.id != "engine");
            float w = Mathf.Min(170, 1300f / built.Count), x0 = -(built.Count - 1) * w / 2;
            for (int i = 0; i < built.Count; i++)
            {
                string id = built[i].id;
                var b = Ui.Button("S", p, "+ " + Short(id), Ui.Green, () => { if (S.Couple(id)) Sfx.Play("build", 0.5f); _dirty = true; }, 22);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * w, at.y - 6), new Vector2(w - 8, 76));
            }
        }

        // ---- the end of the run ----

        void BuildOver()
        {
            var s = S; var r = s.Run;
            var dim = Ui.Img("Dim", _face, new Color(0.14f, 0.07f, 0.04f, 0.5f)); dim.raycastTarget = true; dim.rectTransform.Fill();
            var panel = Ui.ArtImg("Over", _face, "panel", Color.white, 60); panel.raycastTarget = true;
            var p = panel.rectTransform; p.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1040, 900));
            if (_overShownFor != r.time) { _overShownFor = r.time; panel.gameObject.AddComponent<PopIn>(); if (!r.trial) GameCenter.ReportRun(r.mile); }
            var ribbon = Ui.Ribbon("R", p, Ui.Coral); ribbon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(700, 116));
            var t = Ui.Label("T", ribbon.transform, "END OF THE LINE", 50, Color.white); t.rectTransform.Fill(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Stroke(2.5f);
            bool best = r.mile - 1 >= s.State.best[r.route] && r.mile > 1;
            Ui.Label("M", p, "MILE " + r.mile, 88, Ui.Ink).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(900, 100));
            if (r.trial) Ui.Label("L", p, "<color=#7A3FB0>WEEKLY TRIAL</color>  ·  " + s.TrialNow.Name, 30, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(900, 38));
            else Ui.Label("L", p, s.Route.Name + (best ? "  ·  <color=#C8501E>your furthest yet</color>" : "  ·  best " + s.State.best[r.route]), 30, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(900, 38));
            // How close it came: the thing that makes the next run feel winnable.
            var miss = s.NearMiss;
            if (miss != null) { var ml = Ui.Label("Miss", p, miss, 34, Ui.Coral); ml.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -212), new Vector2(940, 44)); }
            Ui.Label("K", p, Format.Money(r.kills) + " raiders turned back  ·  " + r.cards.Count + (r.cards.Count == 1 ? " card" : " cards") + (r.seals > 0 ? "  ·  <color=#7A3FB0>+" + r.seals + (r.seals == 1 ? " seal" : " seals") + "</color>" : ""), 26, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, miss != null ? -254 : -216), new Vector2(900, 36));
            var steel = Ui.ArtImg("Steel", p, "well", Color.white, 30); steel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -296), new Vector2(620, 104));
            if (r.trial)
            {
                int reached = r.mile - 1, wk = Mathf.Max(s.TrialBest, reached);
                var tl = Ui.Label("S", steel.transform, "Reached mile " + reached + "  <size=30>best this week " + wk + "</size>", 44, Ui.Ink); tl.rectTransform.Fill(8); tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 24; tl.resizeTextMaxSize = 44;
                // The next mark this week, and how far off it is.
                int mark = -1; for (int i = 0; i < Sim.TrialMarks.Length; i++) if (wk < Sim.TrialMarks[i]) { mark = i; break; }
                string prize = mark < 0 ? null : Sim.TrialTitles[mark] != null ? "the title " + Sim.TrialTitles[mark] : "the Proving Ground theme";
                Ui.Label("N", p, mark < 0 ? "<color=#2E7D32>Every mark this week is yours</color>" : "Next mark: mile " + Sim.TrialMarks[mark] + " for " + prize, 28, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 38));
                if (mark >= 0)
                {
                    Image tf; var tbar = Bar(p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -458), new Vector2(600, 42), new Color(0.55f, 0.35f, 0.75f), out tf);
                    tf.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)wk / Sim.TrialMarks[mark], 0.03f, 1), 1);
                    var tt = Ui.Label("T", tbar.parent, "mile " + wk + " of " + Sim.TrialMarks[mark], 30, Color.white); tt.rectTransform.Fill(); tt.Stroke(2f);
                }
            }
            else
            {
                var sl = Ui.Label("S", steel.transform, "+" + Format.Money(s.RunSteel) + " steel" + (r.doubled ? "  (doubled)" : ""), 52, Ui.Ink); sl.rectTransform.Fill(8);
                // What the branches paid over the main line, or the best branch passed up: route choices that show up in the pay.
                string paid = s.RoutePaid;
                if (paid != null)
                {
                    sl.rectTransform.offsetMin = new Vector2(8, 40); sl.fontSize = 46;
                    var pl = Ui.Label("Paid", steel.transform, paid, 24, Ui.Dim, TextAnchor.MiddleCenter, false); pl.rectTransform.Fill(8); pl.rectTransform.offsetMax = new Vector2(-8, -64);
                    pl.resizeTextForBestFit = true; pl.resizeTextMinSize = 16; pl.resizeTextMaxSize = 24; pl.verticalOverflow = VerticalWrapMode.Truncate;
                }
            }
            // What the next run can open, and how far there is to go.
            var unbuilt = s.Unbuilt; var next = s.NextUnlock;
            if (r.trial) { }
            else if (unbuilt.Count > 0) Ui.Label("N", p, "<color=#2E7D32>Unlocked: the " + unbuilt[0].Name + ". Build it in TRAIN</color>", 28, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -414), new Vector2(940, 40));
            else if (next != null)
            {
                Ui.Label("N", p, "Next unlock at mile " + next.Mile + " " + next.Where + ": " + next.Name, 28, Ui.Dim, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 38));
                Image fill; var bar = Bar(p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -458), new Vector2(600, 42), Ui.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)next.Have / Mathf.Max(1, next.Mile), 0.03f, 1), 1);
                var bt = Ui.Label("T", bar.parent, "mile " + next.Have + " of " + next.Mile, 30, Color.white); bt.rectTransform.Fill(); bt.Stroke(2f);
            }

            // One thing to try next time, and the whole story behind WHY?
            var brief = s.Debrief;
            if (brief != null && !r.retired)
            {
                var tip = Ui.Label("Tip", p, "<b>Try:</b> " + brief.Tip, 26, Ui.Ink, TextAnchor.MiddleCenter, false); tip.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -508), new Vector2(940, 70));
                tip.resizeTextForBestFit = true; tip.resizeTextMinSize = 18; tip.resizeTextMaxSize = 26;
                var why = Ui.Button("Why", p, "WHY?", Ui.Blue, () => ShowDebrief(), 30);
                ((RectTransform)why.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -84), new Vector2(170, 80));
            }

            float y = 190;
            if (s.CanRevive)
            {
                bool ad = AdReady(AdReward.Revive), gems = s.State.gems >= Sim.ReviveGems;
                if (ad)
                {
                    var b = Ui.Button("Revive", p, AdLabel("BACK ON THE RAILS"), Ui.Blue, () => WatchAd(AdReward.Revive, () => { Sfx.Play("star", 0.8f); Haptics.Success(); }), 32);
                    ((RectTransform)b.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, y), new Vector2(470, 120));
                }
                var g = Ui.Button("ReviveGems", p, "BACK ON THE RAILS\n<size=24>" + Sim.ReviveGems + " gems</size>", gems ? Ui.Grape : Ui.Off, gems ? (Action)(() => { if (S.Revive(true)) { Sfx.Play("star", 0.8f); GameRoot.Instance.Save(); } }) : null, 32);
                ((RectTransform)g.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(ad ? 250 : 0, y), new Vector2(470, 120));
            }
            bool dbl = !r.trial && AdReady(AdReward.DoubleRun);
            if (dbl)
            {
                var d = Ui.Button("Double", p, AdLabel("DOUBLE THE STEEL"), Ui.Gold, () => WatchAd(AdReward.DoubleRun, () => { Sfx.Play("coin", 0.9f); Haptics.Success(); }), 32);
                ((RectTransform)d.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-250, 44), new Vector2(470, 120));
            }
            var c = Ui.Button("Collect", p, "COLLECT", Ui.Green, () =>
            {
                int mile = S.Run.mile; bool trial = S.Run.trial;
                if (trial) Telemetry.Log("Trial.finished", ("Trial.name", S.TrialNow.Name), ("Trial.mile", (mile - 1).ToString()));
                if (S.CloseRun()) { Sfx.Play("claim", 0.9f); Haptics.Success(); GameRoot.Instance.Save(true); if (mile >= 20) RateSoon(); AfterRun(); }
            }, 44);
            ((RectTransform)c.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(dbl ? 250 : 0, 44), new Vector2(470, 120));
            _collectLabel = c.GetComponentInChildren<Text>(); _overAuto = AutoCollectAfter;
        }
    }

    public sealed partial class Hud
    {
        /// <summary>The breakdown of the run: each gun's share, what went first, the worst raiders and the tip.</summary>
        void ShowDebrief()
        {
            var d = S.Debrief; if (d == null) return;
            Telemetry.Log("Debrief.opened", ("Debrief.tip", d.TipId));
            var card = Card(1300, 920, "WHAT HAPPENED");
            float y = -110;
            Ui.Label("H", card, "WHO DID THE WORK", 28, Ui.Dim).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1100, 36));
            y -= 46;
            int shown = 0; string route = S.RouteStory;
            foreach (var w in d.Weapons)
            {
                if (shown++ >= (route != null ? 5 : 6)) break;
                var pic = CarPicture(card, w.Type); pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-500, y + 6), new Vector2(64, 64));
                var nm = Ui.Label("N", card, Content.Car(w.Type).Name, 28, Ui.Ink, TextAnchor.MiddleLeft); nm.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-300, y), new Vector2(330, 50));
                Image fill; var bar = Bar(card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(180, y - 6), new Vector2(560, 38), Ui.Gold, out fill);
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp((float)w.Part, 0.02f, 1), 1);
                var bt = Ui.Label("T", bar.parent, Mathf.RoundToInt((float)w.Part * 100) + "%  ·  " + Format.Money(w.Damage), 24, Color.white); bt.rectTransform.Fill(); bt.Stroke(2f);
                y -= 62;
            }
            y -= 10;
            if (route != null)
            {
                var rl = Ui.Label("Route", card, "<b>The route:</b> " + route, 26, Ui.Ink, TextAnchor.MiddleCenter, false); rl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y + 4), new Vector2(1150, 76));
                rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 20; rl.resizeTextMaxSize = 26; rl.verticalOverflow = VerticalWrapMode.Truncate; y -= 80;
            }
            if (d.FirstOut != null) { Ui.Label("F", card, "First knocked out: " + d.FirstOut, 28, Ui.Ink, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 40)); y -= 44; }
            if (d.Danger != null) { Ui.Label("D", card, "Most dangerous: <b>" + d.Danger + "</b>, " + Mathf.RoundToInt((float)d.DangerPart * 100) + "% of the damage the train took", 28, Ui.Ink, TextAnchor.MiddleCenter, false).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 40)); y -= 50; }
            var tipBox = Ui.ArtImg("TipBox", card, "well", Color.white, 30); tipBox.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1150, 110));
            var tl = Ui.Label("T", tipBox.transform, "<b>Try:</b> " + d.Tip, 28, Ui.Ink, TextAnchor.MiddleCenter, false); tl.rectTransform.Fill(14); tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 18; tl.resizeTextMaxSize = 28;
            var ok = Ui.Button("Ok", card, "GOT IT", Ui.Green, CloseCard, 40); ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(360, 104));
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
