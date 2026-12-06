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
        Text score, clock, bannerText, status, updateLabel, versionText, feed, tagText;
        RectTransform map, tag, canvasRect;
        Image[] dots;
        Image ballDot;
        GameObject settings, bannerBox;
        Image power;
        Stick stick;
        Hold shootBtn;
        float charge;
        string apkUrl;
        RectTransform padRoot, gameRoot;
        GameObject menu;
        bool built;
        int homeClub, awayClub = 1;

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
            padRoot = pad;

            BuildMenu();
            BuildSettings(transform);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-smoketest") >= 0)
                StartMatch(0, 1, false);
            else
                Director.I.MenuOrbit();
        }

        void StartMatch(int h, int a, bool intro)
        {
            menu.SetActive(false);
            Match.I.Setup(h, a);
            BuildGame();
            if (intro) Director.I.Intro(Match.I.StartPlay);
            else Match.I.StartPlay();
        }

        void BuildGame()
        {
            gameRoot = Rect("Game", padRoot);
            Stretch(gameRoot);
            var pad = gameRoot;

            canvasRect = (RectTransform)transform;
            var m0 = Match.I;

            // TV scorebug, top-left: [clock][badge] PIT 0 - 0 RIV [badge]
            var board = Img(pad, "Score", rounded, new Color(0.04f, 0.07f, 0.2f, 0.92f));
            Place(board, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(520, 64));
            var clockBox = Img(board, "Clock", rounded, new Color(0.02f, 0.03f, 0.08f, 1f));
            Place(clockBox, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(124, 48));
            clock = Txt(clockBox, "00:00", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(clock.rectTransform);
            Badge(board, m0.home, 158);
            Badge(board, m0.away, 474);
            score = Txt(board, "", 28, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(score.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(194, 0), new Vector2(244, 64));

            // Commentary feed under the scorebug.
            feed = Txt(pad, "", 24, new Color(1, 1, 1, 0.9f), TextAnchor.UpperLeft, FontStyle.Normal);
            Place(feed.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -76), new Vector2(520, 100));
            feed.raycastTarget = false;
            var sh = feed.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.8f);

            // Radar, bottom-centre.
            var mapImg = Img(pad, "Radar", rounded, new Color(0.02f, 0.05f, 0.03f, 0.55f));
            Place(mapImg, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(270, 172));
            mapImg.raycastTarget = false;
            map = mapImg.rectTransform;
            var half = Img(map, "Halfway", null, new Color(1, 1, 1, 0.35f));
            Place(half, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 150));
            dots = new Image[22];
            int di = 0;
            foreach (var t in new[] { m0.home, m0.away })
                foreach (var pl in t.players)
                {
                    var d = Img(map, "Dot", circle, pl.isKeeper ? t.keeperColor : t.shirt);
                    Place(d, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12));
                    d.raycastTarget = false;
                    dots[di++] = d;
                }
            ballDot = Img(map, "BallDot", circle, Color.white);
            Place(ballDot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9, 9));
            ballDot.raycastTarget = false;

            // Name tag over the controlled player (lives on the full canvas, follows the player).
            var tagImg = Img(transform, "Tag", rounded, new Color(1f, 0.84f, 0.1f, 0.95f));
            Place(tagImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 36));
            tagImg.raycastTarget = false;
            tag = tagImg.rectTransform;
            tagText = Txt(tagImg, "", 22, new Color(0.05f, 0.05f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(tagText.rectTransform);
            tag.SetAsFirstSibling(); // behind the controls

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
            var bb = Img(padRoot, "Banner", rounded, new Color(0.05f, 0.06f, 0.1f, 0.85f));
            Place(bb, new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(1100, 110));
            bannerText = Txt(bb, "", 52, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(bannerText.rectTransform);
            bannerBox = bb.gameObject;
            bannerBox.SetActive(false);
            built = true;
        }

        // ---------- Main menu ----------

        void BuildMenu()
        {
            var bg = Img(transform, "Menu", null, new Color(0.01f, 0.02f, 0.06f, 0.55f));
            Stretch(bg.rectTransform);
            menu = bg.gameObject;
            var inner = Rect("Inner", bg.transform);
            inner.gameObject.AddComponent<SafeArea>();
            var pad = Rect("Pad", inner);
            Stretch(pad, 40);

            var title = Txt(pad, "PITCHSIDE", 84, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(800, 100));
            var sub = Txt(pad, "MATCHDAY  ·  FRIENDLY", 28, new Color(1f, 0.84f, 0.1f), TextAnchor.UpperLeft, FontStyle.Bold);
            Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -100), new Vector2(800, 40));

            ClubCard(pad, "YOUR CLUB", -300, true);
            ClubCard(pad, "OPPONENT", 300, false);

            var go = Img(pad, "KickOff", rounded, new Color(1f, 0.84f, 0.1f));
            Place(go, new Vector2(1, 0), new Vector2(1, 0), Vector2.zero, new Vector2(300, 96));
            var gl = Txt(go, "Kick off", 40, new Color(0.05f, 0.05f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(gl.rectTransform);
            gl.raycastTarget = false;
            go.gameObject.AddComponent<Hold>().down = () => StartMatch(homeClub, awayClub, true);

            var gear = Img(pad, "Settings", circle, new Color(1, 1, 1, 0.15f));
            Place(gear, Vector2.one, Vector2.one, Vector2.zero, new Vector2(84, 84));
            var gt = Txt(gear, "•••", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(gt.rectTransform);
            gt.raycastTarget = false;
            gear.gameObject.AddComponent<Hold>().down = OpenSettings;
        }

        void ClubCard(Transform parent, string label, float x, bool isHome)
        {
            var card = Img(parent, label, rounded, new Color(0.08f, 0.09f, 0.14f, 0.9f));
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -10), new Vector2(480, 440));
            var l = Txt(card, label, 26, Gray, TextAnchor.UpperCenter, FontStyle.Bold);
            Place(l.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(400, 40));
            var badge = Img(card, "Badge", circle, Color.white);
            Place(badge, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(170, 170));
            badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var code = Txt(badge, "", 52, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(code.rectTransform);
            code.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);
            var name = Txt(card, "", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(name.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(440, 50));
            name.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            System.Action refresh = () =>
            {
                var c = Match.Clubs[isHome ? homeClub : awayClub];
                badge.color = c.shirt;
                code.text = c.code;
                name.text = c.name;
            };
            for (int side = -1; side <= 1; side += 2)
            {
                int step = side;
                var arrow = Img(card, "Arrow", circle, new Color(1, 1, 1, 0.12f));
                Place(arrow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(side * 170, 50), new Vector2(76, 76));
                arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                var at = Txt(arrow, side < 0 ? "<" : ">", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                Stretch(at.rectTransform);
                at.raycastTarget = false;
                arrow.gameObject.AddComponent<Hold>().down = () =>
                {
                    int n = Match.Clubs.Length;
                    int other = isHome ? awayClub : homeClub;
                    int v = isHome ? homeClub : awayClub;
                    do v = (v + step + n) % n; while (v == other);
                    if (isHome) homeClub = v; else awayClub = v;
                    refresh();
                };
            }
            refresh();
        }

        void Badge(Image board, Team t, float x)
        {
            var b = Img(board, t.code, circle, t.shirt);
            Place(b, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(38, 38));
            b.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var ring = b.gameObject.AddComponent<Outline>();
            ring.effectColor = new Color(1, 1, 1, 0.7f);
            ring.effectDistance = new Vector2(2, -2);
            var l = Txt(b, t.code.Substring(0, 1), 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(l.rectTransform);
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
            if (!m || !built) return;
            if (gameRoot.gameObject.activeSelf != m.live) gameRoot.gameObject.SetActive(m.live);
            bool showB = !string.IsNullOrEmpty(m.banner);
            if (bannerBox.activeSelf != showB) bannerBox.SetActive(showB);
            if (showB) bannerText.text = m.banner;
            score.text = $"{m.home.code}   {m.home.score} - {m.away.score}   {m.away.code}";
            float mins = m.Minute;
            clock.text = $"{Mathf.FloorToInt(mins):00}:{Mathf.FloorToInt(mins % 1f * 60f):00}";
            feed.text = string.Join("\n", m.feed);

            int di = 0;
            var mr = map.rect;
            foreach (var t in new[] { m.home, m.away })
                foreach (var pl in t.players)
                {
                    var pp = pl.transform.position;
                    var d = dots[di++];
                    d.rectTransform.anchoredPosition = new Vector2(pp.x / Match.HalfL * (mr.width / 2 - 8), pp.z / Match.HalfW * (mr.height / 2 - 8));
                    d.color = pl == m.controlled ? new Color(1f, 0.84f, 0.1f) : (pl.isKeeper ? t.keeperColor : t.shirt);
                }
            var bp = m.ball.transform.position;
            ballDot.rectTransform.anchoredPosition = new Vector2(bp.x / Match.HalfL * (mr.width / 2 - 8), bp.z / Match.HalfW * (mr.height / 2 - 8));
            ballDot.transform.SetAsLastSibling();

            var c = m.controlled;
            var cam = Camera.main;
            bool showTag = c && cam && !m.Frozen;
            if (showTag)
            {
                var sp = cam.WorldToScreenPoint(c.transform.position + Vector3.up * 2.6f);
                showTag = sp.z > 0;
                if (showTag && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var lp))
                {
                    tag.anchoredPosition = lp;
                    tagText.text = $"{c.number}  {c.playerName.ToUpperInvariant()}";
                }
            }
            if (tag.gameObject.activeSelf != showTag) tag.gameObject.SetActive(showTag);

            if (charge > 0 && shootBtn.held) charge = Mathf.Min(1f, charge + Time.unscaledDeltaTime * 1.1f);
            power.transform.parent.gameObject.SetActive(charge > 0);
            power.rectTransform.anchorMax = new Vector2(charge, 1);

            m.stick = stick.value;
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
            restart.gameObject.AddComponent<Hold>().down = () => { if (Match.I.home != null) Match.I.Restart(); CloseSettings(); };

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
            if (Match.I.over && Match.I.home != null) status.text = $"Full time: {Match.I.home.code} {Match.I.home.score} - {Match.I.away.score} {Match.I.away.code}";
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
