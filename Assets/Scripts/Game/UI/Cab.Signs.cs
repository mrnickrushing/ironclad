using System.Collections.Generic;
using Ironclad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>Words that rise out of the fight (crits, scrip, steel) and the line of news at the top of the screen.</summary>
    public sealed partial class Cab
    {
        sealed class Popped { public RectTransform Rt; public Text T; public Vector3 World; public float Age, Life; }
        readonly List<Popped> _pops = new List<Popped>();

        /// <summary>A word rising from a place in the world.</summary>
        public void Pop(Vector3 world, string text, Color color, int size = 34, float life = 1.1f)
        {
            if (_pops.Count >= 36) return;
            var l = Plates.Lettering("Pop", _fxLayer, text, size, color); l.Inked(2f);
            l.rectTransform.sizeDelta = new Vector2(360, 60);
            _pops.Add(new Popped { Rt = l.rectTransform, T = l, World = world, Life = life });
        }

        void UpdatePops()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var p = _pops[i];
                p.Age += dt;
                if (p.Age >= p.Life || p.Rt == null) { if (p.Rt != null) Destroy(p.Rt.gameObject); _pops.RemoveAt(i); continue; }
                Vector2 at;
                bool on = ToCanvas(p.World + Vector3.up * p.Age * 3.5f, out at);
                p.Rt.gameObject.SetActive(on);
                p.Rt.anchoredPosition = at;
                float k = p.Age / p.Life;
                p.Rt.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.5f, 1.15f, k / 0.15f) : 1);
                var c = p.T.color; c.a = k > 0.6f ? 1 - (k - 0.6f) / 0.4f : 1; p.T.color = c;
            }
        }

        Text _marker;

        /// <summary>A sign held over a place in the world (the BEST post), or none (null).</summary>
        public void Marker(Vector3? world, string text)
        {
            if (world == null || text == null) { if (_marker != null && _marker.gameObject.activeSelf) _marker.gameObject.SetActive(false); return; }
            if (_marker == null)
            {
                _marker = Plates.Lettering("Marker", _fxLayer, "", 34, new Color(1f, 0.86f, 0.4f), TextAnchor.LowerCenter, false); _marker.Inked(2.5f);
                _marker.rectTransform.sizeDelta = new Vector2(320, 100); _marker.rectTransform.pivot = new Vector2(0.5f, 0);
            }
            Vector2 at;
            bool on = ToCanvas(world.Value, out at);
            if (_marker.gameObject.activeSelf != on) _marker.gameObject.SetActive(on);
            _marker.rectTransform.anchoredPosition = at;
            if (_marker.text != text) _marker.text = text;
        }

        RectTransform _wire; float _wireAge;
        string _wireHeld, _wireText;

        public void Wire(string text)
        {
            if (text == null) return;
            if (CardUp) { _wireHeld = text; return; }      // a card is up: say it when the card has gone
            if (_wire != null) Destroy(_wire.gameObject);
            var img = Plates.Painted("Wire", _root, "plate", Plates.Ink, 36);
            img.rectTransform.Pin(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(Mathf.Min(1200, 130 + text.Length * 19), 76));
            var l = Plates.Lettering("T", img.transform, text, 32, Color.white, TextAnchor.MiddleCenter, false); l.rectTransform.Spread(8); l.rectTransform.offsetMin = new Vector2(8, 12);
            img.gameObject.AddComponent<CanvasGroup>().alpha = 0;
            _wire = img.rectTransform; _wireAge = 0; _wireText = text;
        }

        void UpdateWire()
        {
            if (_wire == null) { if (_wireHeld != null && !CardUp) { var t = _wireHeld; _wireHeld = null; Wire(t); } return; }
            _wireAge += Time.unscaledDeltaTime;
            var g = _wire.GetComponent<CanvasGroup>();
            g.alpha = _wireAge < 0.2f ? _wireAge / 0.2f : _wireAge > 2.6f ? 1 - (_wireAge - 2.6f) / 0.4f : 1;
            if (_wireAge > 3f) { Destroy(_wire.gameObject); _wire = null; }
        }

        static readonly Color[] RarityColors = { new Color(0.55f, 0.6f, 0.66f), new Color(0.2f, 0.56f, 0.9f), new Color(0.72f, 0.36f, 0.95f) };
        static readonly string[] RarityNames = { "COMMON", "RARE", "EPIC" };
    }
}
