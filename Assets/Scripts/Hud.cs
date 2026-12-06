using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Pitchside
{
    public class Hud : MonoBehaviour
    {
        const string Repo = "G41US/Pitchside";
        static readonly Color Blue = new Color(0.04f, 0.52f, 1f), Red = new Color(1f, 0.23f, 0.19f),
            Green = new Color(0.2f, 0.78f, 0.35f), Gray = new Color(0.56f, 0.56f, 0.58f),
            Card = new Color(0.11f, 0.11f, 0.12f, 0.97f), Row = new Color(0.17f, 0.17f, 0.18f);

        Font font;
        Sprite circle, rounded;
        Text score, clock, bannerText, status, updateLabel, versionText;
        GameObject settings, bannerBox;
        Image power;
        Stick stick;
        Hold shootBtn;
        float charge;
        string apkUrl;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = MakeSprite(128, 64, 0);
            rounded = MakeSprite(64, 22, 22);

            if (!FindObjectOfType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            // Everything interactive lives inside the safe area (camera cutout, rounded corners, nav bar).
            var safe = Rect("Safe", transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();
            var pad = Rect("Pad", safe);
            Stretch(pad, 28);

            // Scoreboard, top-left, broadcast style.
            var board = Img(pad, "Score", rounded, new Color(0.05f, 0.06f, 0.1f, 0.88f));
            Place(board, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(420, 72));
            score = Txt(board, "PIT  0 - 0  RIV", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(score.rectTransform, 22);
            clock = Txt(board, "0'", 30, new Color(1f, 0.85f, 0.2f), TextAnchor.MiddleRight, FontStyle.Bold);
            Stretch(clock.rectTransform, 22);

            // Pause / settings, top-right.
            var pause = Img(pad, "Pause", circle, new Color(0.05f, 0.06f, 0.1f, 0.75f));
            Place(pause, Vector2.one, Vector2.one, Vector2.zero, new Vector2(84, 84));
            for (int i = -1; i <= 1; i += 2)
            {
                var bar = Img(pause, "Bar", rounded, Color.white);
                Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i * 9, 0), new Vector2(9, 30));
                bar.raycastTarget = false;
            }
            pause.gameObject.AddComponent<Hold>().down = OpenSettings;

            // Joystick, bottom-left.
            var stickBase = Img(pad, "Stick", circle, new Color(1, 1, 1, 0.14f));
            Place(stickBase, Vector2.zero, Vector2.zero, new Vector2(40, 30), new Vector2(300, 300));
            var knob = Img(stickBase, "Knob", circle, new Color(1, 1, 1, 0.55f));
            Place(knob, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            knob.raycastTarget = false;
            stick = stickBase.gameObject.AddComponent<Stick>();
            stick.knob = knob.rectTransform;

            // Action buttons, bottom-right.
            shootBtn = Button(pad, "SHOOT", Red, new Vector2(-40, 40), 200, 38);
            shootBtn.down = () => charge = 0.0001f;
            shootBtn.up = () => { Match.I.ShootReleased(charge); charge = 0; };
            Button(pad, "PASS", Blue, new Vector2(-270, 30), 160, 32).down = () => Match.I.PassPressed();
            var sprint = Button(pad, "SPRINT", Green, new Vector2(-60, 270), 150, 28);
            sprint.down = () => Match.I.sprintHeld = true;
            sprint.up = () => Match.I.sprintHeld = false;
            Button(pad, "SWITCH", Gray, new Vector2(-250, 230), 120, 24).down = () => Match.I.SwitchPressed();

            var powerBack = Img(pad, "Power", rounded, new Color(0, 0, 0, 0.5f));
            Place(powerBack, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-60, 255), new Vector2(160, 16));
            powerBack.raycastTarget = false;
            power = Img(powerBack, "Fill", rounded, new Color(1f, 0.85f, 0.2f));
            power.rectTransform.anchorMin = Vector2.zero;
            power.rectTransform.anchorMax = new Vector2(0, 1);
            power.rectTransform.offsetMin = power.rectTransform.offsetMax = Vector2.zero;
            power.raycastTarget = false;
            powerBack.gameObject.SetActive(false);

            // Centre banner.
            var bb = Img(pad, "Banner", rounded, new Color(0.05f, 0.06f, 0.1f, 0.85f));
            Place(bb, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(620, 150));
            bannerText = Txt(bb, "", 72, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(bannerText.rectTransform);
            bannerBox = bb.gameObject;
            bannerBox.SetActive(false);

            BuildSettings(transform);
        }

        Hold Button(Transform parent, string label, Color c, Vector2 offset, float size, int fontSize)
        {
            var img = Img(parent, label, circle, new Color(c.r, c.g, c.b, 0.85f));
            Place(img, new Vector2(1, 0), new Vector2(1, 0), offset, new Vector2(size, size));
            img.rectTransform.pivot = new Vector2(1, 0);
            var t = Txt(img, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            t.raycastTarget = false;
            return img.gameObject.AddComponent<Hold>();
        }

        void Update()
        {
            var m = Match.I;
            if (!m) return;
            score.text = $"{m.home.code}  {m.home.score} - {m.away.score}  {m.away.code}";
            clock.text = Mathf.FloorToInt(m.Minute) + "'";

            if (charge > 0 && shootBtn.held) charge = Mathf.Min(1f, charge + Time.unscaledDeltaTime * 1.1f);
            power.transform.parent.gameObject.SetActive(charge > 0);
            power.rectTransform.anchorMax = new Vector2(charge, 1);

            m.stick = stick.value;
            bool show = !string.IsNullOrEmpty(m.banner);
            if (bannerBox.activeSelf != show) bannerBox.SetActive(show);
            if (show) bannerText.text = m.banner;
            if (m.over && !settings.activeSelf) OpenSettings();
        }

        // ---------- Settings (iOS-style grouped sheet) ----------

        void BuildSettings(Transform root)
        {
            var dim = Img(root, "Settings", null, new Color(0, 0, 0, 0.55f));
            Stretch(dim.rectTransform);
            settings = dim.gameObject;

            var card = Img(dim, "Card", rounded, Card);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 700));

            var title = Txt(card, "Settings", 46, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(400, 60));
            title.rectTransform.pivot = new Vector2(0, 1);

            var done = Txt(card, "Done", 36, Blue, TextAnchor.MiddleRight, FontStyle.Bold);
            Place(done.rectTransform, Vector2.one, Vector2.one, new Vector2(-40, -36), new Vector2(160, 60));
            done.rectTransform.pivot = Vector2.one;
            done.gameObject.AddComponent<Hold>().down = CloseSettings;

            float y = -140;
            var verRow = RowAt(card, ref y, "Version");
            versionText = Txt(verRow, Application.version, 32, Gray, TextAnchor.MiddleRight, FontStyle.Normal);
            Stretch(versionText.rectTransform, 30);

            var upd = RowAt(card, ref y, "");
            updateLabel = upd.GetComponentInChildren<Text>();
            updateLabel.text = "Check for Updates";
            updateLabel.color = Blue;
            upd.gameObject.AddComponent<Hold>().down = OnUpdatePressed;

            status = Txt(card, "", 26, Gray, TextAnchor.UpperLeft, FontStyle.Normal);
            Place(status.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y + 10), new Vector2(-80, 40));
            status.rectTransform.pivot = new Vector2(0.5f, 1);
            y -= 50;

            var resume = RowAt(card, ref y, "Resume");
            resume.GetComponentInChildren<Text>().color = Blue;
            resume.gameObject.AddComponent<Hold>().down = CloseSettings;

            var restart = RowAt(card, ref y, "Restart Match");
            restart.GetComponentInChildren<Text>().color = Red;
            restart.gameObject.AddComponent<Hold>().down = () => { Match.I.Restart(); CloseSettings(); };

            settings.SetActive(false);
        }

        RectTransform RowAt(Image card, ref float y, string label)
        {
            var row = Img(card, label, rounded, Row);
            Place(row, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y), new Vector2(-80, 96));
            row.rectTransform.pivot = new Vector2(0.5f, 1);
            var t = Txt(row, label, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
            Stretch(t.rectTransform, 30);
            t.raycastTarget = false;
            y -= 112;
            return row.rectTransform;
        }

        void OpenSettings()
        {
            settings.SetActive(true);
            Match.I.paused = true;
            Time.timeScale = 0;
            if (Match.I.over) status.text = $"Full time: {Match.I.home.code} {Match.I.home.score} - {Match.I.away.score} {Match.I.away.code}";
        }

        void CloseSettings()
        {
            if (Match.I.over) Match.I.Restart();
            settings.SetActive(false);
            Match.I.paused = false;
            Time.timeScale = 1;
        }

        void OnUpdatePressed()
        {
            if (!string.IsNullOrEmpty(apkUrl)) { Application.OpenURL(apkUrl); return; }
            StartCoroutine(CheckUpdate());
        }

        [Serializable] class Release { public string tag_name; public Asset[] assets; }
        [Serializable] class Asset { public string name; public string browser_download_url; }

        static int BuildNumber(string v)
        {
            var parts = (v ?? "").TrimStart('v').Split('.');
            return int.TryParse(parts[parts.Length - 1], out var n) ? n : 0;
        }

        IEnumerator CheckUpdate()
        {
            status.text = "Checking...";
            using (var req = UnityWebRequest.Get($"https://api.github.com/repos/{Repo}/releases/latest"))
            {
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    status.text = "Couldn't check right now. Try again later.";
                    yield break;
                }
                var rel = JsonUtility.FromJson<Release>(req.downloadHandler.text);
                if (rel == null || BuildNumber(rel.tag_name) <= BuildNumber(Application.version))
                {
                    status.text = "You're on the latest version.";
                    yield break;
                }
                foreach (var a in rel.assets ?? new Asset[0])
                    if (a.name.EndsWith(".apk")) apkUrl = a.browser_download_url;
                if (string.IsNullOrEmpty(apkUrl)) { status.text = "You're on the latest version."; yield break; }
                status.text = $"Version {rel.tag_name.TrimStart('v')} is available.";
                updateLabel.text = "Download and Install";
            }
        }

        // ---------- UI helpers ----------

        static Sprite MakeSprite(int size, float radius, int border)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float r = radius, h = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to a rounded square (a circle when radius == half size).
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - h) - (h - r), 0), dy = Mathf.Max(Mathf.Abs(y + 0.5f - h) - (h - r), 0);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d));
            }
            t.SetPixels(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            return (RectTransform)g.transform;
        }

        static void Stretch(RectTransform r, float inset = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
        }

        static void Place(Graphic g, Vector2 min, Vector2 max, Vector2 pos, Vector2 size) => Place(g.rectTransform, min, max, pos, size);

        static void Place(RectTransform r, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            r.anchorMin = min;
            r.anchorMax = max;
            r.pivot = min == max ? min : new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        Image Img(Component parent, string name, Sprite s, Color c)
        {
            var img = Rect(name, parent.transform).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            if (s && s.border != Vector4.zero) { img.type = Image.Type.Sliced; }
            return img;
        }

        Text Txt(Component parent, string s, int size, Color c, TextAnchor a, FontStyle st)
        {
            var t = Rect("Text", parent.transform).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.fontStyle = st;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow; // short rows were clipping the text away
            return t;
        }
    }

    public class SafeArea : MonoBehaviour
    {
        Rect last;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || Screen.width == 0) return;
            last = sa;
            var r = (RectTransform)transform;
            r.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            r.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }

    public class Stick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public Vector2 value;

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp);
            lp -= rt.rect.center;
            float radius = rt.rect.width * 0.5f;
            var v = Vector2.ClampMagnitude(lp, radius);
            knob.anchoredPosition = v;
            value = v / radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            value = Vector2.zero;
            knob.anchoredPosition = Vector2.zero;
        }
    }

    public class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action down, up;
        public bool held;

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            transform.localScale = Vector3.one * 0.92f;
            down?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            held = false;
            transform.localScale = Vector3.one;
            up?.Invoke();
        }
    }
}
