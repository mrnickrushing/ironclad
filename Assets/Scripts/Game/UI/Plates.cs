using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Ironclad.Game
{
    /// <summary>
    /// Ironclad's interface kit, built from code: the canvas, riveted plates and nameboards (painted by
    /// Tools/art/plates_art.py), slab-serif lettering, and buttons that clank. Colours are the footplate's: boiler-black ink
    /// on cream paper, brass, signal green, signal red, enamel blue and a gem violet.
    /// </summary>
    public static class Plates
    {
        public static readonly Color Ink = new Color(0.18f, 0.105f, 0.07f, 1f);
        public static readonly Color Card = new Color(0.94f, 0.85f, 0.68f, 1f);
        public static readonly Color Dim = new Color(0.18f, 0.105f, 0.07f, 0.78f);
        public static readonly Color Off = new Color(0.7f, 0.66f, 0.6f);
        public static readonly Color Gold = new Color(0.95f, 0.68f, 0.16f);
        public static readonly Color Green = new Color(0.36f, 0.68f, 0.28f);
        public static readonly Color Blue = new Color(0.2f, 0.52f, 0.66f);
        public static readonly Color Red = new Color(0.8f, 0.26f, 0.2f);
        public static readonly Color Coral = Red;
        public static readonly Color Grape = new Color(0.55f, 0.36f, 0.72f);

        const string HeadFace = "Fonts/PatuaOne-Regular", TextFace = "Fonts/BreeSerif-Regular";
        static Font _head, _text;
        static Font HeadFont { get { return _head != null ? _head : (_head = LoadFont(HeadFace)); } }
        static Font BodyFont { get { return _text != null ? _text : (_text = LoadFont(TextFace)); } }
        static Font LoadFont(string path) { return Resources.Load<Font>(path) ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }

        // ---- layout ----

        /// <summary>An overlay canvas laid out for landscape: 1920 wide by 940 tall, growing to fit wider or taller
        /// screens (on notched iPhones that makes everything about 15% larger, so the smallest text stays readable).</summary>
        public static RectTransform Canvas(string name, Transform parent)
        {
            var root = Rect(name, parent);
            root.gameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 940);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.gameObject.AddComponent<GraphicRaycaster>();
            EnsureEvents();
            return root;
        }

        static void EnsureEvents()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var events = new GameObject("Events");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        /// <summary>Pins to one anchor point with a pivot, then sets position and size.</summary>
        public static RectTransform Pin(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        /// <summary>Stretches over the whole parent, inset by <paramref name="margin"/> on every side.</summary>
        public static RectTransform Spread(this RectTransform rt, float margin = 0)
        {
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.one * margin;
            rt.offsetMax = -Vector2.one * margin;
            return rt;
        }

        /// <summary>Stretches over the whole parent and well past it. The interface lives inside the screen's safe area, so a
        /// backdrop that only spread over its parent would stop short of the notch and the home bar.</summary>
        public static RectTransform Flood(this RectTransform rt)
        {
            rt.Spread();
            rt.offsetMin = new Vector2(-600, -600);
            rt.offsetMax = new Vector2(600, 600);
            return rt;
        }

        /// <summary>How tall <paramref name="text"/> stands when wrapped to <paramref name="width"/>, measured on the canvas
        /// <paramref name="under"/> belongs to (where a line breaks depends on the canvas scale).</summary>
        public static float Tall(Transform under, string text, int size, float width, bool bold = false)
        {
            var t = Lettering("Measure", under, text, size, Color.clear, TextAnchor.UpperCenter, bold);
            t.rectTransform.Pin(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 10));
            float h = t.preferredHeight;
            UnityEngine.Object.DestroyImmediate(t.gameObject);
            return h;
        }

        /// <summary>A full-width strip of a given height at the top or bottom of the parent.</summary>
        public static RectTransform Strip(this RectTransform rt, bool top, float y, float height, float margin = 0)
        {
            float edge = top ? 1 : 0;
            rt.anchorMin = new Vector2(0, edge);
            rt.anchorMax = new Vector2(1, edge);
            rt.pivot = new Vector2(0.5f, edge);
            rt.sizeDelta = new Vector2(-2 * margin, height);
            rt.anchoredPosition = new Vector2(0, y);
            return rt;
        }

        public static void Clear(Transform t)
        {
            while (t.childCount > 0)
            {
                var child = t.GetChild(t.childCount - 1);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        // ---- pieces ----

        public static Image Swatch(string name, Transform parent, Color color, bool rounded = false)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (rounded) Slice(img, Rounded, 1f);
            return img;
        }

        /// <summary>Lettering: Patua One for headings and buttons (<paramref name="bold"/>), Bree Serif for running text.</summary>
        public static Text Lettering(string name, Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = true)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = bold ? HeadFont : BodyFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        /// <summary>Light lettering made to read on colour or over the world: an ink outline and a drop below.</summary>
        public static Text Inked(this Text t, float width = 2.5f)
        {
            var edge = t.gameObject.AddComponent<Outline>();
            edge.effectColor = Ink;
            edge.effectDistance = new Vector2(width, -width);
            var drop = t.gameObject.AddComponent<Shadow>();
            drop.effectColor = Ink;
            drop.effectDistance = new Vector2(0, -1.8f * width);
            return t;
        }

        /// <summary>A bevelled plate button with a clank and a tap. A see-through colour makes a plain hit area.</summary>
        public static Button Button(string name, Transform parent, string label, Color color, Action onClick, int size = 40)
        {
            var face = Swatch(name, parent, color, true);
            face.raycastTarget = true;
            Sprite bevel = color.a > 0.5f ? Art("button", 46) : null;
            if (bevel != null) Slice(face, bevel, 1.5f);

            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var tint = button.colors;
            tint.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            tint.fadeDuration = 0.05f;
            button.colors = tint;
            if (onClick != null)
                button.onClick.AddListener(() =>
                {
                    Calliope.Play("click", 0.5f);
                    Footplate.Tap();
                    onClick();
                });

            if (label != null)
            {
                var words = Lettering("Label", face.transform, label, size, Color.white);
                words.rectTransform.Spread(6);
                if (bevel != null)
                {
                    words.rectTransform.offsetMin = new Vector2(8, 14);   // sit on the raised face, above the bevel
                    words.Inked(2f);
                }
            }
            return button;
        }

        /// <summary>A painted piece as an image: nine-sliced by <paramref name="border"/> so rivets and corners keep their
        /// size (<paramref name="corner"/> scales them), or whole when the border is 0.</summary>
        public static Image Painted(string name, Transform parent, string art, Color color, int border = 44, float corner = 1f)
        {
            var img = Swatch(name, parent, color);
            var piece = Art(art, border);
            if (piece == null) { if (border > 0) Slice(img, Rounded, 1f); return img; }
            if (border > 0) Slice(img, piece, corner);
            else { img.sprite = piece; img.preserveAspect = true; }
            return img;
        }

        /// <summary>The nameboard: its bolted ends keep their shape and only the middle stretches.</summary>
        public static Image Nameboard(string name, Transform parent, Color color)
        {
            var img = Swatch(name, parent, color);
            var board = Cut("ribbon#ends", "UI/Fx/ribbon", new Vector4(64, 0, 64, 0));
            if (board != null) Slice(img, board, 1f);
            return img;
        }

        static void Slice(Image img, Sprite sprite, float cornerScale)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = cornerScale;
        }

        // ---- sprites ----

        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        static Sprite Cut(string key, string resource, Vector4 border)
        {
            if (Sprites.TryGetValue(key, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resource);
            var sprite = tex == null ? null : Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>A painted piece from Resources/UI/Fx, with a border for nine-slicing; null when there is none.</summary>
        public static Sprite Art(string name, int border = 0)
        {
            return Cut("fx:" + name + ":" + border, "UI/Fx/" + name, Vector4.one * border);
        }

        /// <summary>A white glyph from Resources/UI/Ic, tinted by its Image; null when there is none.</summary>
        public static Sprite Ic(string name)
        {
            return Cut("ic:" + name, "UI/Ic/" + name, Vector4.zero);
        }

        static Sprite _round, _circle;

        /// <summary>A white rounded rectangle (radius 22 of 64), nine-sliced.</summary>
        public static Sprite Rounded
        {
            get { return _round != null ? _round : (_round = Shape(64, 22, true)); }
        }

        /// <summary>A white disc.</summary>
        public static Sprite Dot
        {
            get { return _circle != null ? _circle : (_circle = Shape(96, 48, false)); }
        }

        /// <summary>Draws a white anti-aliased rounded square (or disc, when the radius is half the size) into a sprite.</summary>
        static Sprite Shape(int size, int radius, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float inner = size - radius;
            for (int y = 0; y < size; y++)
            {
                float cy = y + 0.5f;
                float oy = cy < radius ? radius - cy : cy > inner ? cy - inner : 0;
                for (int x = 0; x < size; x++)
                {
                    float cx = x + 0.5f;
                    float ox = cx < radius ? radius - cx : cx > inner ? cx - inner : 0;
                    float coverage = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(ox * ox + oy * oy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var border = sliced ? Vector4.one * radius : Vector4.zero;
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }
    }

    /// <summary>A plate swinging into place: it scales up the last stretch with a little spring.</summary>
    public sealed class SpringIn : MonoBehaviour
    {
        const float Duration = 0.2f, From = 0.86f;
        /// <summary>The size it settles at (1 unless the plate had to shrink to fit the screen).</summary>
        public float Rest = 1;
        float _k;

        void OnEnable()
        {
            _k = 0;
            transform.localScale = new Vector3(From * Rest, From * Rest, 1);
        }

        void Update()
        {
            if (_k >= 1) return;
            _k = Mathf.Min(1, _k + Time.unscaledDeltaTime / Duration);
            float eased = 1 - (1 - _k) * (1 - _k) * (1 - _k);
            float s = (Mathf.Lerp(From, 1f, eased) + 0.05f * Mathf.Sin(Mathf.PI * eased)) * Rest;
            transform.localScale = new Vector3(s, s, 1);
        }
    }

    /// <summary>
    /// The open country behind the HUD: one finger drags the camera along, two fingers (or the mouse wheel) zoom, and a
    /// quick light touch is a tap on the world (aiming at a raider).
    /// </summary>
    public sealed class CountryPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        const float TapSlop = 20f, TapTime = 0.4f;
        readonly Dictionary<int, Vector2> _fingers = new Dictionary<int, Vector2>();
        Vector2 _pressedAt;
        float _pressedTime;

        public void OnPointerDown(PointerEventData e)
        {
            _fingers[e.pointerId] = e.position;
            _pressedAt = e.position;
            _pressedTime = Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData e)
        {
            _fingers.Remove(e.pointerId);
            if (_fingers.Count > 0 || Cab.Instance == null) return;
            bool still = Vector2.Distance(e.position, _pressedAt) < TapSlop;
            if (still && Time.unscaledTime - _pressedTime < TapTime) Cab.Instance.PointAt(e.position);
        }

        public void OnDrag(PointerEventData e)
        {
            var rig = TrackCamera.Instance;
            if (rig == null) return;
            if (_fingers.Count > 1 && _fingers.TryGetValue(e.pointerId, out var was))
            {
                Vector2 partner = Vector2.zero;
                foreach (var f in _fingers) if (f.Key != e.pointerId) { partner = f.Value; break; }
                float apart = Vector2.Distance(was, partner);
                if (apart > 1) rig.Zoom(Vector2.Distance(e.position, partner) / apart);
            }
            else rig.Pan(e.delta);
            _fingers[e.pointerId] = e.position;
        }

        public void OnScroll(PointerEventData e)
        {
            TrackCamera.Instance?.Zoom(1 + 0.08f * Mathf.Clamp(e.scrollDelta.y, -3, 3));
        }
    }

    /// <summary>On a rect spread over its parent: scales everything in it down, about the centre, until a block of
    /// <see cref="Need"/> units (centred) fits with a margin to spare. Never scales up.</summary>
    public sealed class FitsInside : MonoBehaviour
    {
        public Vector2 Need;
        public float Margin = 14;
        Vector2 _seen;

        void LateUpdate()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size == _seen || Need.x <= 0 || Need.y <= 0) return;
            _seen = size;
            float s = Mathf.Min(1f, Mathf.Min((size.x - 2 * Margin) / Need.x, (size.y - 2 * Margin) / Need.y));
            transform.localScale = new Vector3(s, s, 1);
        }
    }

    /// <summary>Keeps its rect inside the screen's safe area, clear of the notch, the island and the home bar.</summary>
    public sealed class InsideBezel : MonoBehaviour
    {
        /// <summary>Editor only: pretend insets (sides, bottom, as shares of the screen) to check a notched phone.</summary>
        public static Vector2 TestInset;
        UnityEngine.Rect _applied;

        void Update()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var safe = Screen.safeArea;
            if (Application.isEditor && TestInset != Vector2.zero)
                safe = new UnityEngine.Rect(TestInset.x * Screen.width, TestInset.y * Screen.height, (1 - 2 * TestInset.x) * Screen.width, (1 - TestInset.y) * Screen.height);
            if (safe == _applied) return;
            _applied = safe;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            rt.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
