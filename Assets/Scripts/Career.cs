using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Pitchside
{
    public enum Role { GK, DF, MF, FW }

    [Serializable]
    public class Footballer
    {
        public string name;
        public Role role;
        public int pace, shot, pass, defend, keep; // 30..95

        public int Rating => role switch
        {
            Role.GK => Mathf.RoundToInt(keep * 0.9f + pass * 0.1f),
            Role.DF => Mathf.RoundToInt(defend * 0.6f + pace * 0.25f + pass * 0.15f),
            Role.MF => Mathf.RoundToInt(pass * 0.5f + defend * 0.2f + shot * 0.15f + pace * 0.15f),
            _ => Mathf.RoundToInt(shot * 0.6f + pace * 0.3f + pass * 0.1f),
        };
        public int Price => Mathf.Max(100, (Rating - 50) * (Rating - 50) * 4 / 10 * 10);
        public int SellPrice => Price / 20 * 10;
        public int TrainPrice => Rating * 4;
        public string Surname => name.Substring(name.IndexOf(' ') + 1);
    }

    [Serializable]
    public class Standing
    {
        public int club, played, won, drawn, lost, gf, ga;
        public int Points => won * 3 + drawn;
        public int Diff => gf - ga;
    }

    [Serializable]
    public class Result
    {
        public int home, away, hs, @as, hp, ap; // hp, ap: penalties, cup ties only
        public int Winner => hs + hp * 0.01f > @as + ap * 0.01f ? home : away;
    }

    public class Formation
    {
        public string name;
        public Vector2[] slots; // x: -1 own goal line .. 0 halfway; y: -1..1 across
        public Role[] roles;

        // Lines are listed from defence to attack: how many players and how far up the pitch.
        public Formation(string n, params (Role role, float x, int count)[] lines)
        {
            name = n;
            var s = new List<Vector2> { new Vector2(-0.97f, 0) };
            var r = new List<Role> { Role.GK };
            foreach (var (role, x, count) in lines)
                for (int i = 0; i < count; i++)
                {
                    float across = count == 1 ? 0 : (i / (count - 1f) * 2 - 1) * (count == 2 ? 0.24f : count == 3 ? 0.5f : 0.74f);
                    s.Add(new Vector2(x - (count > 2 ? 0.05f * (1 - Mathf.Abs(across) / 0.74f) : 0), across));
                    r.Add(role);
                }
            slots = s.ToArray();
            roles = r.ToArray();
        }
    }

    // The player's club: squad, coins, transfer list and the league season. Saved as one JSON file.
    [Serializable]
    public class Career
    {
        public static Career I;
        public const int MaxSquad = 20, Ceiling = 92, RefreshPrice = 80;

        public static readonly Formation[] Formations =
        {
            new Formation("4-4-2", (Role.DF, -0.68f, 4), (Role.MF, -0.38f, 4), (Role.FW, -0.11f, 2)),
            new Formation("4-3-3", (Role.DF, -0.68f, 4), (Role.MF, -0.4f, 3), (Role.FW, -0.12f, 3)),
            new Formation("3-5-2", (Role.DF, -0.7f, 3), (Role.MF, -0.4f, 5), (Role.FW, -0.11f, 2)),
            new Formation("5-3-2", (Role.DF, -0.7f, 5), (Role.MF, -0.4f, 3), (Role.FW, -0.11f, 2)),
        };

        public int club, coins = 1500, season = 1, round, formation, lastPrize, lastPlace;
        public List<Footballer> squad = new List<Footballer>(); // 0..10 start, in formation order; the rest are the bench
        public List<Footballer> market = new List<Footballer>();
        public List<Standing> table = new List<Standing>();
        public List<Result> lastResults = new List<Result>();

        // Knockout cup: clubs still in, in bracket order (0 v 1, 2 v 3...), and every tie played this season.
        public const string CupName = "Harmattan Cup";
        public static readonly string[] CupStages = { "Quarter-final", "Semi-final", "Final" };
        public static readonly int[] CupAfter = { 4, 8, 12 }, CupBonus = { 300, 600, 2000 }; // league rounds played first; coins for winning
        public List<int> cup = new List<int>();
        public List<Result> cupTies = new List<Result>();
        public int cupStage;

        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "career.json");
        static int N => Match.Clubs.Length;
        public int Rounds => (N - 1) * 2;
        public Formation Shape => Formations[formation];

        // ---------- Save ----------

        public static void Load()
        {
            try
            {
                if (!File.Exists(Path)) return;
                var c = JsonUtility.FromJson<Career>(File.ReadAllText(Path));
                if (c != null && c.squad.Count >= 11 && c.table.Count == N)
                {
                    if (c.cup.Count == 0) c.DrawCup(); // saved before the cup existed
                    I = c;
                }
            }
            catch (Exception e) { Debug.LogWarning("Career save unreadable: " + e.Message); }
        }

        public void Save()
        {
            // Write beside, then swap, so a kill mid-write can't lose the career.
            var tmp = Path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(this));
            if (File.Exists(Path)) File.Replace(tmp, Path, null); else File.Move(tmp, Path);
        }

        public static void Delete()
        {
            I = null;
            if (File.Exists(Path)) File.Delete(Path);
        }

        // ---------- Players ----------

        static readonly string[] Surnames =
        {
            "Adeyemi", "Okafor", "Brennan", "Mensah", "Ikenna", "Duarte", "Kalu", "Nwosu", "Ekwueme", "Larsen", "Haddad", "Novak", "Tanaka", "Walsh",
            "Ibarra", "Bassey", "Udoh", "Effiong", "Lindqvist", "Marchetti", "Petrov", "Quaye", "Boateng", "Santoro", "Vega", "Hollis", "Abara", "Danjuma",
            "Eze", "Falk", "Garrick", "Hoshino", "Iversen", "Jallow", "Kessler", "Lawal", "Madaki", "Norell", "Obi", "Pires", "Rourke", "Salako",
            "Tembo", "Usman", "Valera", "Weber", "Yusuf", "Zoric", "Akpan", "Bello", "Castell", "Dimka", "Etim", "Ferro"
        };

        static int Around(System.Random r, int level, int spread) => Mathf.Clamp(level + r.Next(-spread, spread + 1), 30, Ceiling);

        public static Footballer Make(System.Random r, Role role, int level)
        {
            var f = new Footballer { role = role, name = (char)('A' + r.Next(26)) + ". " + Surnames[r.Next(Surnames.Length)] };
            f.pace = Around(r, role == Role.GK ? 50 : level, 8);
            f.shot = Around(r, level + (role == Role.FW ? 2 : role == Role.MF ? -8 : -25), 5);
            f.pass = Around(r, level + (role == Role.MF ? 2 : -6), 5);
            f.defend = Around(r, level + (role == Role.DF ? 2 : role == Role.MF ? -6 : -25), 5);
            f.keep = role == Role.GK ? Around(r, level, 4) : 30;
            return f;
        }

        // Opponents are the same men every time in a given season, and get stronger each year.
        public static List<Footballer> SquadOf(int club, int season)
        {
            var r = new System.Random(club * 977 + season * 31);
            int level = Mathf.Min(Match.Clubs[club].level + (season - 1) * 2, 88);
            return Formations[0].roles.Select(role => Make(r, role, level)).ToList();
        }

        public static float Strength(List<Footballer> eleven, Formation f) =>
            (float)eleven.Take(11).Select((p, i) => Effective(p, f.roles[i])).Average();

        // Out of position costs ten points.
        public static int Effective(Footballer p, Role slot) => p.Rating - (p.role == slot ? 0 : 10);

        public int TeamRating => Mathf.RoundToInt(Strength(squad, Shape));

        // ---------- New career ----------

        public static void Begin(int club)
        {
            var r = new System.Random();
            var c = new Career { club = club };
            foreach (var role in Formations[0].roles) c.squad.Add(Make(r, role, 63));
            foreach (var role in new[] { Role.GK, Role.DF, Role.DF, Role.MF, Role.FW }) c.squad.Add(Make(r, role, 58));
            c.NewTable();
            c.Restock();
            I = c;
            c.Save();
        }

        void NewTable()
        {
            table = Enumerable.Range(0, N).Select(i => new Standing { club = i }).ToList();
            lastResults.Clear();
            round = 0;
            DrawCup();
        }

        // ---------- Squad ----------

        // Swaps two squad places. Only keepers can go in goal, and keepers can't play outfield.
        public bool Swap(int a, int b)
        {
            if (a == b) return false;
            bool gkSlot = a == 0 || b == 0, starters = a < 11 || b < 11;
            var x = squad[a];
            var y = squad[b];
            if (starters && (x.role == Role.GK) != (y.role == Role.GK)) return false;
            if (gkSlot && (x.role != Role.GK || y.role != Role.GK)) return false;
            squad[a] = y;
            squad[b] = x;
            Save();
            return true;
        }

        public void SetFormation(int f)
        {
            formation = f;
            // Refill the shape: natural players first, then the best of whoever is left.
            var pool = squad.Take(11).ToList();
            var next = new Footballer[11];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < 11; i++)
                {
                    if (next[i] != null) continue;
                    var role = Shape.roles[i];
                    var best = pool.Where(p => pass == 1 || p.role == role).OrderByDescending(p => p.Rating).FirstOrDefault();
                    if (best == null) continue;
                    next[i] = best;
                    pool.Remove(best);
                }
            for (int i = 0; i < 11; i++) squad[i] = next[i];
            Save();
        }

        public bool Train(Footballer p)
        {
            if (coins < p.TrainPrice || p.Rating >= Ceiling) return false;
            coins -= p.TrainPrice;
            int Up(int v) => Mathf.Min(v + 1, 95);
            p.pace = Up(p.pace); p.shot = Up(p.shot); p.pass = Up(p.pass); p.defend = Up(p.defend);
            if (p.role == Role.GK) p.keep = Up(p.keep);
            Save();
            return true;
        }

        // ---------- Transfers ----------

        void Restock()
        {
            var r = new System.Random();
            market = Enumerable.Range(0, 8)
                .Select(i => Make(r, i == 0 ? Role.GK : (Role)(1 + i % 3), Mathf.Min(62 + season * 2 + r.Next(0, 16), 90)))
                .OrderByDescending(p => p.Rating).ToList();
        }

        public bool Refresh()
        {
            if (coins < RefreshPrice) return false;
            coins -= RefreshPrice;
            Restock();
            Save();
            return true;
        }

        public bool Sign(Footballer p)
        {
            if (coins < p.Price || squad.Count >= MaxSquad || !market.Remove(p)) return false;
            coins -= p.Price;
            squad.Add(p);
            Save();
            return true;
        }

        public bool Sell(int index)
        {
            if (index < 11 || index >= squad.Count) return false; // starters must be benched first
            coins += squad[index].SellPrice;
            squad.RemoveAt(index);
            Save();
            return true;
        }

        // ---------- League ----------

        // Circle method: everyone meets once, then again with venues reversed.
        public static List<(int home, int away)> Fixtures(int round)
        {
            int n = N, r = round % (n - 1);
            var list = new List<(int, int)>();
            for (int i = 0; i < n / 2; i++)
            {
                int a = i == 0 ? n - 1 : (r + i) % (n - 1), b = (r - i + n - 1) % (n - 1);
                bool flip = (r + i) % 2 == 1 ^ round >= n - 1;
                list.Add(flip ? (b, a) : (a, b));
            }
            return list;
        }

        public (int home, int away) MyFixture => Fixtures(round).First(f => f.home == club || f.away == club);
        public int Opponent => MyFixture.home == club ? MyFixture.away : MyFixture.home;

        public List<Standing> Sorted() => table.OrderByDescending(s => s.Points).ThenByDescending(s => s.Diff).ThenByDescending(s => s.gf).ThenBy(s => s.club).ToList();
        public int Place => Sorted().FindIndex(s => s.club == club) + 1;

        static int Goals(System.Random r, float expected)
        {
            double limit = Math.Exp(-expected), p = 1;
            int k = -1;
            do { k++; p *= r.NextDouble(); } while (p > limit);
            return Mathf.Min(k, 8);
        }

        (int, int) Simulate(System.Random r, int h, int a)
        {
            float gap = (Strength(SquadOf(h, season), Formations[0]) - Strength(SquadOf(a, season), Formations[0])) * 0.06f;
            return (Goals(r, Mathf.Clamp(1.5f + gap, 0.3f, 4f)), Goals(r, Mathf.Clamp(1.2f - gap, 0.3f, 4f)));
        }

        void Record(int h, int a, int hs, int aws)
        {
            lastResults.Add(new Result { home = h, away = a, hs = hs, @as = aws });
            void Add(Standing s, int f, int g)
            {
                s.played++; s.gf += f; s.ga += g;
                if (f > g) s.won++; else if (f == g) s.drawn++; else s.lost++;
            }
            Add(table[h], hs, aws);
            Add(table[a], aws, hs);
        }

        public static int Reward(int mine, int theirs, bool league)
        {
            int c = (mine > theirs ? 500 : mine == theirs ? 250 : 120) + Mathf.Min(mine, 6) * 40;
            return league ? c : c / 2;
        }

        // Plays out the rest of the round around the user's result. Returns the coins earned.
        public int FinishRound(int mine, int theirs)
        {
            var r = new System.Random();
            lastResults.Clear();
            foreach (var (h, a) in Fixtures(round))
            {
                if (h == club) Record(h, a, mine, theirs);
                else if (a == club) Record(h, a, theirs, mine);
                else
                {
                    var (hs, aws) = Simulate(r, h, a);
                    Record(h, a, hs, aws);
                }
            }
            int earned = Reward(mine, theirs, true);
            coins += earned;
            round++;
            lastPrize = 0;
            while (!InCup && StageDue) PlayCupStage(r, 0, 0, 0, 0); // knocked out: the cup goes on without them
            if (round >= Rounds)
            {
                lastPlace = Place;
                lastPrize = 4000 - (lastPlace - 1) * 500;
                coins += lastPrize;
                season++;
                NewTable();
            }
            Restock();
            Save();
            return earned;
        }

        // ---------- Cup ----------

        void DrawCup()
        {
            var r = new System.Random();
            cup = Enumerable.Range(0, N).OrderBy(_ => r.Next()).ToList();
            cupTies.Clear();
            cupStage = 0;
        }

        public bool InCup => cup.Contains(club);
        bool StageDue => cupStage < CupStages.Length && round >= CupAfter[cupStage];
        public bool CupDue => InCup && StageDue;
        public (int home, int away) MyCupTie { get { int i = cup.IndexOf(club) / 2 * 2; return (cup[i], cup[i + 1]); } }
        public int CupOpponent => MyCupTie.home == club ? MyCupTie.away : MyCupTie.home;

        void PlayCupStage(System.Random r, int mine, int theirs, int myPens, int theirPens)
        {
            var next = new List<int>();
            for (int i = 0; i < cup.Count; i += 2)
            {
                int h = cup[i], a = cup[i + 1];
                Result t;
                if (h == club) t = new Result { home = h, away = a, hs = mine, @as = theirs, hp = myPens, ap = theirPens };
                else if (a == club) t = new Result { home = h, away = a, hs = theirs, @as = mine, hp = theirPens, ap = myPens };
                else
                {
                    var (hs, aws) = Simulate(r, h, a);
                    t = new Result { home = h, away = a, hs = hs, @as = aws };
                    if (hs == aws) { bool homeWins = r.Next(2) == 0; int lost = r.Next(2, 5); t.hp = homeWins ? lost + 1 : lost; t.ap = homeWins ? lost : lost + 1; }
                }
                cupTies.Add(t);
                next.Add(t.Winner);
            }
            cup = next;
            cupStage++;
        }

        // Banks the user's cup tie and plays the others. Returns the coins earned.
        public int FinishCup(int mine, int theirs, int myPens, int theirPens)
        {
            int stage = cupStage;
            PlayCupStage(new System.Random(), mine, theirs, myPens, theirPens);
            int earned = Reward(mine, theirs, true) + (InCup ? CupBonus[stage] : 0);
            coins += earned;
            Save();
            return earned;
        }

        // Best of five, then sudden death once both have taken the same number.
        public static bool ShootoutDecided(int a, int b, int kicksA, int kicksB) =>
            a > b + Mathf.Max(5, kicksA) - kicksB || b > a + Mathf.Max(5, kicksB) - kicksA;

        // ---------- Self-check (runs in the CI smoke test) ----------

        public static void SelfCheck()
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("Career check failed: " + what); }
            var keep = File.Exists(Path) ? File.ReadAllText(Path) : null;
            var met = new HashSet<(int, int)>();
            Begin(0);
            for (int r = 0; r < I.Rounds; r++)
            {
                var f = Fixtures(r);
                Must(f.SelectMany(x => new[] { x.home, x.away }).Distinct().Count() == N, "every club plays each round");
                foreach (var x in f) Must(met.Add(x), "no repeated fixture");
            }
            foreach (var f in Formations) Must(f.slots.Length == 11 && f.roles.Length == 11, f.name);
            for (int f = Formations.Length - 1; f >= 0; f--)
            {
                I.SetFormation(f);
                Must(I.squad.Count == 16 && I.squad.Distinct().Count() == 16 && I.squad[0].role == Role.GK, "formation keeps the squad");
            }
            Must(!I.Swap(0, 3) && I.Swap(0, 11) && !I.Sell(2), "swap and sell rules");
            var target = I.market[0];
            I.coins = target.Price - 1;
            Must(!I.Sign(target), "can't overspend");
            I.coins++;
            Must(I.Sign(target) && I.coins == 0 && I.squad.Count == 17, "signing");
            for (int r = 0; r < 13; r++) I.FinishRound(2, 0);
            Must(I.table.All(s => s.played == 13) && I.table[0].Points == 39 && I.Place == 1, "table");
            Load();
            Must(I.round == 13 && I.squad.Count == 17, "save and load");
            I.FinishRound(1, 0);
            Must(I.season == 2 && I.round == 0 && I.lastPrize == 4000, "season end");
            Must(!I.CupDue && I.cup.Count == N && I.cupTies.Count == 0, "new cup each season");
            for (int r = 0; r < 4; r++) I.FinishRound(0, 0);
            Must(I.CupDue && I.CupOpponent != I.club, "cup tie due");
            int before = I.coins;
            Must(I.FinishCup(1, 1, 5, 4) == 590 && I.coins == before + 590 && I.InCup && !I.CupDue, "win on penalties");
            for (int r = 0; r < 4; r++) I.FinishRound(0, 0);
            I.FinishCup(0, 1, 0, 0);
            Must(!I.InCup && I.cup.Count == 2 && !I.CupDue, "cup defeat");
            for (int r = 0; r < 4; r++) I.FinishRound(0, 0);
            Load();
            Must(I.cupStage == 3 && I.cup.Count == 1 && I.cupTies.Count == 7, "cup finishes without us");
            Must(!ShootoutDecided(3, 0, 3, 2) && ShootoutDecided(3, 0, 3, 3) && !ShootoutDecided(5, 4, 6, 5) && ShootoutDecided(5, 4, 6, 6) && !ShootoutDecided(4, 4, 5, 5), "shootout rules");
            Delete();
            if (keep != null) { File.WriteAllText(Path, keep); Load(); }
            Debug.Log("PITCHSIDE CAREER OK");
        }
    }
}
