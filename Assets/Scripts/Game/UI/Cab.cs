using System;
using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// The interface. It has four faces, picked by where the game stands: the depot (between runs), the run, a station,
    /// and the end of a run. Screens (workshop, train, awards, shop, settings) open over the depot.
    /// </summary>
    public sealed partial class Cab : MonoBehaviour
    {
        public static Cab Instance { get; private set; }
        static Railroad S { get { return IroncladGame.Rules; } }

        RectTransform _root, _fxLayer, _face, _screenRoot, _modal;
        bool _dirty = true;
        enum Face { None, Depot, Run, Station, Over }
        Face _shown = Face.None;
        Railroad _sim;

        public static Cab Create()
        {
            var go = new GameObject("Cab");
            var hud = go.AddComponent<Cab>();
            Instance = hud;
            var canvas = Plates.Canvas("Canvas", go.transform);
            hud.Build(canvas);
            return hud;
        }

        void Build(RectTransform canvas)
        {
            var pad = Plates.Swatch("Pad", canvas, new Color(0, 0, 0, 0)); pad.raycastTarget = true; pad.rectTransform.Spread();
            pad.gameObject.AddComponent<CountryPad>();
            _root = Plates.Rect("Safe", canvas); _root.Spread(); _root.gameObject.AddComponent<InsideBezel>();
            _fxLayer = Plates.Rect("Fx", _root); _fxLayer.Spread();
            _face = Plates.Rect("Face", _root); _face.Spread();
            _handLayer = Plates.Rect("Hand", _root); _handLayer.Spread();
            _screenRoot = Plates.Rect("Screen", _root); _screenRoot.Spread();
            _modal = Plates.Rect("Modal", _root); _modal.Spread();
            _sim = S;
            _sim.Stirred += OnStirred; _sim.Plans += OnPlans; _sim.FirstStation += OnFirstStation; _sim.Stoked += OnStoked; _sim.BranchTaken += OnBranchTaken; _sim.Freight += OnFreight; _sim.PresentDelivered += OnPresentDelivered; _sim.Cooled += OnCooled; _sim.Choked += OnChoked;
            if (IroncladGame.Instance.CloudOffer != null) AskCloudPick();
        }

        void OnDestroy()
        {
            if (_sim != null) { _sim.Stirred -= OnStirred; _sim.Plans -= OnPlans; _sim.FirstStation -= OnFirstStation; _sim.Stoked -= OnStoked; _sim.BranchTaken -= OnBranchTaken; _sim.Freight -= OnFreight; _sim.PresentDelivered -= OnPresentDelivered; _sim.Cooled -= OnCooled; _sim.Choked -= OnChoked; }
            if (Instance == this) Instance = null;
        }

        void OnStirred() { _dirty = true; }

        void OnFirstStation(int mile, int gems) { Wire("First time at the mile " + mile + " station: +" + gems + " gems"); Calliope.Play("claim", 0.7f); }

        void OnPlans(CarDef d) { Wire("Plans found: the " + d.Name + ". Build it in TRAIN after this run"); Calliope.Play("star", 0.8f); Footplate.Cheer(); }

        Face Wanted
        {
            get
            {
                var r = S.Run;
                if (r == null) return Face.Depot;
                return r.phase == (int)Stage.Station ? Face.Station : r.phase == (int)Stage.Over ? Face.Over : Face.Run;
            }
        }

        void Update()
        {
            if (S == null || S != _sim) return;
            if (BackPressed()) StepBack();
            WatchAdStock();
            var want = Wanted;
            if (want != _shown || _dirty)
            {
                bool changed = want != _shown;
                _shown = want; _dirty = false;
                if (changed && _screen != Page.None && want != Face.Depot) CloseScreen();
                if (changed && CardUp) CloseCard();      // a card belongs to the face it was opened over
                Plates.Clear(_face);
                _chips.Clear(); _departButton = null; _workshopButton = null; _trainButton = null; _whistle = null;
                _tubeFill = null; _junctionTime = null; _strip = null; _stripFill = null;
                switch (want)
                {
                    case Face.Depot: BuildDepot(); break;
                    case Face.Run: BuildRun(); break;
                    case Face.Station: BuildRun(); BuildStation(); break;
                    case Face.Over: BuildOver(); break;
                }
                if (_screen != Page.None) RefreshScreen();
            }
            if (_shown == Face.Run || _shown == Face.Station) UpdateRun();
            if (_shown == Face.Depot) UpdateDepot();
            if (_shown == Face.Over) UpdateOver();
            UpdateHand();
            UpdatePops();
            UpdateWire();
            UpdateRate();
        }

        public bool CardUp { get { return _modal != null && _modal.childCount > 0; } }
        /// <summary>A card or the which-save-to-keep question is open: the fight waits for the answer (the pause menu
        /// is such a card), and so do the station's and the end card's countdowns.</summary>
        public bool Holding { get { return CardUp || _cloud != null; } }
        bool ScreenOpen { get { return _screen != Page.None; } }
        bool SheetOpen { get { return false; } }

        /// <summary>A tap on the open country: point out the raider under the finger.</summary>
        public void PointAt(Vector2 screen)
        {
            if (!S.Running || Consist.Instance == null) return;
            int id = Consist.Instance.Pick(screen);
            if (id != 0 && S.Mark(id)) { Calliope.Play("click", 0.5f, 1.3f); Footplate.Tap(); }
        }

        bool ToCanvas(Vector3 world, out Vector2 canvasPos)
        {
            canvasPos = Vector2.zero;
            var cam = TrackCamera.Instance != null ? TrackCamera.Instance.Cam : null;
            if (cam == null) return false;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_fxLayer, sp, null, out canvasPos);
        }

        // ---- the first steps: a welcome, then a hand that points at the next thing to press ----

        RectTransform _handLayer, _hand, _departButton, _workshopButton, _trainButton, _firstBuild;

        /// <summary>The second wagon, once its plans are found and the steel is there: the biggest step up a new train
        /// can take, so the hand leads to it before any workshop upgrade (null: built already, or not yet affordable).</summary>
        CarDef FirstBuild
        {
            get
            {
                var s = S;
                if (s.State.cars.Count > 2 || s.State.run != null) return null;
                foreach (var d in s.Unbuilt) if (s.State.steel >= d.Steel) return d;
                return null;
            }
        }

        void Welcome()
        {
            var card = Placard(980, 600, "ALL ABOARD");
            Plates.Lettering("B", card, "The Baron's raiders hold every mile of this line.\n\nYour train fights by itself. <b>Throw the switch</b> at junctions to choose your route, and <b>stoke the firebox</b> to make every gun fire faster. Every mile pays <b>steel</b> for a stronger train.", 34, Plates.Ink, TextAnchor.UpperCenter, false)
                .rectTransform.Strip(true, -100, 300, 60);
            var go = Plates.Button("Go", card, "LET'S ROLL", Plates.Green, () => { S.State.lessonStep = 1; CloseCard(); IroncladGame.Instance.Save(); }, 46);
            ((RectTransform)go.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(460, 124));
        }

        /// <summary>What the hand should point at right now (null: nothing).</summary>
        RectTransform HandTarget()
        {
            var s = S; var r = s.Run;
            if (CardUp) return null;
            if (ScreenOpen) return _screen == Page.Train && _firstBuild != null && FirstBuild != null ? _firstBuild : null;
            if (_shown == Face.Depot && FirstBuild != null && _trainButton != null) return _trainButton;
            // The line and the firebox, for a new player: the first junction's lever, then the fire door.
            if (_shown == Face.Run && r != null && s.State.runs < 3 && !r.trial)
            {
                if (s.Junction != null && s.State.junctions == 0 && _firstLever != null && r.switchTo == 0) return _firstLever;
                if (s.Junction == null && s.State.perfects < 3 && (r.mile > 1 || r.mileTime >= 8 || s.State.runs > 0) && _stokeBtn != null) return _stokeBtn;
            }
            if (s.State.lessonStep >= 2) return null;
            if (_shown == Face.Depot)
            {
                if (s.State.runs == 0) return _departButton;
                if (s.State.upgrades.Count == 0 && s.State.steel >= s.UpgradeCost("hull")) return _workshopButton;
                if (s.State.upgrades.Count > 0 && s.State.runs >= 2) { s.State.lessonStep = 2; return null; }
                return s.State.runs <= 2 ? _departButton : null;
            }
            if (_shown == Face.Run && r != null && s.State.runs == 0)
            {
                bool bought = false; foreach (var c in r.cars) if (c.field > 0) bought = true;
                if (!bought)
                {
                    Chip best = null;
                    foreach (var c in _chips) if (c.Car < r.cars.Count && r.scrip >= s.FieldCost(c.Car) && (best == null || c.Car > best.Car)) best = c;
                    if (best != null) return (RectTransform)best.Buy.transform;
                }
                if (s.State.whistles == 0 && s.WhistleReady && r.enemies.Count >= 6 && _whistle != null) return (RectTransform)_whistle.transform;
            }
            return null;
        }

        void UpdateHand()
        {
            if (_shown == Face.Depot && S.State.lessonStep == 0 && !CardUp && S.State.runs == 0) Welcome();
            var target = HandTarget();
            if (target == null) { if (_hand != null) _hand.gameObject.SetActive(false); return; }
            if (_hand == null)
            {
                var img = Plates.Painted("Hand", _handLayer, "hand", Color.white, 0);
                _hand = img.rectTransform; _hand.sizeDelta = new Vector2(120, 120); _hand.pivot = new Vector2(0.3f, 1f);
            }
            _hand.gameObject.SetActive(true);
            var corners = new Vector3[4]; target.GetWorldCorners(corners);
            var mid = (corners[0] + corners[2]) * 0.5f;
            _hand.position = mid + new Vector3(0, (-10 + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5)) * -22) * _hand.lossyScale.y, 0);
        }

        // ---- shared pieces ----

        /// <summary>A pill with a picture and a number: steel, scrip, gems.</summary>
        Text Pill(Transform parent, Vector2 anchor, Vector2 pos, float width, Sprite icon, Color iconTint, Action tap = null, float height = 78)
        {
            float k = height / 78f;
            var img = Plates.Painted("Pill", parent, "pill", Color.white, Mathf.RoundToInt(62 * k), 2f);
            img.rectTransform.Pin(anchor, new Vector2(anchor.x, anchor.y), pos, new Vector2(width, height));
            if (icon != null) { var ic = Plates.Swatch("I", img.transform, iconTint); ic.sprite = icon; ic.preserveAspect = true; ic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12 * k, 4 * k), new Vector2(60 * k, 60 * k)); }
            var t = Plates.Lettering("T", img.transform, "", Mathf.RoundToInt(38 * k), Plates.Ink, TextAnchor.MiddleRight); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(76 * k, 10 * k); t.rectTransform.offsetMax = new Vector2(-24 * k, -2 * k);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.RoundToInt(22 * k); t.resizeTextMaxSize = Mathf.RoundToInt(38 * k);
            if (tap != null) { img.raycastTarget = true; img.gameObject.AddComponent<Button>().onClick.AddListener(() => tap()); }
            return t;
        }

        /// <summary>A bar: a dark well with a coloured fill. Returns the fill (set its anchorMax.x).</summary>
        RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color colour, out Image fill)
        {
            var well = Plates.Swatch("Bar", parent, new Color(0.18f, 0.1f, 0.07f, 0.92f), true); well.rectTransform.Pin(anchor, pivot, pos, size);
            fill = Plates.Swatch("Fill", well.transform, colour, true);
            var f = fill.rectTransform; f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = new Vector2(4, 4); f.offsetMax = new Vector2(-4, -4);
            return f;
        }

        // ---- placards: pinned over the whole picture ----

        /// <summary>A placard pinned up in the middle over the darkened line; returns it, ready to fill.</summary>
        RectTransform Placard(float width, float height, string title)
        {
            if (_wire != null) { if (_wireAge < 1.6f) _wireHeld = _wireText; Destroy(_wire.gameObject); _wire = null; }
            Plates.Clear(_modal);
            var dim = Plates.Swatch("Dim", _modal, new Color(0.14f, 0.07f, 0.04f, 0.62f)); dim.raycastTarget = true; dim.rectTransform.Flood();
            var card = Plates.Painted("Card", _modal, "panel", Color.white, 60);
            card.raycastTarget = true;
            // A tall card (the debrief, the credits) must still fit a wide phone, where the canvas is 940 tall less the
            // home bar: it and the nameboard standing 50 above it shrink together, and sit that much lower.
            const float Rise = 50, Margin = 12;
            float room = ((RectTransform)_modal).rect.height - Margin, fit = room > 0 && height + Rise > room ? room / (height + Rise) : 1;
            card.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, fit < 1 ? -Rise * fit / 2 : 0), new Vector2(width, height));
            card.gameObject.AddComponent<SpringIn>().Rest = fit;
            var ribbon = Plates.Nameboard("Ribbon", card.transform, Plates.Coral);
            ribbon.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(Mathf.Min(width + 40, 700), 116));
            var t = Plates.Lettering("Title", ribbon.transform, title, 50, Color.white); t.rectTransform.Spread(); t.rectTransform.offsetMin = new Vector2(40, 24); t.rectTransform.offsetMax = new Vector2(-40, 0); t.Inked(2.5f);
            Calliope.Play("open", 0.5f);
            return card.rectTransform;
        }

        void CloseCard() { Plates.Clear(_modal); }

        /// <summary>A card with two buttons asking for a yes or a no.</summary>
        void Confirm(string title, string body, string yes, Color yesColour, Action onYes, string no = "CANCEL")
        {
            // The card grows with its text, so a long warning never runs under the buttons.
            float tall = Mathf.Max(220, Mathf.Ceil(Plates.Tall(_modal, body, 32, 780)) + 12);
            var card = Placard(880, 280 + tall, title);
            var b = Plates.Lettering("B", card, body, 32, Plates.Ink, TextAnchor.UpperCenter, false); b.rectTransform.Strip(true, -96, tall, 50);
            var y = Plates.Button("Yes", card, yes, yesColour, () => { CloseCard(); onYes(); }, 40); ((RectTransform)y.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(205, 44), new Vector2(380, 110));
            var n = Plates.Button("No", card, no, Plates.Off, CloseCard, 40); ((RectTransform)n.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-205, 44), new Vector2(380, 110));
        }

        // ---- the back button: Android's (and Escape at a keyboard in the Editor) ----

        static bool BackPressed()
        {
#if UNITY_ANDROID || UNITY_EDITOR
            var keys = UnityEngine.InputSystem.Keyboard.current;   // Android reports its back button as Escape
            return keys != null && keys.escapeKey.wasPressedThisFrame;
#else
            return false;
#endif
        }

        /// <summary>Steps out of whatever is on top: the review plate, a card (by pressing its own way out, as a tap
        /// would), a theme being tried on, then the open screen. A card with no way out (the welcome, the depot's
        /// steel, which save to keep) waits for its answer. With nothing left to close, it asks before leaving.</summary>
        void StepBack()
        {
            if (_cloud != null) return;
            if (CardUp) { PressWayOut(_modal); return; }
            if (Consist.PreviewSkin != null) { Consist.PreviewSkin = null; Calliope.Play("close", 0.5f); _dirty = true; return; }
            if (ScreenOpen) { CloseScreen(); return; }
            AskLeave();
        }

        /// <summary>Back with nothing left to close: ask before leaving, so a stray press at the depot or on the line
        /// doesn't drop the player out of the game. Back again (or STAY) keeps them here.</summary>
        void AskLeave()
        {
            Calliope.Play("open", 0.4f);
            Confirm("LEAVE IRONCLAD?", "Your train, depot and this run are saved. You can pick up right where you are.", "LEAVE", Plates.Coral,
                () => { IroncladGame.Instance.Save(); Handbill.StepOff(); }, "STAY");
        }

        /// <summary>The names cards give their way out, most cautious first (CANCEL before SAVE on the rename card).</summary>
        static readonly string[] WaysOut = { "No", "Later", "Back", "Ok" };

        static bool PressWayOut(Transform card)
        {
            var buttons = card.GetComponentsInChildren<Button>();
            foreach (string way in WaysOut)
                foreach (var b in buttons)
                    if (b.name == way && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }

        // ---- ads: always the player's choice ----

        /// <summary>Whether this reward can be had for an ad right now (or at once, with the Conductor's Pass).</summary>
        bool AdReady(PrizeKind reward) { return S.PrizeOffered(reward) && (S.SkipsAds || RewardedAds.Stocked); }

        bool _adStocked;
        /// <summary>An advert that finishes loading while the end card or the depot's card is open puts its button there
        /// at once (they were drawn without it), instead of only the next time they open.</summary>
        void WatchAdStock()
        {
            bool now = RewardedAds.Stocked;
            if (now == _adStocked) return;
            _adStocked = now;
            if (!now) return;
            if (_shown == Face.Over) _dirty = true;
            if (_depotCard != null && CardUp) { CloseCard(); ShowDepotCard(); }
        }

        void WatchAd(PrizeKind reward, Action done)
        {
            if (S.SkipsAds) { if (S.PayPrize(reward)) { IroncladGame.Instance.Save(); PlayStats.Jot("Ad.skippedWithPass", ("Ad.reward", reward.ToString())); done(); } return; }
            PlayStats.Jot("Ad.offered", ("Ad.reward", reward.ToString()));
            if (!RewardedAds.Stocked && !Application.isEditor)
            {
                PlayStats.Jot("Ad.unavailable", ("Ad.reward", reward.ToString()));
                Wire("No ad is ready just now. Try again in a moment.");
                return;
            }
            RewardedAds.Screen(ok =>
            {
                if (!ok) { PlayStats.Jot("Ad.unfinished", ("Ad.reward", reward.ToString())); Wire("The ad wasn't finished, so nothing was given."); return; }
                if (S.PayPrize(reward)) { IroncladGame.Instance.Save(); PlayStats.Jot("Ad.watched", ("Ad.reward", reward.ToString())); done(); }
            });
        }

        string AdLabel(string what) { return S.SkipsAds ? what : what + "\n<size=24>watch an ad</size>"; }

        // ---- the welcome back ----

        /// <summary>Back from the background: if the depot has steel waiting and no run is on, show it.</summary>
        public void ShowIdlePay()
        {
            IroncladGame.Instance.IdleShown();
            if (S.Run == null && S.DepotSteel >= 1 && S.DepotSeconds >= 300 && !CardUp) ShowDepotCard();
        }

        RectTransform _cloud;

        /// <summary>Another device left a later logbook in iCloud: the player picks which to keep; nothing is overwritten unasked.
        /// On Android the save is in Google Play Games, and may be this phone's own from before a reinstall.</summary>
        public void AskCloudPick()
        {
            var cloud = IroncladGame.Instance.CloudOffer; var meta = IroncladGame.Instance.PendingStamp;
            if (cloud == null || _cloud != null) return;
            _cloud = Plates.Swatch("Cloud", _root, new Color(0.14f, 0.07f, 0.04f, 0.7f)).rectTransform;
            _cloud.Flood(); _cloud.GetComponent<Image>().raycastTarget = true;
            var box = Plates.Painted("Box", _cloud, "panel", Color.white, 60).rectTransform;
            box.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 640));
            bool play = PlayCloud.Supported;
            Plates.Lettering("T", box, play ? "CONTINUE FROM YOUR SAVED GAME?" : "CONTINUE FROM YOUR OTHER DEVICE?", 48, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(860, 80));
            int theirs = meta != null ? meta.Progress : new Railroad(cloud).Stars;
            Plates.Lettering("B", box, (play ? "Your Google Play Games account has a saved game: <b>" : "iCloud has a newer save from another device: <b>") + theirs + " miles</b> across its lines, saved " + Readout.Clock(Math.Max(0, Logbook.Now - cloud.writtenAt)) + " ago.\n\n"
                + "This device has <b>" + S.Stars + " miles</b>.\n\nThe one you don't pick is replaced.", 34, Plates.Ink, TextAnchor.UpperCenter, false)
                .rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(820, 330));
            PlayStats.Jot("Cloud.offered", ("Cloud.miles", theirs.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Cloud.localMiles", S.Stars.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            var yes = Plates.Button("Yes", box, play ? "USE SAVED GAME" : "USE ICLOUD", Plates.Blue, () => { PlayStats.Jot("Cloud.choice", ("Cloud.kept", "cloud")); Destroy(_cloud.gameObject); _cloud = null; IroncladGame.Instance.SettleCloud(true); }, 42);
            ((RectTransform)yes.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(215, 46), new Vector2(400, 116));
            var no = Plates.Button("No", box, "KEEP THIS ONE", Plates.Off, () => { PlayStats.Jot("Cloud.choice", ("Cloud.kept", "local")); Destroy(_cloud.gameObject); _cloud = null; IroncladGame.Instance.SettleCloud(false); }, 42);
            ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-215, 46), new Vector2(400, 116));
        }
    }
}
