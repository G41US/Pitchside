using System.Collections.Generic;
using UnityEngine;

namespace Pitchside
{
    public class Team
    {
        public string code, name;
        public int dir;           // +1 attacks the +x goal
        public bool user;
        public Color shirt, shorts, socks, keeperColor;
        public readonly List<Player> players = new List<Player>();
        public Player keeper;
        public Team opp;
        public int score, shots, onTarget, tackles;
        public float possession;
    }

    public struct Club
    {
        public string name, code;
        public Color shirt, shorts, socks, keeper;
        public int level; // average rating of the squad in season 1
        public Club(string n, string c, int lv, Color sh, Color so, Color sk, Color k) { name = n; code = c; level = lv; shirt = sh; shorts = so; socks = sk; keeper = k; }
    }

    public class Match : MonoBehaviour
    {
        public static Match I;
        public static readonly Club[] Clubs =
        {
            new Club("Pitchside FC", "PIT", 66, new Color(0.78f, 0.08f, 0.1f), Color.white, new Color(0.78f, 0.08f, 0.1f), new Color(0.15f, 0.7f, 0.3f)),
            new Club("Riverside United", "RIV", 70, new Color(0.1f, 0.22f, 0.7f), new Color(0.1f, 0.12f, 0.2f), Color.white, new Color(0.95f, 0.55f, 0.1f)),
            new Club("Lagos Lions", "LAG", 74, new Color(0.05f, 0.5f, 0.25f), Color.white, new Color(0.05f, 0.5f, 0.25f), new Color(0.9f, 0.2f, 0.6f)),
            new Club("Atlantic City", "ATL", 68, new Color(0.45f, 0.72f, 0.92f), Color.white, new Color(0.45f, 0.72f, 0.92f), new Color(0.95f, 0.85f, 0.1f)),
            new Club("Northbridge", "NOR", 64, new Color(0.12f, 0.12f, 0.14f), new Color(0.12f, 0.12f, 0.14f), Color.white, new Color(0.2f, 0.8f, 0.9f)),
            new Club("Crown Royals", "CRO", 72, new Color(0.42f, 0.15f, 0.6f), new Color(0.95f, 0.8f, 0.2f), new Color(0.42f, 0.15f, 0.6f), new Color(0.6f, 0.9f, 0.2f)),
            new Club("Savanna Stars", "SAV", 62, new Color(0.95f, 0.62f, 0.1f), new Color(0.3f, 0.12f, 0.08f), new Color(0.95f, 0.62f, 0.1f), new Color(0.3f, 0.5f, 0.95f)),
            new Club("Harbour Athletic", "HAR", 60, new Color(0.05f, 0.48f, 0.5f), new Color(0.03f, 0.15f, 0.2f), Color.white, new Color(0.9f, 0.3f, 0.3f)),
        };
        public bool live, penalty;
        public Player referee, penaltyTaker, lastScorer;
        public const float HalfL = 52.5f, HalfW = 34f, GoalHalf = 3.66f, GoalH = 2.44f;
        public const float MatchSeconds = 360f; // 6 real minutes = 90 match minutes

        public Ball ball;
        public Team home, away;
        public Player controlled;
        public float clock;
        public bool over, paused, interval; // interval: half-time, waiting for the user
        public int half = 1;
        public bool knockout, shootout;            // knockout: level after 90 minutes goes to penalties
        public readonly int[] pens = new int[2], kicks = new int[2]; // user, opponent
        bool nextKick;
        float kickEnds;
        public string banner;
        public System.Action changed;
        public readonly List<string> feed = new List<string>();

        static readonly int[] Numbers = { 1, 2, 5, 4, 3, 7, 8, 6, 11, 9, 10 };

        public void Banner(string text, float seconds)
        {
            banner = text;
            bannerUntil = Time.time + seconds;
        }

        public void Event(string text)
        {
            feed.Add(text);
            if (feed.Count > 3) feed.RemoveAt(0);
        }

        // Input from the HUD.
        public Vector2 stick;
        public bool sprintHeld;

        Camera cam;
        Transform marker, ring;
        Player receiver;
        float freezeUntil, switchTimer, bannerUntil;
        Team pendingKickoff;

        public bool Frozen => !live || interval || Time.time < freezeUntil || over;
        public float Minute => Mathf.Min(90f, clock / MatchSeconds * 90f);

        public void Init(Ball b, Camera c)
        {
            I = this;
            ball = b;
            cam = c;
        }

        static Team MakeTeam(Club c, int dir, bool user) =>
            new Team { name = c.name, code = c.code, dir = dir, user = user, shirt = c.shirt, shorts = c.shorts, socks = c.socks, keeperColor = c.keeper };

        // Builds both squads and the referee for the chosen clubs; play starts with StartPlay().
        public void Setup(int homeClub, List<Footballer> homeSquad, Formation homeShape, int awayClub, List<Footballer> awaySquad, Formation awayShape)
        {
            Teardown();
            home = MakeTeam(Clubs[homeClub], 1, true);
            away = MakeTeam(Clubs[awayClub], -1, false);
            Vector4 gap = home.shirt - away.shirt;
            if (gap.magnitude < 0.4f) // clashing kits: visitors change
            {
                away.shirt = away.socks = new Color(0.94f, 0.94f, 0.92f);
                away.shorts = new Color(0.1f, 0.1f, 0.12f);
            }
            home.opp = away;
            away.opp = home;
            foreach (var t in new[] { home, away })
                for (int i = 0; i < 11; i++)
                {
                    var shape = t == home ? homeShape : awayShape;
                    var p = Player.Create(t, shape.slots[i], i == 0);
                    p.stats = (t == home ? homeSquad : awaySquad)[i];
                    p.misplaced = p.stats.role != shape.roles[i];
                    p.number = Numbers[i];
                    p.playerName = p.stats.Surname;
                    t.players.Add(p);
                    if (i == 0) t.keeper = p;
                }

            var m = World.Box("Marker", Vector3.zero, new Vector3(0.35f, 0.35f, 0.35f), World.Mat(Ui.Accent, 0.2f), null, false, false);
            marker = m.transform;
            marker.localScale = Vector3.one * 0.25f;
            var r = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(r.GetComponent<Collider>());
            r.GetComponent<Renderer>().sharedMaterial = World.Mat(Ui.Accent, 0.2f);
            r.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.transform.localScale = new Vector3(1.3f, 0.005f, 1.3f);
            ring = r.transform;

            var refKit = new Team { code = "REF", shirt = new Color(0.95f, 0.85f, 0.1f), shorts = new Color(0.08f, 0.08f, 0.1f), socks = new Color(0.08f, 0.08f, 0.1f), keeperColor = Color.black };
            referee = Player.Create(refKit, Vector2.zero, false);
            referee.playerName = "Referee";
            LineUp();
        }

        // Clears the pitch so the menu can start another match.
        public void Teardown()
        {
            if (home == null) return;
            foreach (var p in AllPlayers()) Destroy(p.gameObject);
            Destroy(referee.gameObject);
            Destroy(marker.gameObject);
            Destroy(ring.gameObject);
            ResetState();
            live = false;
            home = away = null;
            controlled = lastScorer = penaltyTaker = receiver = null;
            ball.Place(new Vector3(0, Ball.Radius, 0));
        }

        void ResetState()
        {
            feed.Clear();
            clock = 0;
            half = 1;
            over = interval = paused = penalty = shootout = nextKick = false;
            pens[0] = pens[1] = kicks[0] = kicks[1] = 0;
            Time.timeScale = 1;
            banner = null;
            pendingKickoff = null;
        }

        // Half-time changes: same bodies, new men in the shirts.
        public void ApplySquad(List<Footballer> squad, Formation shape)
        {
            var started = new HashSet<Footballer>();
            foreach (var p in home.players) started.Add(p.stats);
            int number = 12;
            for (int i = 0; i < 11; i++)
            {
                var p = home.players[i];
                p.stats = squad[i];
                p.slot = shape.slots[i];
                p.misplaced = p.stats.role != shape.roles[i];
                p.playerName = p.stats.Surname;
                if (!started.Contains(p.stats)) p.number = number++;
            }
        }

        public void SecondHalf()
        {
            half = 2;
            interval = false;
            home.dir = -1;
            away.dir = 1;
            Kickoff(away);
        }

        // Both teams side by side on the halfway line, facing the main camera.
        public void LineUp()
        {
            for (int k = 0; k < 11; k++)
            {
                home.players[k].Teleport(new Vector3(-1.6f - k * 1.3f, 0, -2f), Vector3.back);
                away.players[k].Teleport(new Vector3(1.6f + k * 1.3f, 0, -2f), Vector3.back);
            }
            referee.Teleport(new Vector3(0, 0, -2f), Vector3.back);
            ball.Place(new Vector3(0, Ball.Radius, -1.2f));
        }

        public void StartPlay()
        {
            live = true;
            Kickoff(home);
        }

        public void Restart()
        {
            foreach (var t in new[] { home, away })
            {
                t.score = t.shots = t.onTarget = t.tackles = 0;
                t.possession = 0;
            }
            home.dir = 1;
            away.dir = -1;
            ResetState();
            live = true;
            Kickoff(home);
        }

        void Kickoff(Team taker)
        {
            foreach (var t in new[] { home, away })
                foreach (var p in t.players)
                {
                    var pos = new Vector3(p.slot.x * HalfL * t.dir, 0, p.slot.y * HalfW * 0.82f);
                    p.Teleport(pos, new Vector3(t.dir, 0, 0));
                }
            ball.Place(new Vector3(0, Ball.Radius, 0));
            var kicker = taker.players[10];
            kicker.Teleport(new Vector3(-0.6f * taker.dir, 0, 0), new Vector3(taker.dir, 0, 0));
            ball.Take(kicker);
            Sound.I?.Whistle();
            if (taker.user) controlled = kicker;
            else controlled = Nearest(home.players, ball.transform.position, true);
            freezeUntil = Time.time + 1.2f;
            changed?.Invoke();
        }

        void Update()
        {
            if (paused) return;
            float dt = Time.deltaTime;
            if (Time.time > bannerUntil && !over) banner = null;

            if (pendingKickoff != null && Time.time >= freezeUntil)
            {
                var t = pendingKickoff;
                pendingKickoff = null;
                Kickoff(t);
            }

            if (Frozen)
            {
                if (home == null) return;
                foreach (var p in AllPlayers()) p.Move(Vector3.zero, false);
                referee.Move(Vector3.zero, false);
                return;
            }
            Referee();
            if (shootout) { ShootoutThink(); return; }

            clock += dt;
            if (ball.owner) ball.owner.team.possession += dt;
            if (half == 1 && clock >= MatchSeconds / 2)
            {
                interval = true;
                penalty = false;
                Sound.I?.Whistle();
                return;
            }
            if (clock >= MatchSeconds)
            {
                if (knockout && home.score == away.score) { StartShootout(); return; }
                over = true;
                Sound.I?.Whistle();
                changed?.Invoke();
                return;
            }

            if (penalty)
            {
                PenaltyThink();
                CheckOut();
                return;
            }
            UpdateControlled();
            Think(home);
            Think(away);
            UserMove();
            LoosePickup();
            CheckOut();
        }

        void LateUpdate()
        {
            if (!marker) return;
            marker.gameObject.SetActive(!penalty && !shootout); // the close penalty camera would fill with it
            if (controlled)
            {
                marker.position = controlled.transform.position + Vector3.up * (2.2f + Mathf.Sin(Time.time * 5f) * 0.06f);
                ring.position = controlled.transform.position + Vector3.up * 0.015f;
            }
            marker.rotation = Quaternion.Euler(45, Time.time * 90f, 45);
        }

        IEnumerable<Player> AllPlayers()
        {
            foreach (var p in home.players) yield return p;
            foreach (var p in away.players) yield return p;
        }

        // ---------- User ----------

        Vector3 StickWorld()
        {
            var v = stick;
            v += new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            v = Vector2.ClampMagnitude(v, 1f);
            var right = cam.transform.right; right.y = 0; right.Normalize();
            var fwd = Vector3.Cross(right, Vector3.up);
            return right * v.x + fwd * v.y;
        }

        void UserMove()
        {
            if (!controlled) return;
            controlled.Move(StickWorld(), sprintHeld || Input.GetKey(KeyCode.LeftShift));
            if (Input.GetKeyDown(KeyCode.J)) PassPressed();
            if (Input.GetKeyUp(KeyCode.Space)) ShootReleased(1f);
            if (Input.GetKeyDown(KeyCode.Q)) SwitchPressed();
        }

        void UpdateControlled()
        {
            if (ball.owner && ball.owner.team == home) { if (!ball.owner.isKeeper) controlled = ball.owner; return; }
            switchTimer -= Time.deltaTime;
            var b = ball.transform.position;
            var best = Nearest(home.players, b, true);
            if (!controlled || controlled.isKeeper) { controlled = best; return; }
            // Auto-switch only on loose balls; when the opponent has it, the user chooses.
            if (!ball.owner && switchTimer <= 0 && best != controlled && Flat(best.transform.position - b) + 3f < Flat(controlled.transform.position - b))
            {
                controlled = best;
                switchTimer = 0.6f;
            }
        }

        public void SwitchPressed()
        {
            if (Frozen || ball.owner && ball.owner.team == home) return;
            var b = ball.transform.position;
            Player best = null;
            float bd = float.MaxValue;
            foreach (var p in home.players)
            {
                if (p == controlled || p.isKeeper) continue;
                float d = Flat(p.transform.position - b);
                if (d < bd) { bd = d; best = p; }
            }
            if (best) controlled = best;
            switchTimer = 1f;
        }

        public void PassPressed()
        {
            if (Frozen || penalty || shootout || !controlled) return;
            if (controlled.HasBall)
            {
                var pref = StickWorld();
                if (pref.sqrMagnitude < 0.09f) pref = controlled.transform.forward;
                var mate = BestPass(controlled, pref.normalized, 4f);
                if (mate)
                {
                    Pass(controlled, mate);
                    controlled = mate;
                    switchTimer = 1.2f;
                }
            }
            else TryTackle(controlled, 2.1f, 0.55f);
        }

        public void ShootReleased(float power)
        {
            if (Frozen || !controlled || !controlled.HasBall) return;
            var s = stick.y + Input.GetAxisRaw("Vertical");
            Shoot(controlled, Mathf.Clamp(power, 0.25f, 1f), Mathf.Clamp(s, -1f, 1f));
        }

        // ---------- AI ----------

        void Think(Team t)
        {
            var b = ball.transform.position;
            bool ours = ball.owner && ball.owner.team == t;
            Player chaser = null, cover = null;
            if (ball.owner) receiver = null;
            if (!ours)
            {
                var aim = ball.owner ? ball.owner.transform.position : b + ball.rb.velocity * 0.3f;
                float bd = float.MaxValue;
                foreach (var p in t.players)
                {
                    if (p.isKeeper || (t.user && p == controlled)) continue;
                    float d = Flat(p.transform.position - aim);
                    if (d < bd) { bd = d; chaser = p; }
                }
                if (t.user && bd > 14f) chaser = null; // the user does the pressing
                if (!t.user && ball.owner)
                {
                    // Second defender cuts off the path to goal.
                    float cd = float.MaxValue;
                    foreach (var p in t.players)
                    {
                        if (p.isKeeper || p == chaser) continue;
                        float d = Flat(p.transform.position - aim);
                        if (d < cd) { cd = d; cover = p; }
                    }
                    if (cd > 18f) cover = null;
                }
            }

            foreach (var p in t.players)
            {
                if (t.user && p == controlled) continue;
                if (p.isKeeper) Keeper(p);
                else if (ball.owner == p) Carry(p);
                else if (p == chaser || (p == receiver && !ball.owner)) Chase(p);
                else if (p == cover) Cover(p);
                else Position(p);
            }
        }

        void Chase(Player p)
        {
            var aim = ball.owner ? ball.owner.transform.position : ball.transform.position + ball.rb.velocity * 0.3f;
            var d = aim - p.transform.position; d.y = 0;
            p.Move(d.normalized * Mathf.Clamp01(d.magnitude), d.magnitude > 4f);
            if (ball.owner && ball.owner.team != p.team) TryTackle(p, 1.3f, 0.3f);
        }

        void Cover(Player p)
        {
            var b = ball.owner.transform.position;
            var goal = new Vector3(-HalfL * p.team.dir, 0, 0);
            var target = b + (goal - b).normalized * 6f;
            var d = target - p.transform.position; d.y = 0;
            p.Move(d.magnitude > 0.5f ? d.normalized * Mathf.Clamp01(d.magnitude / 3f) : Vector3.zero, d.magnitude > 6f);
        }

        void Position(Player p)
        {
            var target = FormationTarget(p);
            var d = target - p.transform.position; d.y = 0;
            float m = d.magnitude;
            p.Move(m > 1f ? d / m * Mathf.Clamp01(m / 3f) : Vector3.zero, m > 10f);
        }

        Vector3 FormationTarget(Player p)
        {
            var t = p.team;
            var b = ball.transform.position;
            bool attacking = ball.owner && ball.owner.team == t;
            float prog = Mathf.Clamp(b.x * t.dir / HalfL, -1f, 1f);
            float x = Mathf.Clamp(p.slot.x + 0.25f + prog * 0.5f + (attacking ? 0.2f : 0f), -0.9f, 0.85f);
            float z = Mathf.Clamp(p.slot.y * HalfW * 0.78f + b.z * 0.3f, -HalfW + 2f, HalfW - 2f);
            return new Vector3(x * HalfL * t.dir, 0, z);
        }

        void Carry(Player p)
        {
            var t = p.team;
            var pos = p.transform.position;
            var toGoal = new Vector3(HalfL * t.dir, 0, 0) - pos; toGoal.y = 0;
            float dg = toGoal.magnitude;
            var near = Nearest(t.opp.players, pos, false);
            float dOpp = Flat(near.transform.position - pos);

            if (p.decide <= 0)
            {
                p.decide = Random.Range(0.35f, 0.7f);
                if (dg < 23f && Random.value < 0.55f) { Shoot(p, Random.Range(0.5f, 1f), Random.Range(-0.9f, 0.9f)); return; }
                if ((dOpp < 3.5f && Random.value < 0.75f) || Random.value < 0.12f)
                {
                    var mate = BestPass(p, toGoal.normalized, 1.5f);
                    if (mate) { Pass(p, mate); return; }
                }
            }
            var dir = toGoal.normalized;
            if (dOpp < 6f)
            {
                var away = pos - near.transform.position; away.y = 0;
                dir = (dir + away.normalized * 0.7f).normalized;
            }
            p.Move(dir, dOpp > 4f);
        }

        void Keeper(Player k)
        {
            var t = k.team;
            float gx = -HalfL * t.dir;
            var b = ball.transform.position;
            if (ball.owner == k)
            {
                k.Move(Vector3.zero, false);
                if (k.decide <= 0)
                {
                    var mate = BestPass(k, new Vector3(t.dir, 0, 0), 1f);
                    if (mate) Pass(k, mate);
                    k.decide = 0.5f;
                }
                return;
            }

            float bx = Mathf.Abs(b.x - gx);
            bool inBox = bx < 16.5f && Mathf.Abs(b.z) < 20f;
            Vector3 target;
            if (inBox && !ball.owner && ball.rb.velocity.magnitude < 9f && Nearest(AllPlayers(), b, false) == k)
                target = b;
            else
            {
                float outBy = Mathf.Lerp(1f, 6f, Mathf.InverseLerp(45f, 10f, bx));
                target = new Vector3(gx + outBy * t.dir, 0, Mathf.Clamp(b.z * 0.35f, -3f, 3f));
            }
            var d = target - k.transform.position; d.y = 0;
            k.Move(d.magnitude > 0.3f ? d.normalized * Mathf.Clamp01(d.magnitude / 2f) : Vector3.zero, true);

            TrySave(k);
        }

        void TrySave(Player k)
        {
            var b = ball.transform.position;
            if (ball.owner || Time.time < k.saveLock || !ball.CanTake(k)) return;
            var rel = b - k.transform.position;
            if (new Vector2(rel.x, rel.z).magnitude < 2.2f && b.y < 2.7f)
            {
                k.saveLock = Time.time + 0.8f;
                float sp = ball.rb.velocity.magnitude;
                float chance = Mathf.Clamp(1.05f - (sp - 12f) * 0.035f + (k.stats.keep - 68) * 0.006f, 0.3f, 0.97f);
                k.Act(Mathf.Abs(rel.z) > 0.9f || b.y > 1.6f ? "gk_dive" : "gk_catch");
                if (Random.value < chance)
                {
                    Event($"Save by {k.playerName}");
                    if (sp > 12f && !shootout) k.team.opp.onTarget++;
                    ball.Take(k);
                    k.decide = 1.2f;
                }
                else ball.rb.velocity *= 0.8f;
            }
        }

        // ---------- Actions ----------

        Player BestPass(Player from, Vector3 pref, float alignWeight)
        {
            var t = from.team;
            var pos = from.transform.position;
            Player best = null;
            float bestScore = -999f;
            foreach (var m in t.players)
            {
                if (m == from || m.isKeeper) continue;
                var v = m.transform.position - pos; v.y = 0;
                float d = v.magnitude;
                if (d < 5f || d > 48f) continue;
                float score = Vector3.Dot(v / d, pref) * alignWeight + v.x * t.dir * 0.035f - d * 0.01f;
                float open = 99f;
                foreach (var o in t.opp.players)
                {
                    var op = o.transform.position;
                    open = Mathf.Min(open, Flat(op - m.transform.position));
                    if (DistToSegment(op, pos, m.transform.position) < 1.4f) score -= 2.5f;
                }
                score += Mathf.Min(open, 8f) * 0.25f;
                if (score > bestScore) { bestScore = score; best = m; }
            }
            return best;
        }

        void Pass(Player from, Player to)
        {
            var target = to.transform.position + to.velocity * 0.5f;
            var v = target - from.transform.position; v.y = 0;
            float d = v.magnitude;
            // Weaker passers miss their man by more, and more so over distance.
            float miss = d * Mathf.Lerp(0.1f, 0.012f, from.Skill(from.stats.pass));
            v = Quaternion.Euler(0, Mathf.Atan2(Random.Range(-miss, miss), d) * Mathf.Rad2Deg, 0) * v;
            float speed = Mathf.Min(9f + d * 0.6f, 30f);
            var vel = v / d * speed + Vector3.up * (d > 25f ? d * 0.22f : 0.4f);
            from.transform.rotation = Quaternion.LookRotation(v);
            from.Act("pass");
            ball.Kick(vel);
            receiver = to;
        }

        void Shoot(Player p, float power, float aim)
        {
            var t = p.team;
            var pos = ball.transform.position;
            float dist = Flat(new Vector3(HalfL * t.dir, 0, 0) - pos);
            float spread = Random.Range(-1f, 1f) * (0.8f + (1f - power) * 1.2f + dist * 0.04f) * Mathf.Lerp(1.4f, 0.6f, p.Skill(p.stats.shot));
            var target = new Vector3(HalfL * t.dir, Random.Range(0.25f, 0.9f + power * 1.3f), Mathf.Clamp(aim * 3.1f + spread, -5f, 5f));
            float speed = 17f + power * 13f;
            var flat = target - pos; flat.y = 0;
            float time = flat.magnitude / speed;
            float vy = (target.y - pos.y + 0.5f * 9.81f * time * time) / time;
            p.transform.rotation = Quaternion.LookRotation(flat);
            p.Act("shoot");
            if (!shootout) t.shots++;
            Event($"{p.playerName} shoots");
            ball.Kick(flat.normalized * speed + Vector3.up * vy);
        }

        void TryTackle(Player p, float reach, float chance)
        {
            var owner = ball.owner;
            if (!owner || owner.isKeeper || owner.team == p.team || p.tackleCd > 0) return;
            if (Flat(owner.transform.position - p.transform.position) > reach) return;
            p.tackleCd = 1.3f;
            p.Act("tackle");
            chance = Mathf.Clamp(chance + (p.stats.defend - owner.stats.pass) * 0.006f, 0.1f, 0.85f);
            if (Random.value < chance)
            {
                p.team.tackles++;
                owner.stunUntil = Time.time + 0.6f;
                Event($"{p.playerName} wins the ball");
                ball.Take(p);
                if (p.team.user) controlled = p;
            }
            else if (Random.value < (p.team.user ? 0.25f : 0.12f)) Foul(p, owner);
        }

        // ---------- Fouls, free kicks, penalties ----------

        void Foul(Player by, Player on)
        {
            Sound.I?.Whistle();
            Event($"Foul by {by.playerName} on {on.playerName}");
            var spot = on.transform.position;
            float ownGoal = -HalfL * by.team.dir;
            if (Mathf.Abs(spot.x - ownGoal) < 16.5f && Mathf.Abs(spot.z) < 20.16f)
            {
                StartPenalty(on.team, on.isKeeper ? on.team.players[10] : on);
                return;
            }
            spot.x = Mathf.Clamp(spot.x, -HalfL + 1f, HalfL - 1f);
            spot.z = Mathf.Clamp(spot.z, -HalfW + 1f, HalfW - 1f);
            SetPiece(on.team, spot, on);
            // Wall back 9.15 m.
            foreach (var o in on.team.opp.players)
            {
                var d = o.transform.position - spot; d.y = 0;
                if (d.magnitude < 9.15f) o.Teleport(spot + (d.sqrMagnitude < 0.01f ? Vector3.right * -on.team.dir : d.normalized) * 9.2f, spot - o.transform.position);
            }
            freezeUntil = Time.time + 1.2f;
            banner = "FREE KICK";
            bannerUntil = Time.time + 1.2f;
        }

        void StartPenalty(Team t, Player taker)
        {
            banner = "PENALTY!";
            bannerUntil = Time.time + 2f;
            Event($"Penalty to {t.code}");
            float gx = HalfL * t.dir;
            var spot = new Vector3((HalfL - 11f) * t.dir, 0, 0);
            int n = 0;
            foreach (var p in AllPlayers())
            {
                if (p == taker || p == t.opp.keeper) continue;
                p.Teleport(new Vector3((HalfL - 19f) * t.dir, 0, -14f + (n++ % 20) * 1.5f), new Vector3(t.dir, 0, 0));
            }
            t.opp.keeper.Teleport(new Vector3(gx - 0.3f * t.dir, 0, 0), new Vector3(-t.dir, 0, 0));
            taker.Teleport(spot - new Vector3(t.dir * 1.5f, 0, 0), new Vector3(t.dir, 0, 0));
            ball.Take(taker);
            ball.transform.position = spot + Vector3.up * Ball.Radius;
            penalty = true;
            penaltyTaker = taker;
            taker.decide = 2.5f;
            if (t.user) controlled = taker;
            freezeUntil = Time.time + 2f;
        }

        void PenaltyThink()
        {
            foreach (var p in AllPlayers()) if (p != penaltyTaker) p.Move(Vector3.zero, false);
            var t = penaltyTaker.team;
            var keeper = t.opp.keeper;
            if (ball.owner != penaltyTaker)
            {
                penalty = false; // kicked: back to open play
                float guess = Random.value < 0.5f ? -1f : 1f;
                keeper.Act("gk_dive");
                keeper.Teleport(keeper.transform.position + new Vector3(0, 0, guess * 2.2f), keeper.transform.forward);
                return;
            }
            penaltyTaker.Move(Vector3.zero, false);
            if (!t.user && penaltyTaker.decide <= 0) Shoot(penaltyTaker, Random.Range(0.6f, 1f), Random.Range(-1f, 1f));
            else if (t.user)
            {
                if (Input.GetKeyUp(KeyCode.Space)) ShootReleased(1f);
            }
            // The keeper guesses a side once the ball is struck.
            keeper.Move(Vector3.zero, false);
        }

        // ---------- Shootout ----------

        void StartShootout()
        {
            shootout = true;
            penalty = false;
            home.dir = away.dir = 1; // every kick at the same end
            Sound.I?.Whistle();
            Banner("PENALTY SHOOTOUT", 2f);
            nextKick = true;
            freezeUntil = Time.time + 2f;
        }

        void ShootoutThink()
        {
            if (nextKick)
            {
                nextKick = false;
                int side = kicks[0] <= kicks[1] ? 0 : 1;
                var team = side == 0 ? home : away;
                StartPenalty(team, team.players[10 - kicks[side] % 10]);
                Banner($"{penaltyTaker.playerName} to take", 2f);
                return;
            }
            if (penalty)
            {
                PenaltyThink();
                if (!penalty) kickEnds = Time.time + 2.5f;
                return;
            }
            foreach (var p in AllPlayers()) p.Move(Vector3.zero, false);
            var t = penaltyTaker.team;
            TrySave(t.opp.keeper);
            var b = ball.transform.position;
            bool past = b.x > HalfL + Ball.Radius;
            if (!past && !ball.owner && Time.time < kickEnds) return;
            bool scored = past && Mathf.Abs(b.z) < GoalHalf && b.y < GoalH;
            int i = t == home ? 0 : 1;
            kicks[i]++;
            if (scored)
            {
                pens[i]++;
                Sound.I?.Roar(t.user ? 1f : 0.5f);
            }
            Banner(scored ? "SCORED" : ball.owner ? "SAVED" : "MISSED", 1.5f);
            if (Career.ShootoutDecided(pens[0], pens[1], kicks[0], kicks[1]))
            {
                over = true;
                banner = null;
                Sound.I?.Whistle();
                changed?.Invoke();
                return;
            }
            nextKick = true;
            freezeUntil = Time.time + 1.6f;
        }

        void Referee()
        {
            var b = ball.transform.position;
            var target = new Vector3(b.x - 10f * Mathf.Sign(b.x + 0.01f) * 0.5f, 0, Mathf.Clamp(b.z + 12f, -HalfW, HalfW));
            var d = target - referee.transform.position; d.y = 0;
            referee.Move(d.magnitude > 2f ? d.normalized * Mathf.Clamp01(d.magnitude / 8f) : Vector3.zero, d.magnitude > 15f);
        }

        void LoosePickup()
        {
            if (ball.owner) return;
            var b = ball.transform.position;
            if (b.y > 1f) return;
            Player best = null;
            float bd = 0.85f;
            foreach (var p in AllPlayers())
            {
                if (p.isKeeper || Time.time < p.stunUntil || !ball.CanTake(p)) continue;
                float d = Flat(p.transform.position + p.transform.forward * 0.35f - b);
                if (d < bd) { bd = d; best = p; }
            }
            if (best)
            {
                ball.Take(best);
                if (best.team.user) controlled = best;
            }
        }

        // ---------- Rules ----------

        void CheckOut()
        {
            var b = ball.transform.position;
            if (Mathf.Abs(b.x) > HalfL + Ball.Radius)
            {
                int side = b.x > 0 ? 1 : -1;
                Team scorer = home.dir == side ? home : away;
                if (Mathf.Abs(b.z) < GoalHalf && b.y < GoalH) { Goal(scorer); return; }
                Team defending = scorer.opp;
                if (ball.lastTouch && ball.lastTouch.team == defending)
                {
                    SetPiece(scorer, new Vector3(side * (HalfL - 0.4f), 0, Mathf.Sign(b.z) * (HalfW - 0.4f)), null);
                    Event($"Corner to {scorer.code}");
                }
                else
                {
                    SetPiece(defending, new Vector3(side * (HalfL - 5.5f), 0, 0), defending.keeper);
                    Event($"Goal kick to {defending.code}");
                }
            }
            else if (Mathf.Abs(b.z) > HalfW + Ball.Radius)
            {
                Team t = ball.lastTouch ? ball.lastTouch.team.opp : home;
                SetPiece(t, new Vector3(Mathf.Clamp(b.x, -HalfL + 1f, HalfL - 1f), 0, Mathf.Sign(b.z) * (HalfW - 0.3f)), null);
                Event($"Throw-in to {t.code}");
            }
        }

        void SetPiece(Team t, Vector3 spot, Player taker)
        {
            if (!taker) taker = Nearest(t.players, spot, true);
            var face = new Vector3(-spot.x * 0.3f, 0, -spot.z);
            if (face.sqrMagnitude < 0.01f) face = new Vector3(t.dir, 0, 0);
            taker.Teleport(spot, face);
            ball.Take(taker);
            ball.transform.position = spot + taker.transform.forward * 0.55f + Vector3.up * Ball.Radius;
            taker.decide = 0.6f;
            if (t.user) controlled = taker;
            freezeUntil = Time.time + 0.7f;
        }

        void Goal(Team scorer)
        {
            scorer.score++;
            if (ball.lastTouch && ball.lastTouch.team == scorer) scorer.onTarget++;
            Sound.I?.Roar(scorer.user ? 1f : 0.5f);
            foreach (var p in scorer.players) p.Act("celebrate");
            lastScorer = ball.lastTouch && ball.lastTouch.team == scorer ? ball.lastTouch : scorer.players[10];
            var by = ball.lastTouch && ball.lastTouch.team == scorer ? ball.lastTouch.playerName : "Own goal";
            Director.I?.Celebrate(lastScorer);
            Event($"{Mathf.FloorToInt(Minute)}' GOAL - {by}");
            banner = "GOAL!";
            bannerUntil = Time.time + 3.5f;
            freezeUntil = Time.time + 3.5f;
            penalty = false;
            pendingKickoff = scorer.opp;
            changed?.Invoke();
        }

        // ---------- Helpers ----------

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; ab.y = 0;
            var ap = p - a; ap.y = 0;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 0.001f));
            return Flat(ap - ab * t);
        }

        static Player Nearest(IEnumerable<Player> list, Vector3 pos, bool skipKeeper)
        {
            Player best = null;
            float bd = float.MaxValue;
            foreach (var p in list)
            {
                if (skipKeeper && p.isKeeper) continue;
                float d = Flat(p.transform.position - pos);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }
    }
}
