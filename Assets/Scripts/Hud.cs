using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;
using static Pitchside.Ui;

namespace Pitchside
{
    public class Hud : MonoBehaviour
    {
        const string Repo = "G41US/Pitchside";
        static readonly Color Card = new Color(0.11f, 0.11f, 0.12f, 0.98f), Row = new Color(0.17f, 0.17f, 0.18f);

        Text shootText, passText, throughText;
        Text newLabel, score, clock, bannerText, status, updateLabel, versionText, feed, tagText;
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
        Menu menu;
        GameObject report, restartRow, leaveRow, newRow;
        bool built;
        Kind kind;
        int opponent;

        void Start()
        {
            Ui.Init();

            if (!FindObjectOfType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // never less than 1920 x 1080 units, so 4:3 tablets fit too
            gameObject.AddComponent<GraphicRaycaster>();

            // Everything interactive lives inside the safe area (camera cutout, rounded corners, nav bar).
            var safe = Node("Safe", transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();
            var pad = Node("Pad", safe);
            Stretch(pad, 28);
            padRoot = pad;

            menu = Menu.Create(transform);
            menu.play = (opp, k) => StartMatch(opp, k, true);
            menu.openSettings = OpenSettings;
            BuildSettings(transform);
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-shots") >= 0) StartCoroutine(Shots());
            else if (System.Array.IndexOf(args, "-people") >= 0) StartCoroutine(People());
            else if (System.Array.IndexOf(args, "-sim") >= 0) StartCoroutine(Sim());
            else if (System.Array.IndexOf(args, "-smoketest") >= 0)
            {
                Career.Begin(0);
                StartMatch(1, Kind.League, false);
                StartCoroutine(Smoke());
            }
            else GoMenu("matchday");
        }

        void GoMenu(string tab)
        {
            Match.I.Teardown();
            built = false;
            if (gameRoot) Destroy(gameRoot.gameObject);
            if (tag) Destroy(tag.gameObject);
            if (bannerBox) Destroy(bannerBox);
            if (report) Destroy(report);
            menu.resume = null;
            menu.Show(tab);
            Director.I.MenuOrbit();
        }

        void StartMatch(int opp, Kind k, bool intro)
        {
            opponent = opp;
            kind = k;
            menu.gameObject.SetActive(false);
            var c = Career.I;
            Match.I.Setup(c.club, c.squad, c.Shape, opp, Career.SquadOf(opp, c.season), Career.Formations[opp % 3]);
            Match.I.knockout = kind == Kind.Cup;
            BuildGame();
            if (intro) Director.I.Intro(Match.I.StartPlay);
            else { Director.I.Cut(); Match.I.StartPlay(); }
        }

        void BuildGame()
        {
            gameRoot = Node("Game", padRoot);
            Stretch(gameRoot);
            var pad = gameRoot;

            canvasRect = (RectTransform)transform;
            var m0 = Match.I;

            // TV scorebug, top-left: [clock][badge] PIT 0 - 0 RIV [badge]
            var board = Img(pad, "Score", rounded, new Color(Ink.r, Ink.g, Ink.b, 0.92f));
            Place(board, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(440, 64));
            var clockBox = Img(board, "Clock", rounded, PanelUp);
            Place(clockBox, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(124, 48));
            clock = Txt(clockBox, "00:00", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(clock.rectTransform);
            At(Crest(board, Match.Clubs[Career.I.club], 48), 0, 0.5f, 140, 0, 48, 48);
            At(Crest(board, Match.Clubs[opponent], 48), 0, 0.5f, 380, 0, 48, 48);
            score = Txt(board, "", 28, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(score.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(188, 0), new Vector2(192, 64));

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
            var tagImg = Img(transform, "Tag", rounded, Accent);
            Place(tagImg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 36));
            tagImg.raycastTarget = false;
            tag = tagImg.rectTransform;
            tagText = Txt(tagImg, "", 22, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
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
            shootBtn = Pad(pad, "SHOOT", Accent, new Vector2(-40, 40), 200, 38);
            shootBtn.down = () => { if (Match.I.Attacking) charge = 0.0001f; else Match.I.ShootReleased(1); };
            shootBtn.up = () => { if (charge > 0) Match.I.ShootReleased(charge); charge = 0; };
            var pass = Pad(pad, "PASS", Blue, new Vector2(-270, 30), 160, 32);
            pass.down = () => { if (Match.I.Attacking) Match.I.PassPressed(); else Match.I.pressHeld = true; };
            pass.up = () => Match.I.pressHeld = false;
            var sprint = Pad(pad, "SPRINT", Green, new Vector2(-60, 270), 150, 28);
            sprint.down = () => Match.I.sprintHeld = true;
            sprint.up = () => Match.I.sprintHeld = false;
            var through = Pad(pad, "THROUGH", Gray, new Vector2(-250, 215), 146, 24);
            through.down = () => Match.I.ThroughPressed();
            shootText = shootBtn.GetComponentInChildren<Text>();
            passText = pass.GetComponentInChildren<Text>();
            throughText = through.GetComponentInChildren<Text>();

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

        Hold Pad(Transform parent, string label, Color c, Vector2 offset, float size, int fontSize)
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
            bool show = m.live && !m.interval && !m.over;
            if (gameRoot.gameObject.activeSelf != show) gameRoot.gameObject.SetActive(show);
            bool showB = !string.IsNullOrEmpty(m.banner);
            if (bannerBox.activeSelf != showB) bannerBox.SetActive(showB);
            if (showB) bannerText.text = m.banner;
            score.text = $"{m.home.code}  {m.home.score} - {m.away.score}  {m.away.code}";
            float mins = m.Minute;
            clock.text = $"{Mathf.FloorToInt(mins):00}:{Mathf.FloorToInt(mins % 1f * 60f):00}";
            if (m.shootout) // the scorebug counts penalties
            {
                clock.text = "PENS";
                score.text = $"{m.home.code}  {m.pens[0]} - {m.pens[1]}  {m.away.code}";
            }
            feed.text = string.Join("\n", m.feed);

            int di = 0;
            var mr = map.rect;
            foreach (var t in new[] { m.home, m.away })
                foreach (var pl in t.players)
                {
                    var pp = pl.transform.position;
                    var d = dots[di++];
                    d.rectTransform.anchoredPosition = new Vector2(pp.x / Match.HalfL * (mr.width / 2 - 8), pp.z / Match.HalfW * (mr.height / 2 - 8));
                    d.color = pl == m.controlled ? Accent : (pl.isKeeper ? t.keeperColor : t.shirt);
                }
            var bp = m.ball.transform.position;
            ballDot.rectTransform.anchoredPosition = new Vector2(bp.x / Match.HalfL * (mr.width / 2 - 8), bp.z / Match.HalfW * (mr.height / 2 - 8));
            ballDot.transform.SetAsLastSibling();

            var c = m.controlled;
            var cam = Camera.main;
            bool showTag = c && cam && !m.Frozen && !m.penalty && !m.shootout;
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
            // The same three buttons attack and defend.
            bool att = !m.ball.lastTouch || m.ball.lastTouch.team == m.home; // steady while a pass is in the air
            shootText.text = att ? "SHOOT" : "TACKLE";
            passText.text = att ? "PASS" : "PRESS";
            throughText.text = att ? "THROUGH" : "SWITCH";
            if ((m.over || m.interval) && !report) BuildReport();
        }

        // ---------- Half-time and full-time ----------

        void BuildReport()
        {
            var m = Match.I;
            var dim = Img(transform, "Report", null, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
            Stretch(dim.rectTransform);
            report = dim.gameObject;
            settings.transform.SetAsLastSibling();
            var card = At(Img(dim, "Card", rounded, Panel), 0.5f, 0.5f, 0, 0, 1080, 860);
            string title = !m.over ? "Half time" : !m.shootout ? "Full time" : $"{(m.pens[0] > m.pens[1] ? "Won" : "Lost")} {m.pens[0]} - {m.pens[1]} on penalties";
            At(Txt(card, title, 40, Muted, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, -24, 400, 52);
            At(Crest(card, Match.Clubs[Career.I.club], 190), 0, 1, 90, -84, 190, 190);
            At(Crest(card, Match.Clubs[opponent], 190), 1, 1, -90, -84, 190, 190);
            At(Txt(card, $"{m.home.score} - {m.away.score}", 130, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, -100, 420, 150);
            float all = Mathf.Max(m.home.possession + m.away.possession, 0.01f);
            int poss = Mathf.RoundToInt(m.home.possession / all * 100);
            StatRow(card, 310, "Possession", poss, 100 - poss, "%");
            StatRow(card, 402, "Shots", m.home.shots, m.away.shots, "");
            StatRow(card, 494, "On target", m.home.onTarget, m.away.onTarget, "");
            StatRow(card, 586, "Tackles won", m.home.tackles, m.away.tackles, "");
            string label = "Start second half";
            Action next = () => { Destroy(report); report = null; m.SecondHalf(); };
            if (m.over)
            {
                // Bank the result now, so closing the app here can't lose it.
                int mine = m.home.score, theirs = m.away.score, coins;
                if (kind == Kind.League) coins = Career.I.FinishRound(mine, theirs);
                else if (kind == Kind.Cup) coins = Career.I.FinishCup(mine, theirs, m.pens[0], m.pens[1]);
                else
                {
                    coins = Career.Reward(mine, theirs, false);
                    Career.I.coins += coins;
                    Career.I.Save();
                }
                label = $"Collect {Num(coins)} coins";
                if (kind == Kind.Cup && Career.I.cupStage == 3 && Career.I.InCup) label = $"You won the {Career.CupName}!  Collect {Num(coins)} coins";
                next = () => GoMenu(kind == Kind.League ? "league" : kind == Kind.Cup ? "cup" : "matchday");
            }
            var b = Ui.Button(card, label, Accent, next, 42);
            Place((RectTransform)b.transform, new Vector2(m.over ? 0 : 0.5f, 0), new Vector2(1, 0), new Vector2(m.over ? 0 : -13, 92), new Vector2(m.over ? -72 : -46, 112));
            if (m.over) return;
            var change = Ui.Button(card, "Change team", PanelUp, ChangeTeam, 42);
            Place((RectTransform)change.transform, Vector2.zero, new Vector2(0.5f, 0), new Vector2(13, 92), new Vector2(-46, 112));
        }

        void ChangeTeam()
        {
            var m = Match.I;
            report.SetActive(false); // still there, so the match stays at half-time
            menu.started = m.home.players.ConvertAll(p => p.stats);
            menu.resume = () =>
            {
                menu.resume = null;
                menu.gameObject.SetActive(false);
                Destroy(report);
                report = null;
                m.ApplySquad(Career.I.squad, Career.I.Shape);
                m.SecondHalf();
            };
            menu.Show("squad");
        }

        static void StatRow(Component card, float y, string label, int a, int b, string unit)
        {
            var row = Strip(Node(label, card), y, 80, 90);
            At(Txt(row, a + unit, 42, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 0, 0, 160, 50);
            At(Txt(row, b + unit, 42, Chalk, TextAnchor.MiddleRight, FontStyle.Bold), 1, 1, 0, 0, 160, 50);
            At(Txt(row, label, 30, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 1, 0, 0, 400, 50);
            float share = a + b == 0 ? 0.5f : (float)a / (a + b);
            var left = Img(row, "Bar", null, Accent);
            var right = Img(row, "Bar", null, Muted);
            Place(left, Vector2.zero, new Vector2(share, 0), new Vector2(-2, 12), new Vector2(-4, 10));
            Place(right, new Vector2(share, 0), new Vector2(1, 0), new Vector2(2, 12), new Vector2(-4, 10));
            left.enabled = share > 0.02f;
            right.enabled = share < 0.98f;
        }

        // CI: after some open play, a cup tie that ends level must go through a full shootout.
        IEnumerator Smoke()
        {
            yield return new WaitForSecondsRealtime(8);
            GoMenu("cup");
            StartMatch(2, Kind.Cup, false);
            Match.I.clock = Match.MatchSeconds / 2;
            while (!report) yield return null;
            ChangeTeam();
            Career.I.Swap(1, 12);
            var sub = Career.I.squad[1];
            menu.resume();
            if (Match.I.home.players[1].stats != sub || Match.I.home.players[1].number != 12) throw new Exception("substitution not applied");
            Match.I.clock = Match.MatchSeconds;
            Time.timeScale = 4;
            while (!Match.I.over)
            {
                if (Match.I.shootout && Match.I.penalty) Match.I.ShootReleased(0.8f);
                yield return null;
            }
            Time.timeScale = 1;
            if (!Career.ShootoutDecided(Match.I.pens[0], Match.I.pens[1], Match.I.kicks[0], Match.I.kicks[1])) throw new Exception("shootout ended early");
            Debug.Log($"PITCHSIDE CUP OK {Match.I.pens[0]}-{Match.I.pens[1]} after {Match.I.kicks[0]}+{Match.I.kicks[1]} kicks");
        }

        // Testing only (-sim): both sides play themselves at full speed, and the football is counted.
        IEnumerator Sim()
        {
            Time.captureDeltaTime = 1 / 50f;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Career.Begin(0);
            var m = Match.I;
            m.demo = true;
            int n = 8, goals = 0, shots = 0, target = 0, passes = 0, good = 0, tackles = 0;
            for (int g = 0; g < n; g++)
            {
                m.Setup(g % 8, Career.SquadOf(g % 8, 1), Career.Formations[g % 3], (g + 3) % 8, Career.SquadOf((g + 3) % 8, 1), Career.Formations[0]);
                m.StartPlay();
                while (!m.over)
                {
                    if (m.interval) m.SecondHalf();
                    yield return null;
                }
                foreach (var t in new[] { m.home, m.away })
                {
                    goals += t.score; shots += t.shots; target += t.onTarget; passes += t.passes; good += t.completed; tackles += t.tackles;
                }
                Debug.Log($"PITCHSIDE SIM {m.home.code} {m.home.score}-{m.away.score} {m.away.code} shots {m.home.shots}/{m.away.shots} possession {m.home.possession / (m.home.possession + m.away.possession):P0}");
            }
            Debug.Log($"PITCHSIDE SIM per match: goals {goals / (float)n:0.0} shots {shots / (float)n:0.0} on target {target / (float)n:0.0} passes {passes / (float)n:0} completed {good / (float)passes:P0} tackles {tackles / (float)n:0}");
            Application.Quit(0);
        }

        // Testing only (-people): close-ups of the players standing and in every action.
        IEnumerator People()
        {
            var dir = System.Environment.GetEnvironmentVariable("SHOTS_DIR") ?? ".";
            Application.runInBackground = true;
            Time.captureDeltaTime = 1 / 25f;
            Career.Begin(0);
            var m = Match.I;
            menu.gameObject.SetActive(false);
            settings.SetActive(false);
            Director.I.Cut();
            var cam = Camera.main;
            cam.GetComponent<BroadcastCam>().enabled = false;
            Director.I.enabled = false;
            IEnumerator Snap(string n)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot($"{dir}/{n}.png");
                yield return null;
            }
            void Look(Vector3 at, Vector3 from, float fov) { cam.fieldOfView = fov; cam.transform.position = at + from; cam.transform.LookAt(at); }
            m.demo = true;
            m.Setup(3, Career.SquadOf(3, 1), Career.Formations[0], 5, Career.SquadOf(5, 1), Career.Formations[0]);
            for (int i = 0; i < 20; i++) yield return null;
            Look(new Vector3(0, 1.1f, -2f), new Vector3(0, 0.5f, -9f), 34); yield return Snap("p1-lineup");
            Look(new Vector3(-3.5f, 1.65f, -2f), new Vector3(0.4f, 0.05f, -4f), 24); yield return Snap("p2-faces-home");
            Look(new Vector3(3.5f, 1.65f, -2f), new Vector3(-0.4f, 0.05f, -4f), 24); yield return Snap("p3-faces-away");
            Look(new Vector3(-3.5f, 1.1f, -2f), new Vector3(0.6f, 0.3f, 5f), 30); yield return Snap("p4-backs");
            for (int club = 0; club < 8; club += 6)
            {
                m.Setup(club, Career.SquadOf(club, 1), Career.Formations[0], club + 1, Career.SquadOf(club + 1, 1), Career.Formations[0]);
                for (int i = 0; i < 6; i++) yield return null;
                Look(new Vector3(0, 1f, -2f), new Vector3(0, 0.3f, -7f), 26); yield return Snap("k" + club);
            }
            // Each action, a few frames in.
            m.enabled = false; // it would tell everyone to stand still
            var p = m.home.players[9];
            var k = m.away.players[0];
            foreach (var x in m.home.players) if (x != p) x.Teleport(new Vector3(-40, 0, 20), Vector3.right);
            foreach (var x in m.away.players) if (x != k) x.Teleport(new Vector3(-40, 0, -20), Vector3.right);
            m.referee.Teleport(new Vector3(-30, 0, 0), Vector3.right);
            foreach (var (clip, frames) in new[] { ("run", 30), ("sprint", 45), ("pass", 4), ("shoot", 5), ("tackle", 9), ("celebrate", 40) })
            {
                k.Teleport(new Vector3(51, 0, 0), Vector3.left);
                p.Teleport(new Vector3(0, 0, 0), Vector3.right);
                for (int i = 0; i < 25; i++) yield return null;
                bool running = clip == "run" || clip == "sprint";
                if (!running) p.Act(clip);
                for (int i = 0; i < frames; i++) { p.Move(running ? Vector3.right : Vector3.zero, clip == "sprint"); yield return null; }
                Look(p.transform.position + Vector3.up * 0.9f, new Vector3(1.8f, 0.3f, -4f), 32); yield return Snap("a-" + clip);
            }
            foreach (int side in new[] { -1, 1 })
                foreach (int frames in new[] { 6, 14 })
                {
                    k.Teleport(new Vector3(51, 0, 0), Vector3.left);
                    for (int i = 0; i < 30; i++) yield return null;
                    k.Act(side < 0 ? "gk_dive" : "gk_dive_m");
                    k.Lunge(new Vector3(0, 0, Vector3.Dot(k.transform.right, Vector3.forward) * side * 5f), 0.75f);
                    for (int i = 0; i < frames; i++) yield return null;
                    Look(new Vector3(51, 1f, 0), new Vector3(-7f, 0.6f, 0), 40); yield return Snap($"d{(side < 0 ? "left" : "right")}{frames:00}");
                }
            // Open play from the match camera.
            cam.fieldOfView = 28;
            cam.GetComponent<BroadcastCam>().enabled = true;
            m.enabled = true;
            m.StartPlay();
            for (int s = 0; s < 4; s++) { for (int i = 0; i < 140; i++) yield return null; yield return Snap("m" + s); }
            Debug.Log("PITCHSIDE PEOPLE OK");
            Application.Quit(0);
        }

        // Testing only (-shots): walks through every screen and saves pictures of them.
        IEnumerator Shots()
        {
            var dir = System.Environment.GetEnvironmentVariable("SHOTS_DIR") ?? ".";
            IEnumerator Snap(string n)
            {
                for (int i = 0; i < 4; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot($"{dir}/{Screen.width}x{Screen.height}-{n}.png");
                yield return null;
                yield return null;
            }
            Application.runInBackground = true;
            Career.Delete();
            GoMenu("matchday");
            yield return Snap("1-club");
            Career.Begin(0);
            Career.I.FinishRound(2, 1);
            Career.I.FinishRound(1, 1);
            Career.I.coins = 12450;
            foreach (var t in new[] { "matchday", "squad", "market", "league" }) { menu.Show(t); yield return Snap("2-" + t); }
            menu.Show("squad");
            foreach (var t in menu.GetComponentsInChildren<Tap>()) if (t.name == Career.I.squad[12].name) { t.act(); break; }
            yield return Snap("3-squad-picked");
            OpenSettings();
            yield return Snap("4-settings");
            CloseSettings();
            StartMatch(1, Kind.League, false);
            yield return new WaitForSeconds(4);
            yield return Snap("5-match");
            OpenSettings();
            yield return Snap("6-pause");
            CloseSettings();
            Match.I.clock = Match.MatchSeconds / 2;
            yield return new WaitForSeconds(1);
            yield return Snap("7-half");
            ChangeTeam();
            foreach (var n in new[] { Career.I.squad[1].name, Career.I.squad[12].name })
                foreach (var t in menu.GetComponentsInChildren<Tap>()) if (t.name == n) { t.act(); break; }
            yield return Snap("7-change-team");
            menu.resume();
            yield return new WaitForSeconds(4);
            yield return Snap("8-second-half");
            Match.I.clock = Match.MatchSeconds;
            yield return new WaitForSeconds(1);
            yield return Snap("9-full");
            GoMenu("league");
            yield return Snap("10-after");
            while (!Career.I.CupDue) Career.I.FinishRound(1, 0);
            GoMenu("matchday");
            yield return Snap("11-cup-day");
            StartMatch(Career.I.CupOpponent, Kind.Cup, false);
            Match.I.half = 2;
            Match.I.clock = Match.MatchSeconds;
            while (!Match.I.penalty) yield return null;
            yield return new WaitForSeconds(1);
            yield return Snap("12-shootout");
            Match.I.pens[0] = 5; Match.I.pens[1] = 4; Match.I.kicks[0] = Match.I.kicks[1] = 5;
            Match.I.shootout = Match.I.over = true;
            yield return Snap("13-cup-full");
            GoMenu("cup");
            yield return Snap("14-cup");
            Debug.Log("PITCHSIDE SHOTS OK");
            Application.Quit(0);
        }

        // ---------- Settings (iOS-style grouped sheet) ----------

        void BuildSettings(Transform root)
        {
            var dim = Img(root, "Settings", null, new Color(0, 0, 0, 0.55f));
            Stretch(dim.rectTransform);
            settings = dim.gameObject;

            var card = Img(dim, "Card", rounded, Card);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 780));

            var title = Txt(card, "Settings", 46, Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(400, 60));
            title.rectTransform.pivot = new Vector2(0, 1);

            var done = Txt(card, "Done", 36, Blue, TextAnchor.MiddleRight, FontStyle.Bold);
            Place(done.rectTransform, Vector2.one, Vector2.one, new Vector2(-40, -36), new Vector2(160, 60));
            done.rectTransform.pivot = Vector2.one;
            OnTap(done, CloseSettings);
            done.raycastTarget = true;

            float y = -140;
            var verRow = RowAt(card, ref y, "Version");
            versionText = Txt(verRow, Application.version, 32, Gray, TextAnchor.MiddleRight, FontStyle.Normal);
            Stretch(versionText.rectTransform, 30);

            var upd = RowAt(card, ref y, "");
            updateLabel = upd.GetComponentInChildren<Text>();
            updateLabel.text = "Check for Updates";
            updateLabel.color = Blue;
            OnTap(upd.GetComponent<Image>(), OnUpdatePressed);

            status = Txt(card, "", 26, Gray, TextAnchor.UpperLeft, FontStyle.Normal);
            Place(status.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y + 10), new Vector2(-80, 40));
            status.rectTransform.pivot = new Vector2(0.5f, 1);
            y -= 50;

            var snd = RowAt(card, ref y, "Sound");
            var sndText = Txt(snd, Sound.On ? "On" : "Off", 32, Gray, TextAnchor.MiddleRight, FontStyle.Normal);
            Stretch(sndText.rectTransform, 30);
            OnTap(snd.GetComponent<Image>(), () => { Sound.On = !Sound.On; sndText.text = Sound.On ? "On" : "Off"; });

            // The last two places hold match actions during a match, and the career reset otherwise.
            float shared = y;
            var restart = RowAt(card, ref y, "Restart Match");
            restart.GetComponentInChildren<Text>().color = Red;
            OnTap(restart.GetComponent<Image>(), () => { CloseSettings(); Match.I.Restart(); });
            restartRow = restart.gameObject;
            var leave = RowAt(card, ref y, "Leave Match");
            leave.GetComponentInChildren<Text>().color = Red;
            OnTap(leave.GetComponent<Image>(), () => { CloseSettings(); GoMenu("matchday"); });
            leaveRow = leave.gameObject;
            y = shared;
            var fresh = RowAt(card, ref y, "New Career");
            newLabel = fresh.GetComponentInChildren<Text>();
            newLabel.color = Red;
            OnTap(fresh.GetComponent<Image>(), () =>
            {
                if (newLabel.text == "New Career") { newLabel.text = "Tap again to erase this career"; return; }
                Career.Delete();
                CloseSettings();
                GoMenu("matchday");
            });
            newRow = fresh.gameObject;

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
            bool playing = Match.I.home != null;
            restartRow.SetActive(playing);
            leaveRow.SetActive(playing);
            newRow.SetActive(!playing && Career.I != null);
            newLabel.text = "New Career";
        }

        void CloseSettings()
        {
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
