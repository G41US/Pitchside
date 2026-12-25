using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Pitchside.Ui;

namespace Pitchside
{
    public enum Kind { Friendly, League, Cup }

    // Everything outside a match. Screens are rebuilt from the career whenever something changes.
    public class Menu : MonoBehaviour
    {
        public Action<int, Kind> play; // opponent, competition
        public Action resume;          // set at half-time: only the team sheet shows, and this starts the second half
        public List<Footballer> started;
        const int MaxSubs = 5;
        public Action openSettings;

        static readonly (string id, string label, Color tile)[] Tabs =
        {
            ("matchday", "Matchday", Green), ("squad", "Squad", Blue),
            ("market", "Transfers", new Color(1f, 0.58f, 0f)), ("league", "League", new Color(0.69f, 0.32f, 0.87f)), ("cup", "Cup", new Color(0.85f, 0.62f, 0.05f)),
        };

        RectTransform root, page;
        ScrollRect scroll;
        string tab = "matchday", hint;
        int picked = -1, friendly;

        public static Menu Create(Transform canvas)
        {
            var bg = Img(canvas, "Menu", null, new Color(Ink.r, Ink.g, Ink.b, 0.72f));
            Stretch(bg.rectTransform);
            var m = bg.gameObject.AddComponent<Menu>();
            var safe = Node("Safe", bg);
            safe.gameObject.AddComponent<SafeArea>();
            m.root = Node("Root", safe);
            Stretch(m.root, 36);
            return m;
        }

        public void Show(string to = null)
        {
            gameObject.SetActive(true);
            if (to != null && to != tab) { tab = to; picked = -1; hint = null; scroll = null; }
            float keep = scroll ? scroll.content.anchoredPosition.y : 0;
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            scroll = null;
            page = Node("Page", root);
            Stretch(page);
            if (Career.I == null) { ChooseClub(); return; }
            if (resume != null) HalfTimeRail(); else Rail();
            var content = Column(Node("Content", page), 0, 1, 296, 0, 0, 0);
            Header(content);
            var body = Column(Node("Body", content), 0, 1, 0, 0, 116, 0);
            switch (tab)
            {
                case "squad": Squad(body); break;
                case "market": Market(body); break;
                case "league": League(body); break;
                case "cup": Cup(body); break;
                default: Matchday(body); break;
            }
            if (scroll) scroll.content.anchoredPosition = new Vector2(0, keep);
        }

        // ---------- Frame ----------

        void Rail()
        {
            var rail = Img(page, "Rail", rounded, Panel);
            Place(rail, Vector2.zero, new Vector2(0, 1), new Vector2(132, 0), new Vector2(264, 0));
            At(Txt(rail, "PITCHSIDE", 52, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, -22, 220, 70);
            float y = 116;
            foreach (var t in Tabs)
            {
                NavItem(rail, t.id, t.label, t.tile, y, tab == t.id, () => Show(t.id));
                y += 124;
            }
            var gear = NavItem(rail, "settings", "Settings", Gray, 0, false, () => openSettings());
            gear.anchorMin = Vector2.zero;
            gear.anchorMax = new Vector2(1, 0);
            gear.pivot = new Vector2(0.5f, 0);
            gear.offsetMin = new Vector2(14, 14);
            gear.offsetMax = new Vector2(-14, 126);
        }

        int Subs => Career.I.squad.Take(11).Count(p => !started.Contains(p));

        void HalfTimeRail()
        {
            var rail = Img(page, "Rail", rounded, Panel);
            Place(rail, Vector2.zero, new Vector2(0, 1), new Vector2(132, 0), new Vector2(264, 0));
            At(Txt(rail, "Half time", 44, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, -22, 220, 70);
            At(Txt(rail, $"{Subs} of {MaxSubs}", 60, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, -150, 220, 70);
            At(Txt(rail, "substitutions", 28, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 1, 0, -216, 220, 40);
            At(Button(rail, "Play on", Accent, () => resume(), 40), 0.5f, 0, 0, 14, 236, 112);
        }

        RectTransform NavItem(Component rail, string icon, string label, Color tile, float y, bool on, Action act)
        {
            var row = Strip(Img(rail, label, rounded, on ? PanelUp : Color.clear), y, 112, 14);
            At(IconTile(row, icon, tile), 0, 0.5f, 16, 0, 64, 64);
            At(Txt(row, label, 30, on ? Chalk : Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 0.5f, 96, 0, 140, 60);
            OnTap(row, act);
            return row.rectTransform;
        }

        void Header(Component c)
        {
            var me = Match.Clubs[Career.I.club];
            At(Crest(c, me, 88), 0, 1, 4, -4, 88, 88);
            At(Txt(c, me.name, 54, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 112, -2, 700, 58);
            At(Txt(c, $"Team rating {Career.I.TeamRating}  ·  {Career.I.Shape.name}", 28, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 112, -58, 700, 36);
            var pill = At(Img(c, "Coins", rounded, Panel), 1, 1, 0, -12, 236, 72);
            At(IconTile(pill, "coins", Green), 0, 0.5f, 12, 0, 48, 48);
            At(Txt(pill, Num(Career.I.coins), 36, Chalk, TextAnchor.MiddleRight, FontStyle.Bold), 1, 0.5f, -22, 0, 140, 60);
        }

        static Image Card(Component parent, float x0, float x1, float left, float right, float top, float bottom) =>
            Column(Img(parent, "Card", rounded, Panel), x0, x1, left, right, top, bottom);

        // ---------- First run ----------

        void ChooseClub()
        {
            At(Txt(page, "Choose your club", 72, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 8, 0, 900, 90);
            At(Txt(page, "You'll start with a modest squad and build it up season by season.", 32, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 8, -86, 1200, 44);
            var grid = Column(Node("Grid", page), 0, 1, 0, 0, 160, 0);
            for (int i = 0; i < Match.Clubs.Length; i++)
            {
                int club = i;
                var c = Match.Clubs[i];
                var card = Img(grid, c.name, rounded, Panel);
                var r = card.rectTransform;
                r.anchorMin = new Vector2(i % 4 / 4f, i < 4 ? 0.5f : 0);
                r.anchorMax = new Vector2((i % 4 + 1) / 4f, i < 4 ? 1 : 0.5f);
                r.offsetMin = Vector2.one * 10;
                r.offsetMax = -Vector2.one * 10;
                At(Crest(card, c, 200), 0.5f, 0.5f, 0, 36, 200, 200);
                At(Txt(card, c.name, 40, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 0, 0, 28, 380, 60);
                OnTap(card, () => { Career.Begin(club); Show("matchday"); });
            }
        }

        // ---------- Matchday ----------

        void Matchday(Component body)
        {
            var c = Career.I;
            bool cupDay = c.CupDue;
            var (h, a) = cupDay ? c.MyCupTie : c.MyFixture;
            var hero = Card(body, 0, 0.62f, 0, 12, 0, 212);
            At(Txt(hero, cupDay ? $"{Career.CupName}  ·  {Career.CupStages[c.cupStage]}" : $"Season {c.season}  ·  Round {c.round + 1} of {c.Rounds}", 34, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 1, 0, -24, 800, 44);
            if (cupDay)
                At(Txt(hero, "Level after 90 minutes goes to penalties", 30, Accent, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 1, 0, -68, 800, 40);
            if (c.round == 0 && c.lastPrize > 0)
                At(Txt(hero, $"You finished {Ordinal(c.lastPlace)} last season and won {Num(c.lastPrize)} coins", 30, Accent, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 1, 0, -68, 800, 40);
            Side(hero, h, 0.25f);
            Side(hero, a, 0.75f);
            At(Txt(hero, "v", 64, Muted, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 0.5f, 0, 74, 100, 80);
            var go = Button(hero, cupDay ? "Play cup tie" : "Play match", Accent, () => { if (cupDay) play(c.CupOpponent, Kind.Cup); else play(c.Opponent, Kind.League); }, 46);
            Place((RectTransform)go.transform, Vector2.zero, new Vector2(1, 0), new Vector2(0, 80), new Vector2(-56, 104));

            var fr = Img(body, "Friendly", rounded, Panel);
            fr.rectTransform.anchorMin = Vector2.zero;
            fr.rectTransform.anchorMax = new Vector2(0.62f, 0);
            fr.rectTransform.offsetMin = Vector2.zero;
            fr.rectTransform.offsetMax = new Vector2(-12, 188);
            if (friendly == c.club) friendly = (friendly + 1) % Match.Clubs.Length;
            var opp = Match.Clubs[friendly];
            At(Txt(fr, "Friendly", 36, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 28, -18, 300, 44);
            At(Txt(fr, "Half the coins, no league points", 26, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 190, -20, 500, 44);
            At(RoundIcon(fr, "back", () => { Step(-1); }), 0, 0, 22, 18, 92, 92);
            At(Crest(fr, opp, 84), 0, 0, 132, 22, 84, 84);
            At(Txt(fr, opp.name, 38, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0, 234, 22, 300, 84);
            At(RoundIcon(fr, "next", () => { Step(1); }), 0, 0, 520, 18, 92, 92);
            At(Button(fr, "Play", Chalk, () => play(friendly, Kind.Friendly), 38), 1, 0, -24, 18, 190, 92);

            var side = Card(body, 0.62f, 1, 12, 0, 0, 0);
            At(Txt(side, "League", 40, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 28, -20, 300, 52);
            Table(side, 84, 92, false);
        }

        void Step(int by)
        {
            int n = Match.Clubs.Length;
            do friendly = (friendly + by + n) % n; while (friendly == Career.I.club);
            Show();
        }

        static Image RoundIcon(Component parent, string icon, Action act)
        {
            var b = Img(parent, icon, circle, PanelUp);
            At(Icon(b, icon, Chalk), 0.5f, 0.5f, 0, 0, 44, 44);
            OnTap(b, act);
            return b;
        }

        void Side(Component hero, int club, float x)
        {
            var c = Match.Clubs[club];
            bool mine = club == Career.I.club;
            int rating = mine ? Career.I.TeamRating : Mathf.RoundToInt(Career.Strength(Career.SquadOf(club, Career.I.season), Career.Formations[0]));
            void Put(Component g, float y, float w, float hgt)
            {
                var r = (RectTransform)g.transform;
                r.anchorMin = r.anchorMax = new Vector2(x, 0.5f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(0, y);
                r.sizeDelta = new Vector2(w, hgt);
            }
            Put(Crest(hero, c, 230), 88, 230, 230);
            Put(Txt(hero, c.name, 44, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), -66, 400, 56);
            Put(Txt(hero, $"Rating {rating}", 30, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), -112, 400, 40);
        }

        static string Ordinal(int n) => n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");

        // ---------- Squad ----------

        void Squad(Component body)
        {
            var c = Career.I;
            var seg = Img(body, "Formations", rounded, Panel);
            seg.rectTransform.anchorMin = new Vector2(0, 1);
            seg.rectTransform.anchorMax = new Vector2(0.6f, 1);
            seg.rectTransform.offsetMin = new Vector2(0, -92);
            seg.rectTransform.offsetMax = new Vector2(-12, 0);
            for (int i = 0; i < Career.Formations.Length; i++)
            {
                int f = i;
                bool on = c.formation == i;
                float w = 1f / Career.Formations.Length;
                var b = Column(Img(seg, "Shape", rounded, on ? Chalk : Color.clear), i * w, (i + 1) * w, 8, 8, 8, 8);
                Stretch(Txt(b, Career.Formations[i].name, 36, on ? Ink : Muted, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);
                OnTap(b, () => { c.SetFormation(f); picked = -1; hint = null; Show(); });
            }

            var pitch = Column(Img(body, "Pitch", rounded, new Color(0.1f, 0.33f, 0.2f, 0.97f)), 0, 0.6f, 0, 12, 108, 0);
            PitchLines(pitch);
            for (int i = 0; i < 11; i++) Token(pitch, i);

            var detail = Img(body, "Detail", rounded, Panel);
            detail.rectTransform.anchorMin = new Vector2(0.6f, 1);
            detail.rectTransform.anchorMax = Vector2.one;
            detail.rectTransform.offsetMin = new Vector2(12, -330);
            detail.rectTransform.offsetMax = Vector2.zero;
            Detail(detail);

            var bench = Card(body, 0.6f, 1, 12, 0, 346, 0);
            At(Txt(bench, $"Bench  ·  {c.squad.Count} of {Career.MaxSquad} players", 30, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 28, -12, 500, 48);
            var area = Column(Node("List", bench), 0, 1, 14, 14, 66, 14);
            int n = c.squad.Count - 11;
            var list = List(area, n * 96);
            scroll = area.GetComponent<ScrollRect>();
            for (int i = 0; i < n; i++)
            {
                int idx = 11 + i;
                var p = c.squad[idx];
                var row = Strip(Img(list, p.name, rounded, picked == idx ? Accent : PanelUp), i * 96, 88);
                PlayerCell(row, p, picked == idx);
                OnTap(row, () => Pick(idx));
            }
        }

        static void PitchLines(Component pitch)
        {
            var line = new Color(1, 1, 1, 0.22f);
            void L(float x0, float y0, float x1, float y1, float w, float h)
            {
                var i = Img(pitch, "Line", null, line);
                i.raycastTarget = false;
                i.rectTransform.anchorMin = new Vector2(x0, y0);
                i.rectTransform.anchorMax = new Vector2(x1, y1);
                i.rectTransform.sizeDelta = new Vector2(w, h);
                i.rectTransform.anchoredPosition = Vector2.zero;
            }
            const float a = 0.025f, b = 0.975f;
            L(a, a, a, b, 3, 0); L(b, a, b, b, 3, 0); L(a, a, b, a, 0, 3); L(a, b, b, b, 0, 3);
            L(0.17f, 0.24f, 0.17f, 0.76f, 3, 0); L(a, 0.24f, 0.17f, 0.24f, 0, 3); L(a, 0.76f, 0.17f, 0.76f, 0, 3);
        }

        void Token(Component pitch, int i)
        {
            var c = Career.I;
            var p = c.squad[i];
            var slot = c.Shape.slots[i];
            var club = Match.Clubs[c.club];
            var t = Img(pitch, p.name, null, Color.clear);
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(Mathf.Lerp(0.095f, 0.89f, Mathf.InverseLerp(-0.97f, -0.1f, slot.x)), 0.49f + slot.y * 0.5f);
            r.sizeDelta = new Vector2(150, 142);
            if (picked == i)
            {
                var halo = At(Img(t, "Halo", circle, Accent), 0.5f, 1, 0, 4, 104, 104);
                halo.raycastTarget = false;
            }
            At(Avatar(t, p, i == 0 ? club.keeper : club.shirt), 0.5f, 1, 0, -4, 88, 88);
            int eff = Career.Effective(p, c.Shape.roles[i]);
            var pill = At(Img(t, "Rating", circle, eff < p.Rating ? Red : Ink), 0.5f, 1, 40, 2, 46, 46);
            pill.raycastTarget = false;
            Stretch(Txt(pill, eff.ToString(), 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);
            var name = At(Txt(t, p.Surname, 28, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 0, 0, 8, 150, 36);
            name.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);
            OnTap(t, () => Pick(i));
        }

        void Pick(int i)
        {
            hint = null;
            if (picked < 0) picked = i;
            else if (picked == i) picked = -1;
            else if (picked >= 11 && i >= 11) picked = i; // browsing the bench
            else if (Career.I.Swap(picked, i))
            {
                if (resume != null && Subs > MaxSubs) { Career.I.Swap(picked, i); hint = "Five substitutions at most"; }
                else picked = -1;
            }
            else { hint = "Only a keeper can play in goal"; picked = i; }
            Show();
        }

        void Detail(Component card)
        {
            var c = Career.I;
            if (picked < 0)
            {
                Stretch(Txt(card, "Tap a player to see his ratings.\nTap another to swap them.", 32, Muted, TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform);
                return;
            }
            var p = c.squad[picked];
            At(Avatar(card, p, Match.Clubs[c.club].shirt), 0, 1, 24, -20, 88, 88);
            At(Txt(card, p.name, 42, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 130, -16, 320, 52);
            At(Txt(card, hint ?? RoleName(p.role), 28, hint != null ? Accent : Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 130, -68, 400, 36);
            if (hint == null) At(Txt(card, p.Rating.ToString(), 72, Chalk, TextAnchor.MiddleRight, FontStyle.Bold), 1, 1, -28, -20, 120, 84);
            var stats = p.role == Role.GK
                ? new[] { ("Keeping", p.keep), ("Passing", p.pass), ("Pace", p.pace) }
                : new[] { ("Pace", p.pace), ("Shooting", p.shot), ("Passing", p.pass), ("Defending", p.defend) };
            for (int i = 0; i < stats.Length; i++)
            {
                float w = 1f / stats.Length;
                var cell = Node("Stat", card);
                cell.anchorMin = new Vector2(i * w, 1);
                cell.anchorMax = new Vector2((i + 1) * w, 1);
                cell.offsetMin = new Vector2(0, -212);
                cell.offsetMax = new Vector2(0, -124);
                At(Txt(cell, stats[i].Item2.ToString(), 44, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 1, 0, 0, 120, 50);
                At(Txt(cell, stats[i].Item1, 24, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 0.5f, 0, 0, 0, 140, 34);
            }
            if (resume != null) return; // no training or sales during a match
            bool canSell = picked >= 11, max = p.Rating >= Career.Ceiling;
            bool canTrain = !max && c.coins >= p.TrainPrice;
            var train = Button(card, max ? "Fully trained" : $"Train  {Num(p.TrainPrice)}", canTrain ? Accent : PanelUp, () => { if (c.Train(p)) Show(); }, 32);
            Place((RectTransform)train.transform, Vector2.zero, new Vector2(canSell ? 0.5f : 1, 0), new Vector2(canSell ? 6 : 0, 62), new Vector2(canSell ? -36 : -48, 84));
            if (!canSell) return;
            var sell = Button(card, $"Sell  {Num(p.SellPrice)}", PanelUp, () => { if (c.Sell(picked)) { picked = -1; Show(); } }, 32);
            Place((RectTransform)sell.transform, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(-6, 62), new Vector2(-36, 84));
        }

        static string RoleName(Role r) => r == Role.GK ? "Goalkeeper" : r == Role.DF ? "Defender" : r == Role.MF ? "Midfielder" : "Forward";

        static void PlayerCell(Component row, Footballer p, bool lit)
        {
            At(Avatar(row, p, lit ? Ink : new Color(0.3f, 0.4f, 0.38f)), 0, 0.5f, 14, 0, 66, 66);
            At(Txt(row, p.name, 34, lit ? Ink : Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0.5f, 98, 15, 300, 40);
            At(Txt(row, RoleName(p.role), 24, lit ? Ink : Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 0.5f, 98, -19, 300, 30);
            At(Txt(row, p.Rating.ToString(), 46, lit ? Ink : Chalk, TextAnchor.MiddleRight, FontStyle.Bold), 1, 0.5f, -26, 0, 80, 60);
        }

        // ---------- Transfers ----------

        void Market(Component body)
        {
            var c = Career.I;
            bool full = c.squad.Count >= Career.MaxSquad;
            At(Txt(body, full ? "Your squad is full. Sell someone from the bench to make room." : "New players are listed after every league match.", 30, full ? Accent : Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 1, 8, -14, 900, 60);
            var re = Img(body, "Refresh", rounded, c.coins >= Career.RefreshPrice ? PanelUp : Panel);
            At(re, 1, 1, 0, 0, 300, 88);
            At(Icon(re, "refresh", Chalk), 0, 0.5f, 26, 0, 40, 40);
            At(Txt(re, $"New list  {Career.RefreshPrice}", 32, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0.5f, 82, 0, 200, 60);
            OnTap(re, () => { if (c.Refresh()) { scroll = null; Show(); } });

            var area = Column(Node("List", body), 0, 1, 0, 0, 104, 0);
            var list = List(area, c.market.Count * 120);
            scroll = area.GetComponent<ScrollRect>();
            for (int i = 0; i < c.market.Count; i++)
            {
                var p = c.market[i];
                var row = Strip(Img(list, p.name, rounded, Panel), i * 120, 110);
                At(Avatar(row, p, new Color(0.3f, 0.4f, 0.38f)), 0, 0.5f, 20, 0, 78, 78);
                At(Txt(row, p.name, 38, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0.5f, 120, 18, 320, 44);
                At(Txt(row, RoleName(p.role), 26, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 0.5f, 120, -22, 320, 34);
                At(Txt(row, p.Rating.ToString(), 58, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0, 0.5f, 430, 0, 110, 70);
                var stats = p.role == Role.GK
                    ? new[] { ("Keep", p.keep), ("Pass", p.pass), ("Pace", p.pace) }
                    : new[] { ("Pace", p.pace), ("Shoot", p.shot), ("Pass", p.pass), ("Defend", p.defend) };
                for (int k = 0; k < stats.Length; k++)
                {
                    float x = 570 + k * 118;
                    At(Txt(row, stats[k].Item2.ToString(), 36, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0, 0.5f, x, 16, 110, 44);
                    At(Txt(row, stats[k].Item1, 24, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 0, 0.5f, x, -22, 110, 32);
                }
                bool can = !full && c.coins >= p.Price;
                At(Button(row, $"Sign  {Num(p.Price)}", can ? Accent : PanelUp, () => { if (c.Sign(p)) Show(); }, 34), 1, 0.5f, -18, 0, 230, 80);
            }
        }

        // ---------- League ----------

        void League(Component body)
        {
            var c = Career.I;
            var main = Card(body, 0, 0.62f, 0, 12, 0, 0);
            Table(main, 16, 94, true);
            var side = Card(body, 0.62f, 1, 12, 0, 0, 0);
            At(Txt(side, $"Round {c.round + 1}", 38, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 28, -18, 300, 50);
            float y = 76;
            foreach (var (h, a) in Career.Fixtures(c.round)) { Fixture(side, y, h, a, "v"); y += 84; }
            y += 20;
            if (c.lastResults.Count == 0) return;
            At(Txt(side, "Last round", 38, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 28, -y, 300, 50);
            y += 58;
            foreach (var r in c.lastResults) { Fixture(side, y, r.home, r.away, $"{r.hs} - {r.@as}"); y += 84; }
        }

        // ---------- Cup ----------

        void Cup(Component body)
        {
            var c = Career.I;
            int first = 0;
            for (int s = 0; s < 3; s++)
            {
                int n = 4 >> s;
                var col = Column(Node("Stage", body), s / 3f, (s + 1) / 3f, s == 0 ? 0 : 10, s == 2 ? 0 : 10, 0, 0);
                At(Txt(col, s == 2 ? "Final" : Career.CupStages[s] + "s", 36, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 1, 8, 0, 300, 44);
                At(Txt(col, $"After round {Career.CupAfter[s]}", 26, Muted, TextAnchor.MiddleRight, FontStyle.Normal), 1, 1, -8, 0, 240, 44);
                var area = Column(Node("Ties", col), 0, 1, 0, 0, 52, 0);
                for (int k = 0; k < n; k++)
                {
                    var card = Img(area, "Tie", rounded, Panel);
                    var r = card.rectTransform;
                    r.anchorMin = new Vector2(0, 1 - (k + 0.5f) / n);
                    r.anchorMax = new Vector2(1, 1 - (k + 0.5f) / n);
                    r.sizeDelta = new Vector2(0, 180);
                    var t = first + k < c.cupTies.Count ? c.cupTies[first + k] : null;
                    bool drawn = t == null && s == c.cupStage;
                    CupSide(card, 0, t?.home ?? (drawn ? c.cup[k * 2] : -1), t, true);
                    CupSide(card, 1, t?.away ?? (drawn ? c.cup[k * 2 + 1] : -1), t, false);
                }
                first += n;
            }
        }

        static void CupSide(Component card, int line, int club, Result t, bool home)
        {
            var row = Strip(Img(card, "Side", rounded, club == Career.I.club ? PanelUp : Color.clear), 10 + line * 82, 78, 10);
            row.raycastTarget = false;
            if (club < 0) { At(Txt(row, "To be decided", 32, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 0, 0.5f, 20, 0, 300, 50); return; }
            var ink = t != null && t.Winner != club ? Muted : Chalk;
            At(Crest(row, Match.Clubs[club], 56), 0, 0.5f, 16, 0, 56, 56);
            At(Txt(row, Match.Clubs[club].name, 34, ink, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0.5f, 88, 0, 270, 50);
            if (t == null) return;
            string goals = (home ? t.hs : t.@as).ToString();
            At(Txt(row, goals, 42, ink, TextAnchor.MiddleRight, FontStyle.Bold), 1, 0.5f, -20, 0, 50, 50);
            if (t.hp + t.ap > 0) At(Txt(row, $"({(home ? t.hp : t.ap)})", 28, Muted, TextAnchor.MiddleRight, FontStyle.Normal), 1, 0.5f, -58, 0, 60, 50);
        }

        static void Fixture(Component card, float y, int h, int a, string mid)
        {
            bool mine = h == Career.I.club || a == Career.I.club;
            var row = Strip(Img(card, "Fixture", rounded, mine ? PanelUp : Color.clear), y, 78, 16);
            row.raycastTarget = false;
            var ch = Match.Clubs[h];
            var ca = Match.Clubs[a];
            At(Txt(row, mid, 36, Chalk, TextAnchor.MiddleCenter, FontStyle.Bold), 0.5f, 0.5f, 0, 0, 110, 60);
            At(Crest(row, ch, 50), 0.5f, 0.5f, -92, 0, 50, 50);
            At(Crest(row, ca, 50), 0.5f, 0.5f, 92, 0, 50, 50);
            At(Txt(row, ch.code, 34, Chalk, TextAnchor.MiddleRight, FontStyle.Bold), 0.5f, 0.5f, -172, 0, 90, 50);
            At(Txt(row, ca.code, 34, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0.5f, 0.5f, 172, 0, 90, 50);
        }

        static void Table(Component card, float top, float rowH, bool full)
        {
            var cols = full ? new[] { "P", "W", "D", "L", "GD", "Pts" } : new[] { "P", "GD", "Pts" };
            float colW = full ? 82 : 76;
            float X(int k) => -26 - (cols.Length - 1 - k) * colW;
            var head = Strip(Node("Head", card), top, 40, 16);
            for (int k = 0; k < cols.Length; k++) At(Txt(head, cols[k], 26, Muted, TextAnchor.MiddleRight, FontStyle.Normal), 1, 0.5f, X(k), 0, colW, 40);
            int i = 0;
            foreach (var s in Career.I.Sorted())
            {
                var club = Match.Clubs[s.club];
                var row = Strip(Img(card, club.code, rounded, s.club == Career.I.club ? PanelUp : Color.clear), top + 44 + i * rowH, rowH - 6, 16);
                row.raycastTarget = false;
                At(Txt(row, (i + 1).ToString(), 34, Muted, TextAnchor.MiddleCenter, FontStyle.Bold), 0, 0.5f, 8, 0, 48, 50);
                At(Crest(row, club, 56), 0, 0.5f, 62, 0, 56, 56);
                At(Txt(row, full ? club.name : club.code, 36, Chalk, TextAnchor.MiddleLeft, FontStyle.Bold), 0, 0.5f, 134, 0, 320, 50);
                string gd = (s.Diff > 0 ? "+" : "") + s.Diff;
                var vals = full ? new[] { s.played.ToString(), s.won.ToString(), s.drawn.ToString(), s.lost.ToString(), gd, s.Points.ToString() } : new[] { s.played.ToString(), gd, s.Points.ToString() };
                for (int k = 0; k < vals.Length; k++)
                    At(Txt(row, vals[k], 36, k == vals.Length - 1 ? Chalk : Muted, TextAnchor.MiddleRight, FontStyle.Bold), 1, 0.5f, X(k), 0, colW, 50);
                i++;
            }
        }
    }
}
