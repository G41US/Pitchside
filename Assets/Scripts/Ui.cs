using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pitchside
{
    // Shared look and building blocks for every screen.
    public static class Ui
    {
        public static readonly Color Ink = new Color(0.02f, 0.06f, 0.055f), Panel = new Color(0.045f, 0.115f, 0.105f, 0.95f),
            PanelUp = new Color(0.085f, 0.18f, 0.165f, 0.97f), Chalk = new Color(0.95f, 0.95f, 0.91f), Muted = new Color(0.62f, 0.71f, 0.68f),
            Accent = new Color(1f, 0.45f, 0.2f), Blue = new Color(0.04f, 0.52f, 1f), Red = new Color(1f, 0.27f, 0.23f),
            Green = new Color(0.2f, 0.78f, 0.35f), Gray = new Color(0.56f, 0.56f, 0.58f);

        static Font body, bold;
        public static Sprite circle, rounded, shield, shieldHalf;
        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

        public static void Init()
        {
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            body = Resources.Load<Font>("Fonts/Body");
            bold = Resources.Load<Font>("Fonts/Bold");
            if (!body) body = fallback;
            if (!bold) bold = fallback;
            circle = MakeSprite(128, 0, (x, y) => 64 - Mathf.Sqrt((x - 64) * (x - 64) + (y - 64) * (y - 64)));
            rounded = MakeSprite(64, 22, (x, y) =>
            {
                // Signed distance to a rounded square.
                float dx = Mathf.Max(Mathf.Abs(x - 32) - 10, 0), dy = Mathf.Max(Mathf.Abs(y - 32) - 10, 0);
                return 22 - Mathf.Sqrt(dx * dx + dy * dy);
            });
            shield = MakeSprite(128, 0, Shield);
            shieldHalf = MakeSprite(128, 0, (x, y) => Mathf.Min(Shield(x, y), x - 64));
        }

        static float Shield(float x, float y)
        {
            float w = 54;
            if (y < 74) w *= Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((74 - y) / 72f, 2.2f)));
            return Mathf.Min(w - Mathf.Abs(x - 64), 124 - y);
        }

        // inside(x, y) is the distance in pixels to the edge, positive inside.
        static Sprite MakeSprite(int size, int border, Func<float, float, float> inside)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(inside(x + 0.5f, y + 0.5f)));
            t.SetPixels(px);
            t.Apply(true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }

        static Sprite IconSprite(string name)
        {
            if (icons.TryGetValue(name, out var s)) return s;
            var t = Resources.Load<Texture2D>("Icons/" + name);
            if (t) s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            else Debug.LogWarning("Missing icon " + name);
            return icons[name] = s;
        }

        // ---------- Layout ----------

        public static RectTransform Node(string name, Component parent)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent.transform, false);
            return (RectTransform)g.transform;
        }

        public static void Stretch(RectTransform r, float inset = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Place(Graphic g, Vector2 min, Vector2 max, Vector2 pos, Vector2 size) => Place(g.rectTransform, min, max, pos, size);

        public static void Place(RectTransform r, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            r.anchorMin = min;
            r.anchorMax = max;
            r.pivot = min == max ? min : new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        // Fixed-size item whose own point `at` sits on the parent's point `at`, moved by pos.
        public static T At<T>(T g, float ax, float ay, float x, float y, float w, float h) where T : Component
        {
            var a = new Vector2(ax, ay);
            Place((RectTransform)g.transform, a, a, new Vector2(x, y), new Vector2(w, h));
            return g;
        }

        // Fills a share of the parent's width (x0..x1), inset from its top and bottom.
        public static T Column<T>(T g, float x0, float x1, float left, float right, float top, float bottom) where T : Component
        {
            var r = (RectTransform)g.transform;
            r.anchorMin = new Vector2(x0, 0);
            r.anchorMax = new Vector2(x1, 1);
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
            return g;
        }

        // Full-width strip measured from the parent's top.
        public static T Strip<T>(T g, float y, float h, float side = 0) where T : Component
        {
            var r = (RectTransform)g.transform;
            r.anchorMin = new Vector2(0, 1);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1);
            r.offsetMin = new Vector2(side, -y - h);
            r.offsetMax = new Vector2(-side, -y);
            return g;
        }

        // ---------- Parts ----------

        public static Image Img(Component parent, string name, Sprite s, Color c)
        {
            var img = Node(name, parent).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            if (s && s.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Txt(Component parent, string s, int size, Color c, TextAnchor a, FontStyle st)
        {
            var t = Node("Text", parent).gameObject.AddComponent<Text>();
            t.font = st == FontStyle.Bold ? bold : body;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow; // short rows were clipping the text away
            return t;
        }

        public static Image Icon(Component parent, string name, Color c)
        {
            var i = Img(parent, name, IconSprite(name), c);
            i.raycastTarget = false;
            return i;
        }

        public static Image IconTile(Component parent, string name, Color c)
        {
            var tile = Img(parent, "Tile", rounded, c);
            tile.raycastTarget = false;
            var i = Icon(tile, name, Color.white);
            i.rectTransform.anchorMin = Vector2.one * 0.19f;
            i.rectTransform.anchorMax = Vector2.one * 0.81f;
            i.rectTransform.offsetMin = i.rectTransform.offsetMax = Vector2.zero;
            return tile;
        }

        // Two-tone shield in the club's colours.
        public static RectTransform Crest(Component parent, Club c, float size)
        {
            var root = Node("Crest", parent);
            root.sizeDelta = Vector2.one * size;
            void Layer(Sprite s, Color col, float inset)
            {
                var l = Img(root, "Layer", s, col);
                Stretch(l.rectTransform, inset);
                l.raycastTarget = false;
            }
            Layer(shield, Chalk, 0);
            Layer(shield, c.shirt, size * 0.045f);
            Layer(shieldHalf, Color.Lerp(c.shirt, c.shorts, 0.45f), size * 0.045f);
            if (size < 60) return root;
            var t = Txt(root, c.code, Mathf.RoundToInt(size * 0.32f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            t.rectTransform.anchoredPosition = new Vector2(0, size * 0.05f);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.55f);
            o.effectDistance = Vector2.one * Mathf.Max(1.5f, size * 0.014f);
            return root;
        }

        // Contact-style avatar: initials on a disc.
        public static Image Avatar(Component parent, Footballer p, Color c)
        {
            var a = Img(parent, "Avatar", circle, c);
            a.raycastTarget = false;
            var t = Txt(a, $"{p.name[0]}{p.Surname[0]}", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.45f);
            return a;
        }

        public static Tap Button(Component parent, string label, Color c, Action act, int size = 34)
        {
            var b = Img(parent, label, rounded, c);
            var dark = c == Accent || c == Chalk;
            Stretch(Txt(b, label, size, dark ? Ink : Chalk, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);
            return OnTap(b, act);
        }

        public static Tap OnTap(Graphic g, Action act)
        {
            var t = g.gameObject.AddComponent<Tap>();
            t.act = act;
            return t;
        }

        // Vertical list; returns the content holder to add Strip()s to. Height is the total of the rows.
        public static RectTransform List(RectTransform area, float height)
        {
            var hit = area.gameObject.AddComponent<Image>(); // catches drags in the gaps between rows
            hit.color = Color.clear;
            area.gameObject.AddComponent<RectMask2D>();
            var content = Node("Content", area);
            Strip(content, 0, height);
            var s = area.gameObject.AddComponent<ScrollRect>();
            s.horizontal = false;
            s.content = content;
            s.viewport = area;
            s.scrollSensitivity = 40;
            return content;
        }

        public static string Num(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    // Acts on release, so it can sit in a scrolling list.
    public class Tap : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action act;
        public void OnPointerDown(PointerEventData e) => transform.localScale = Vector3.one * 0.97f;
        public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
        public void OnPointerClick(PointerEventData e) => act?.Invoke();
    }
}
