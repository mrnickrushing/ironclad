using System;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>On the run's face: the hot run's chip under the hull, the valve to pull for forced draught, the slow
    /// beat when the hull is nearly gone, and the day's dispatch on the last card.</summary>
    public sealed partial class Cab
    {
        RectTransform _hotChip, _draftBtn; Text _hotText, _draftText, _whistleLabel; Image _hotBack, _draftImg;
        bool _clutched; float _hotPop; int _hotShown;

        void BuildStakes()
        {
            var chip = Plates.Painted("Hot", _face, "plate", Plates.Ink, 30); _hotBack = chip; _hotChip = chip.rectTransform;
            _hotChip.Pin(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -80), new Vector2(430, 50));
            _hotText = Plates.Lettering("T", _hotChip, "", 24, Color.white); _hotText.rectTransform.Spread(); _hotText.rectTransform.offsetMin = new Vector2(12, 8); _hotText.rectTransform.offsetMax = new Vector2(-12, -4);
            _hotText.resizeTextForBestFit = true; _hotText.resizeTextMinSize = 14; _hotText.resizeTextMaxSize = 24; _hotText.verticalOverflow = VerticalWrapMode.Truncate; _hotText.horizontalOverflow = HorizontalWrapMode.Overflow;
            chip.gameObject.SetActive(false); _hotShown = 0;

            // Over the firebox, only while the fire is hot enough to spend.
            var pull = Plates.Button("Draught", _face, "", Plates.Coral, PullValve, 24); _draftBtn = (RectTransform)pull.transform; _draftImg = pull.image;
            _draftBtn.Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 304), new Vector2(FireW, 62));
            _draftText = pull.GetComponentInChildren<Text>(); _draftText.resizeTextForBestFit = true; _draftText.resizeTextMinSize = 14; _draftText.resizeTextMaxSize = 24;
            pull.gameObject.SetActive(false);
            _whistleLabel = _whistle != null ? _whistle.GetComponentInChildren<Text>() : null;
            _clutched = false;
        }

        void PullValve()
        {
            if (!S.ForcedDraft()) return;
            Calliope.Play("hiss", 0.9f); Calliope.Play("roar", 0.7f, 1.3f); Footplate.Slam();
            if (Consist.Instance != null) Consist.Instance.VentFx();
            if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.3f);
            PlayStats.Jot("Boiler.draught", ("Run.mile", S.Run.mile.ToString()));
        }

        void OnCooled(int tier)
        {
            if (tier >= 2 && _shown == Face.Run) Wire("The hot run is over: +" + Mathf.RoundToInt((float)(tier * Roster.HotStep * 100)) + "% pay lost. Build it again");
        }

        void OnChoked()
        {
            Calliope.Play("error", 0.5f); Calliope.Play("hiss", 0.5f, 0.7f); Footplate.Alarm();
            PlayStats.Jot("Boiler.choked", ("Run.mile", S.Run != null ? S.Run.mile.ToString() : "0"));
        }

        static string GroundHint(string boss)
        {
            var s = IroncladGame.Rules; var g = s.Arena;
            if (g == null) return "";
            if (boss == "mender" && g.Id == "drylake") return " Alone out here, it mends itself fast: don't let up.";
            if (boss == "longgun" && g.Id == "boxcanyon") return " Between these walls its blast carries two wagons each way.";
            return "";
        }

        void UpdateStakes()
        {
            var s = S; var r = s.Run;
            if (r == null || _hotChip == null) return;
            bool rolling = _shown == Face.Run;

            // The hot run: quiet until it is worth something, then it says what it pays and how near the next step is.
            int tier = s.HotTier;
            bool show = rolling && r.hot >= Roster.HotEvery / 2;
            if (_hotChip.gameObject.activeSelf != show) _hotChip.gameObject.SetActive(show);
            if (show)
            {
                if (tier > _hotShown) { _hotPop = 1; Calliope.Play("clink", 0.5f, 1f + 0.06f * tier); Footplate.Rigid(0.5f); }
                _hotPop = Mathf.MoveTowards(_hotPop, 0, Time.unscaledDeltaTime * 2.5f);
                _hotChip.localScale = Vector3.one * (1 + 0.18f * _hotPop);
                _hotBack.color = tier > 0 ? Color.Lerp(new Color(0.62f, 0.2f, 0.1f), new Color(0.95f, 0.5f, 0.12f), tier / (float)Roster.HotMost) : Plates.Ink;
                int toNext = Roster.HotEvery - r.hot % Roster.HotEvery;
                _hotText.text = tier >= Roster.HotMost ? "HOT RUN  +" + Mathf.RoundToInt((float)((s.HotMult - 1) * 100)) + "% PAY  ·  FULL"
                    : tier > 0 ? "HOT RUN  +" + Mathf.RoundToInt((float)((s.HotMult - 1) * 100)) + "% PAY  ·  " + toNext + " to next"
                    : "STREAK " + r.hot + "  ·  " + toNext + " to a hot run";
            }
            _hotShown = tier;

            // Forced draught, and what a saboteur did to the fire.
            bool pull = rolling && (s.DraftReady || s.Drafting);
            if (_draftBtn.gameObject.activeSelf != pull) _draftBtn.gameObject.SetActive(pull);
            if (pull)
            {
                _draftText.text = s.Drafting ? "FORCED DRAUGHT  " + Mathf.CeilToInt((float)r.draftLeft) + "s" : "PULL THE VALVE: +" + Mathf.RoundToInt((float)((Roster.DraftRate - 1) * 100)) + "% FOR " + (int)Roster.DraftSeconds + "s";
                _draftImg.color = s.Drafting ? Plates.Gold : Color.Lerp(Plates.Coral, Plates.Gold, Mathf.PingPong(Time.unscaledTime * 2, 1) * 0.4f);
            }
            if (_fireLabel != null)
            {
                if (s.BoilerChoked) _fireLabel.text = "<color=#C8321E>CHOKED  " + Mathf.CeilToInt((float)r.choked) + "s</color>";
                else if (s.Drafting) _fireLabel.text = "<color=#C8321E>GUNS +" + Mathf.RoundToInt((float)((s.BoilerRate - 1) * 100)) + "% FASTER</color>";
            }

            // A contract that ties the whistle down.
            if (s.WhistleOff && _whistle != null)
            {
                if (_whistleLabel != null) _whistleLabel.text = "TIED\nDOWN";
                _whistle.image.color = Plates.Off; _whistleFill.fillAmount = 0; _whistle.transform.localScale = Vector3.one;
            }

            // The hull nearly gone: one slow beat, so the last stand is seen. Armed again once it is mended.
            float hull = r.hullMax > 0 ? (float)(r.hull / r.hullMax) : 1;
            if (rolling && s.Running && !_clutched && hull > 0 && hull < 0.1f)
            {
                _clutched = true;
                SlowMo.Hit(0.9f, 0.3f); Footplate.Alarm();
                if (TrackCamera.Instance != null) TrackCamera.Instance.Shake(0.2f);
            }
            else if (hull > 0.3f) _clutched = false;
        }

        /// <summary>The last card of the day's dispatch: how far it got, today's best, and the gems for its mark.</summary>
        void DispatchOver(RectTransform p, Transform well, RunState r)
        {
            var s = S;
            int reached = Railroad.Cleared(r), best = r.dispatchDay == s.DispatchDay ? Mathf.Max(s.DispatchBest, reached) : reached;
            var tl = Plates.Lettering("S", well, "Reached mile " + reached + "  <size=30>best today " + best + "</size>", 44, Plates.Ink); tl.rectTransform.Spread(8); tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 24; tl.resizeTextMaxSize = 44;
            bool paid = s.State.dispatchPaid >= r.dispatchDay;
            string line = paid ? "<color=#2E7D32>Today's dispatch is delivered. A new one tomorrow</color>"
                : reached >= Railroad.DispatchMark ? "<color=#2E7D32>Delivered: +" + Railroad.DispatchGems + " gems when you collect</color>"
                : "Reach mile " + Railroad.DispatchMark + " for " + Railroad.DispatchGems + " gems. Same train, same raiders: try again";
            Plates.Lettering("N", p, line, 28, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(940, 38));
            Plates.Lettering("C", p, s.Signed != null ? "Today's terms: " + s.Signed.Hard : "", 24, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -452), new Vector2(940, 34));
        }

        // ---- at the depot: the day's dispatch, contracts, the path, the album, the wagons' paint ----

        RectTransform Tile(string name, Vector2 anchor, float x, float y, Color colour, string icon, string label, Action tap)
        {
            var b = Plates.Button(name, _face, null, colour, tap, 26); var rt = (RectTransform)b.transform;
            rt.Pin(anchor, anchor, new Vector2(x, y), new Vector2(330, 96));
            var ic = Plates.Swatch("I", rt, Color.white); ic.sprite = Plates.Ic(icon); ic.preserveAspect = true; ic.rectTransform.Pin(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 4), new Vector2(50, 50));
            var l = Plates.Lettering("L", rt, label, 26, Color.white); l.rectTransform.Spread(); l.rectTransform.offsetMin = new Vector2(74, 10); l.rectTransform.offsetMax = new Vector2(-10, -4); l.Inked(2f);
            l.resizeTextForBestFit = true; l.resizeTextMinSize = 14; l.resizeTextMaxSize = 26;
            return rt;
        }

        static void Badge(RectTransform on)
        {
            var dot = Plates.Swatch("Dot", on, Plates.Coral); dot.sprite = Plates.Dot; dot.rectTransform.Pin(new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-8, -6), new Vector2(34, 34));
        }

        void StakesTiles()
        {
            var s = S;
            var left = new Vector2(0, 0.5f); var right = new Vector2(1, 0.5f);
            if (s.TrialOpen)
            {
                var t = Tile("Dispatch", left, 24, -70, new Color(0.25f, 0.45f, 0.6f), "bell", "TODAY'S DISPATCH\n<size=20>" + (s.DispatchPaid ? "delivered  ·  best: mile " + s.DispatchBest : s.DispatchBest > 0 ? "best: mile " + s.DispatchBest : "+" + Railroad.DispatchGems + " gems at mile " + Railroad.DispatchMark) + "</size>", ShowDispatchCard);
                if (!s.DispatchPaid) Badge(t);
            }
            if (s.ContractsOpen)
            {
                var c = s.NextContract;
                Tile("Contract", right, -24, 40, c != null ? Plates.Coral : new Color(0.45f, 0.36f, 0.28f), "tasks", "CONTRACT\n<size=20>" + (c != null ? c.Tag : "none signed") + "</size>", ShowContractCard);
            }
            if (s.State.runs > 0)
            {
                var next = s.PathNext;
                var p = Tile("Path", right, -24, -70, Plates.Gold, "medal", "CONDUCTOR'S PATH\n<size=20>" + (s.PathReady + s.MarksReady > 0 ? (s.PathReady + s.MarksReady) + " to collect" : next != null ? "next: " + next.Name : "walked to the end") + "</size>", () => Open(Page.Awards));
                if (s.PathReady + s.MarksReady > 0) Badge(p);
            }
        }

        void ShowDispatchCard()
        {
            var s = S; var t = s.DispatchNow; var terms = s.DispatchTermsNow; long shown = s.DispatchDay;
            var card = Placard(1160, 720, "TODAY'S DISPATCH");
            Plates.Lettering("N", card, t.Name + "  ·  " + terms.Name, 44, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(1040, 60));
            Plates.Lettering("B", card, "TODAY'S TERMS: " + terms.Hard, 28, Plates.Coral, TextAnchor.MiddleCenter).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(1000, 40));
            int n = t.Cars.Length + 1; float w = 150;
            for (int i = 0; i < n; i++)
            {
                string type = i == n - 1 ? "engine" : t.Cars[n - 2 - i];
                var pic = CarPicture(card, type); pic.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - (n - 1) * 0.5f) * w, -206), new Vector2(130, 130));
            }
            string rules = "One train, one contract and the same raiders for everyone in the world today, and a board for the furthest. Every wagon at level " + t.Rung + ", starting with " + Roster.Card(t.Cards[0]).Name + ". Nothing from your workshop, no AUTO fireman and no steel. Run it as often as you like.";
            var rl = Plates.Lettering("R", card, rules, 26, Plates.Ink, TextAnchor.MiddleCenter, false); rl.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -350), new Vector2(1040, 90)); rl.resizeTextForBestFit = true; rl.resizeTextMinSize = 18; rl.resizeTextMaxSize = 26;
            Plates.Lettering("W", card, s.DispatchPaid ? "<color=#2E7D32>Delivered today</color>  ·  your best: mile " + s.DispatchBest : "Reach mile " + Railroad.DispatchMark + " today for " + Railroad.DispatchGems + " gems" + (s.DispatchBest > 0 ? "  ·  your best: mile " + s.DispatchBest : ""), 28, Plates.Dim, TextAnchor.MiddleCenter, false)
                .rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -480), new Vector2(1040, 44));
            var go = Plates.Button("Go", card, "SET OFF", Plates.Green, () =>
            {
                if (S.DispatchDay != shown) { ShowDispatchCard(); return; }      // the day turned with the card open: show the new day's
                if (!S.StartDispatch()) return;
                CloseCard(); Calliope.Play("dispatch", 0.9f); Footplate.Thud();
                PlayStats.Jot("Dispatch.started", ("Trial.name", S.TrialRunning.Name), ("Contract.id", S.Run.contract));
                IroncladGame.Instance.Save();
            }, 40);
            ((RectTransform)go.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(370, 40), new Vector2(340, 110));
            var no = Plates.Button("No", card, "NOT NOW", Plates.Off, CloseCard, 38); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-370, 40), new Vector2(340, 110));
            var board = Plates.Button("Board", card, "TODAY'S BOARD", Plates.Blue, () => { if (FrontierBoards.Barred != null) Wire(FrontierBoards.Barred); else FrontierBoards.ShowDispatch(); }, 32);
            ((RectTransform)board.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(340, 110));
        }

        int _contractPage = -1;
        void ShowContractCard() { _contractPage = -1; ContractCard(); }
        void ContractCard()
        {
            var s = S;
            int pages = (Roster.Contracts.Count + 2) / 3;
            if (_contractPage < 0) _contractPage = Mathf.Max(0, Roster.Contracts.FindIndex(c => c.Id == s.State.contract)) / 3;      // opens on the one signed
            int page = _contractPage % pages;
            var card = Placard(1240, 800, "CONTRACTS");
            var help = Plates.Lettering("H", card, "Sign one before you depart: a harder run that pays for it. It holds for every run until you tear it up.", 26, Plates.Dim, TextAnchor.MiddleCenter, false);
            help.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(1120, 40)); help.resizeTextForBestFit = true; help.resizeTextMinSize = 16; help.resizeTextMaxSize = 26;
            float y = -150;
            foreach (var c in Roster.Contracts.GetRange(page * 3, Mathf.Min(3, Roster.Contracts.Count - page * 3)))
            {
                var id = c.Id; bool on = s.State.contract == id;
                var row = Plates.Painted("Row", card, "card", on ? new Color(0.76f, 0.93f, 0.72f) : Plates.Card, 26); row.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1140, 150));
                var n = Plates.Lettering("N", row.transform, c.Name + "  <size=24><color=#C8321E>" + c.Tag + "</color></size>", 32, Plates.Ink, TextAnchor.UpperLeft); n.rectTransform.Spread(); n.rectTransform.offsetMin = new Vector2(28, 0); n.rectTransform.offsetMax = new Vector2(-300, -16);
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 18; n.resizeTextMaxSize = 32; n.verticalOverflow = VerticalWrapMode.Truncate;
                var b = Plates.Lettering("B", row.transform, c.Body, 23, Plates.Dim, TextAnchor.LowerLeft, false); b.rectTransform.Spread(); b.rectTransform.offsetMin = new Vector2(28, 14); b.rectTransform.offsetMax = new Vector2(-300, -62);
                b.resizeTextForBestFit = true; b.resizeTextMinSize = 15; b.resizeTextMaxSize = 23; b.verticalOverflow = VerticalWrapMode.Truncate;
                var sign = Plates.Button("Sign", row.transform, on ? "TEAR UP" : "SIGN", on ? Plates.Off : Plates.Coral, () =>
                {
                    if (!S.SignContract(S.State.contract == id ? "" : id)) return;
                    Calliope.Play(S.State.contract.Length > 0 ? "claim" : "close", 0.7f); Footplate.Thud();
                    PlayStats.Jot("Contract.signed", ("Contract.id", S.State.contract));
                    IroncladGame.Instance.Save(); ContractCard();
                }, 32);
                ((RectTransform)sign.transform).Pin(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 2), new Vector2(260, 92));
                y -= 160;
            }
            var no = Plates.Button("No", card, "DONE", Plates.Blue, () => { CloseCard(); _dirty = true; }, 38); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(pages > 1 ? -200 : 0, 36), new Vector2(380, 100));
            if (pages > 1)
            {
                var more = Plates.Button("More", card, "MORE  " + (page + 1) + " / " + pages, Plates.Off, () => { _contractPage = (page + 1) % pages; Calliope.Play("click", 0.5f); ContractCard(); }, 34);
                ((RectTransform)more.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(200, 36), new Vector2(380, 100));
            }
        }

        /// <summary>The Conductor's Path and the album's way in, at the top of AWARDS.</summary>
        float PathRows(float y)
        {
            var s = S;
            int walked = 0; foreach (var p in Railroad.Path) if (s.PathTaken(p)) walked++;
            y = Heading(y, "THE CONDUCTOR'S PATH: " + walked + " of " + Railroad.Path.Count + " steps. Each pays once.");
            var next = s.PathNext;
            foreach (var p in Railroad.Path)
            {
                var id = p.Id; bool done = p.Done(s), taken = s.PathTaken(p);
                if (taken && p != next) continue;                     // walked: off the list
                if (!done && p != next) continue;                     // further on: one step shown at a time
                string gift = p.Gift == "gems" ? "+" + p.Amount + " gems" : "+" + Readout.Count(s.PathSteel(p)) + " steel";
                y = Entry(y, Plates.Ic("medal"), Plates.Ink, p.Name, p.Blurb + (done ? "" : "  (the next step)"), gift, Plates.Green,
                    done ? (Action)(() => { if (S.TakePath(id)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); PlayStats.Jot("Path.taken", ("Path.id", id)); IroncladGame.Instance.Save(); } }) : null, null, done);
            }
            if (next == null && s.PathReady == 0) y = Entry(y, Plates.Ic("medal"), Plates.Ink, "The path is walked", "Every step taken. You wear the title Conductor.", null, Plates.Green, null, "DONE");
            foreach (var m in Railroad.Marks)
            {
                int taken = s.MarkTaken(m);
                if (taken >= s.MarkTier(m)) continue;
                var id = m.Id;
                y = Entry(y, Plates.Ic("star"), Plates.Ink, m.Name + ": " + MarkWord(taken + 1) + " mark", Readout.Count(m.At[taken]) + " " + m.Unit, "+" + Roster.MarkGems[taken] + " gems", Plates.Green,
                    () => { if (S.TakeMark(id)) { Calliope.Play("claim", 0.8f); Footplate.Cheer(); PlayStats.Jot("Mark.taken", ("Mark.id", id)); IroncladGame.Instance.Save(); } }, null, true);
            }
            y = Entry(y, Plates.Ic("star"), Plates.Ink, "Service marks", "Three marks for every wagon and every boss, paid in gems: " + s.MarksHave + " of " + Railroad.MarksTotal + " collected.", "OPEN", Plates.Blue, ShowMarksCard);
            y = Entry(y, Plates.Ic("chart"), Plates.Ink, "The album", "Every card, raider, boss and branch you have met on the line: " + s.AlbumHave + " of " + Railroad.AlbumTotal + ". All of them gives the title Line Historian.", "OPEN", Plates.Blue, ShowAlbumCard);
            return y;
        }

        static string MarkWord(int n) { return n == 1 ? "first" : n == 2 ? "second" : "third"; }

        void ShowMarksCard()
        {
            var s = S;
            var card = Placard(1320, 760, "SERVICE MARKS");
            const int cols = 5; const float w = 244, h = 150;
            for (int i = 0; i < Railroad.Marks.Count; i++)
            {
                var m = Railroad.Marks[i];
                int tier = s.MarkTier(m);
                var cell = Plates.Painted("Cell", card, "card", tier >= m.At.Length ? new Color(0.98f, 0.9f, 0.6f) : tier > 0 ? new Color(0.86f, 0.93f, 0.82f) : Plates.Card, 20);
                cell.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i % cols - (cols - 1) * 0.5f) * (w + 8), -100 - (i / cols) * (h + 8)), new Vector2(w, h));
                var n = Plates.Lettering("N", cell.transform, m.Name, 24, Plates.Ink, TextAnchor.UpperCenter); n.rectTransform.Spread(); n.rectTransform.offsetMin = new Vector2(8, 0); n.rectTransform.offsetMax = new Vector2(-8, -8);
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 14; n.resizeTextMaxSize = 24; n.verticalOverflow = VerticalWrapMode.Truncate;
                string goal = tier >= m.At.Length ? Readout.Count(s.MarkCount(m)) + " " + m.Short : Readout.Count(s.MarkCount(m)) + " / " + Readout.Count(m.At[tier]) + " " + m.Short;
                var b = Plates.Lettering("B", cell.transform, "<color=#8A6508>" + tier + " of " + m.At.Length + " marks</color>\n" + goal, 20, Plates.Dim, TextAnchor.LowerCenter, false); b.rectTransform.Spread(); b.rectTransform.offsetMin = new Vector2(6, 12); b.rectTransform.offsetMax = new Vector2(-6, -44);
                b.resizeTextForBestFit = true; b.resizeTextMinSize = 13; b.resizeTextMaxSize = 20;
            }
            Plates.Lettering("T", card, s.MarksHave + " of " + Railroad.MarksTotal + " collected" + (s.MarksReady > 0 ? "  ·  " + s.MarksReady + " waiting on AWARDS" : ""), 28, Plates.Ink, TextAnchor.MiddleLeft).rectTransform.Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 44), new Vector2(760, 44));
            var no = Plates.Button("No", card, "CLOSE", Plates.Blue, CloseCard, 34); ((RectTransform)no.transform).Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-26, 22), new Vector2(240, 84));
        }

        void ShowAlbumCard()
        {
            var s = S;
            var card = Placard(1500, 860, "THE ALBUM");
            float y = -84;
            y = AlbumBlock(card, y, "CARDS", Roster.Cards.ConvertAll(c => new[] { "card:" + c.Id, c.Name }), new Color(0.82f, 0.9f, 0.98f));
            y = AlbumBlock(card, y, "RAIDERS AND BOSSES", Roster.Enemies.ConvertAll(e => new[] { "foe:" + e.Id, e.Name }), new Color(0.98f, 0.84f, 0.8f));
            y = AlbumBlock(card, y, "BRANCHES AND BOSS GROUNDS", Roster.Branches.FindAll(b => b.Id != Roster.MainLine).ConvertAll(b => new[] { "branch:" + b.Id, b.Name }), new Color(0.84f, 0.94f, 0.8f));
            var no = Plates.Button("No", card, "CLOSE", Plates.Blue, CloseCard, 34); ((RectTransform)no.transform).Pin(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 26), new Vector2(240, 76));
            Plates.Lettering("C", card, s.AlbumHave + " of " + Railroad.AlbumTotal + " met", 30, Plates.Ink, TextAnchor.MiddleLeft).rectTransform.Pin(new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 40), new Vector2(500, 44));
        }

        float AlbumBlock(RectTransform card, float y, string title, System.Collections.Generic.List<string[]> items, Color tint)
        {
            const int Cols = 7; const float W = 200, H = 58;
            int have = 0; foreach (var it in items) if (S.Saw(it[0])) have++;
            Plates.Lettering("H", card, title + "  " + have + " / " + items.Count, 26, Plates.Dim, TextAnchor.MiddleLeft).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(Cols * W, 34));
            y -= 38;
            for (int i = 0; i < items.Count; i++)
            {
                bool met = S.Saw(items[i][0]);
                var tile = Plates.Painted("A", card, "card", met ? tint : new Color(0.78f, 0.74f, 0.68f), 20);
                tile.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i % Cols - (Cols - 1) * 0.5f) * W, y - (i / Cols) * H), new Vector2(W - 8, H - 6));
                var l = Plates.Lettering("T", tile.transform, met ? items[i][1] : "?", 20, met ? Plates.Ink : Plates.Dim); l.rectTransform.Spread(); l.rectTransform.offsetMin = new Vector2(8, 6); l.rectTransform.offsetMax = new Vector2(-8, -4);
                l.resizeTextForBestFit = true; l.resizeTextMinSize = 11; l.resizeTextMaxSize = 20; l.verticalOverflow = VerticalWrapMode.Truncate;
            }
            return y - ((items.Count + Cols - 1) / Cols) * H - 12;
        }

        /// <summary>Paint for each kind of wagon built, under the themes.</summary>
        float PaintRows(float y)
        {
            var s = S;
            y = Heading(y, "WAGON PAINT: one kind of wagon in its own colour, over any theme. Looks only.");
            foreach (var d in Roster.Cars)
            {
                if (d.Id == "engine" || !s.Built(d.Id)) continue;
                var id = d.Id; var coat = s.CoatOf(id);
                y = Entry(y, Consist.Instance != null ? Consist.Instance.Icon(id) : null, Color.white, d.Name, coat != null ? "Painted " + coat.Name : "In the theme's colours", "PAINT", Plates.Blue, () => ShowPaintCard(id));
            }
            return y;
        }

        void ShowPaintCard(string car)
        {
            var s = S; var d = Roster.Car(car); var coat = s.CoatOf(car);
            var card = Placard(1240, 640, "PAINT");
            Plates.Lettering("N", card, d.Name + "  ·  every one of them on the train", 30, Plates.Ink).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(1100, 44));
            Plates.Lettering("G", card, "You have " + s.State.gems + " gems. A paint is bought once and can go on any wagon.", 24, Plates.Dim, TextAnchor.MiddleCenter, false).rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(1100, 36));
            int n = Roster.Paints.Count + 1; const float W = 168;
            for (int i = 0; i < n; i++)
            {
                var p = i == 0 ? null : Roster.Paints[i - 1]; string pid = p == null ? "" : p.Id;
                bool own = p == null || s.OwnsPaint(pid), on = p == null ? coat == null : coat == p;
                float x = (i - (n - 1) * 0.5f) * W;
                var sw = Plates.Painted("P", card, "card", p == null ? Plates.Card : new Color(Mathf.Min(1, (float)p.R * 0.72f), Mathf.Min(1, (float)p.G * 0.72f), Mathf.Min(1, (float)p.B * 0.72f)), 24);
                sw.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -190), new Vector2(W - 14, 150));
                var nm = Plates.Lettering("T", sw.transform, p == null ? "Theme's\nown" : p.Name, 24, p == null ? Plates.Ink : Color.white); nm.rectTransform.Spread(8); if (p != null) nm.Inked(2f);
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 14; nm.resizeTextMaxSize = 24;
                string label = on ? "ON" : own ? "WEAR" : p.Gems + " gems";
                bool can = !on && (own || s.State.gems >= p.Gems);
                var b = Plates.Button("Pick", card, label, on ? Plates.Off : own ? Plates.Green : can ? Plates.Gold : Plates.Off, () =>
                {
                    if (S.CoatOf(car) == p && p != null) return;
                    if (!S.OwnsPaint(pid) && p != null)
                    {
                        if (S.State.gems < p.Gems) { Wire("Not enough gems for " + p.Name); return; }
                        Confirm("BUY " + p.Name.ToUpperInvariant() + "?", p.Name + " paint for " + p.Gems + " gems. It is yours for good and can go on any kind of wagon. Paint only: it changes nothing about how a wagon fights.", "BUY", Plates.Gold, () =>
                        {
                            if (!S.BuyPaint(pid)) return;
                            S.Repaint(car, pid); Calliope.Play("claim", 0.8f); Footplate.Cheer();
                            PlayStats.Jot("Paint.bought", ("Paint.id", pid), ("Paint.car", car)); IroncladGame.Instance.Save(true); ShowPaintCard(car);
                        });
                        return;
                    }
                    if (S.Repaint(car, pid)) { Calliope.Play("build", 0.6f); PlayStats.Jot("Paint.worn", ("Paint.id", pid), ("Paint.car", car)); IroncladGame.Instance.Save(); ShowPaintCard(car); }
                }, 26);
                ((RectTransform)b.transform).Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, -352), new Vector2(W - 14, 76));
            }
            var no = Plates.Button("No", card, "DONE", Plates.Blue, () => { CloseCard(); _dirty = true; }, 38); ((RectTransform)no.transform).Pin(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(380, 100));
        }
    }
}
