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
        public int style;
        public int passes, completed;
        public int score, shots, onTarget, tackles;
        public float possession;
    }

    public struct Club
    {
        public string name, code;
        public Color shirt, shorts, socks, keeper;
        public int style; // shirt: 0 plain, 1 stripes, 2 hoops, 3 sash, 4 halves
        public int level; // average rating of the squad in season 1
        public Club(string n, string c, int lv, Color sh, Color so, Color sk, Color k, int st) { style = st; name = n; code = c; level = lv; shirt = sh; shorts = so; socks = sk; keeper = k; }
    }

    public class Match : MonoBehaviour
    {
        public static Match I;
        public static readonly Club[] Clubs =
        {
            new Club("Pitchside FC", "PIT", 66, new Color(0.78f, 0.08f, 0.1f), Color.white, new Color(0.78f, 0.08f, 0.1f), new Color(0.15f, 0.7f, 0.3f), 0),
            new Club("Riverside United", "RIV", 70, new Color(0.1f, 0.22f, 0.7f), new Color(0.1f, 0.12f, 0.2f), Color.white, new Color(0.95f, 0.55f, 0.1f), 3),
            new Club("Lagos Lions", "LAG", 74, new Color(0.05f, 0.5f, 0.25f), Color.white, new Color(0.05f, 0.5f, 0.25f), new Color(0.9f, 0.2f, 0.6f), 2),
            new Club("Atlantic City", "ATL", 68, new Color(0.45f, 0.72f, 0.92f), Color.white, new Color(0.45f, 0.72f, 0.92f), new Color(0.95f, 0.85f, 0.1f), 1),
            new Club("Northbridge", "NOR", 64, new Color(0.12f, 0.12f, 0.14f), new Color(0.12f, 0.12f, 0.14f), Color.white, new Color(0.2f, 0.8f, 0.9f), 0),
            new Club("Crown Royals", "CRO", 72, new Color(0.42f, 0.15f, 0.6f), new Color(0.95f, 0.8f, 0.2f), new Color(0.42f, 0.15f, 0.6f), new Color(0.6f, 0.9f, 0.2f), 4),
            new Club("Savanna Stars", "SAV", 62, new Color(0.95f, 0.62f, 0.1f), new Color(0.3f, 0.12f, 0.08f), new Color(0.95f, 0.62f, 0.1f), new Color(0.3f, 0.5f, 0.95f), 1),
            new Club("Harbour Athletic", "HAR", 60, new Color(0.05f, 0.48f, 0.5f), new Color(0.03f, 0.15f, 0.2f), Color.white, new Color(0.9f, 0.3f, 0.3f), 3),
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
        public bool sprintHeld, pressHeld;
        public bool demo; // nobody at the controls: both sides play themselves

        Camera cam;
        Transform marker, ring;
        Player receiver, offside;
        float runUntil;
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
            new Team { name = c.name, code = c.code, dir = dir, user = user, shirt = c.shirt, shorts = c.shorts, socks = c.socks, keeperColor = c.keeper, style = c.style };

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
                away.style = 0;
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
                    p.Dress();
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
            referee.Dress();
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
            controlled = lastScorer = penaltyTaker = receiver = offside = null;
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
                p.Dress();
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
                t.score = t.shots = t.onTarget = t.tackles = t.passes = t.completed = 0;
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
            receiver = offside = sliding = null;
            setPiece = false;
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
            if (demo) controlled = null; else UpdateControlled();
            Think(home);
            Think(away);
            UserMove();
            SlideContact();
            LoosePickup();
            CheckOut();
        }

        void LateUpdate()
        {
            if (!marker) return;
            marker.gameObject.SetActive(controlled && !penalty && !shootout); // the close penalty camera would fill with it
            ring.gameObject.SetActive(controlled);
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
            var s = StickWorld();
            bool sprint = sprintHeld || Input.GetKey(KeyCode.LeftShift);
            bool press = pressHeld || Input.GetKey(KeyCode.J);
            // A pass on its way to you is met for you until you steer.
            if (controlled == receiver && !ball.owner && s.sqrMagnitude < 0.1f) Chase(controlled);
            else if (press && ball.owner && ball.owner.team == away && !ball.owner.isKeeper) Jockey(controlled, sprint, 0.4f);
            else controlled.Move(s, sprint);
            if (Input.GetKeyDown(KeyCode.J)) PassPressed();
            if (Input.GetKeyDown(KeyCode.L)) ThroughPressed();
            if (Input.GetKeyUp(KeyCode.Space)) ShootReleased(1f);
        }

        public bool Attacking => ball.owner && ball.owner.team == home;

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

        Vector3 Aim()
        {
            var pref = StickWorld();
            return pref.sqrMagnitude < 0.09f ? controlled.transform.forward : pref.normalized;
        }

        public void PassPressed()
        {
            if (Frozen || penalty || shootout || !controlled || !controlled.HasBall || controlled.Winding) return;
            var mate = BestPass(controlled, Aim(), 4f, false);
            if (mate) Pass(controlled, mate, false);
        }

        // Attacking: a ball into the space ahead of a runner. Defending: change player.
        public void ThroughPressed()
        {
            if (!Attacking) { SwitchPressed(); return; }
            if (Frozen || penalty || shootout || !controlled || !controlled.HasBall || controlled.Winding) return;
            var mate = BestPass(controlled, Aim(), 3f, true);
            if (mate) Pass(controlled, mate, true);
        }

        public void ShootReleased(float power)
        {
            if (Frozen || !controlled) return;
            if (!controlled.HasBall)
            {
                if (!penalty && !shootout && ball.owner && ball.owner.team == away) Slide(controlled, StickWorld());
                return;
            }
            if (controlled.Winding) return;
            var s = stick.y + Input.GetAxisRaw("Vertical");
            Shoot(controlled, Mathf.Clamp(power, 0.25f, 1f), Mathf.Clamp(s, -1f, 1f));
        }

        // ---------- AI ----------

        readonly HashSet<Player> marked = new HashSet<Player>();

        void Think(Team t)
        {
            bool ours = ball.owner && ball.owner.team == t;
            Player chaser = null, cover = null;
            if (ball.owner) receiver = null;
            marked.Clear();
            if (!ours)
            {
                var aim = ball.owner ? ball.owner.transform.position : ball.transform.position;
                chaser = Closest(t, aim, null);
                if (ball.owner)
                {
                    if (t.user && chaser && controlled && Flat(controlled.transform.position - aim) < 12f) chaser = null; // the user is on it
                    cover = Closest(t, aim, chaser);
                    if (cover && Flat(cover.transform.position - aim) > 18f) cover = null;
                    marked.Add(ball.owner);
                }
            }

            foreach (var p in t.players)
            {
                if (t.user && p == controlled) continue;
                if (p.isKeeper) Keeper(p);
                else if (ball.owner == p) Carry(p);
                else if (p == receiver && !ball.owner) Chase(p);
                else if (p == chaser) { if (ball.owner) Jockey(p, Flat(ball.owner.transform.position - p.transform.position) > 5f, 0.3f); else if (receiver == null || receiver.team != t) Chase(p); else Position(p); }
                else if (p == cover) Cover(p);
                else Position(p);
            }
        }

        Player Closest(Team t, Vector3 aim, Player skip)
        {
            Player best = null;
            float bd = float.MaxValue;
            foreach (var p in t.players)
            {
                if (p.isKeeper || p == skip || p.Lunging || Time.time < p.stunUntil || (t.user && p == controlled)) continue;
                float d = Flat(p.transform.position - aim);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // Where the runner and the loose ball can first meet.
        Vector3 Meet(Player p, float speed)
        {
            var b = ball.transform.position;
            var v = ball.rb.velocity; v.y = 0;
            for (float t = 0.1f; t < 2.5f; t += 0.1f)
            {
                var at = b + v * ((1 - Mathf.Exp(-0.45f * t)) / 0.45f);
                if (Flat(at - p.transform.position) <= speed * t + 0.4f) return at;
            }
            return b + v * 1.5f;
        }

        void Chase(Player p)
        {
            var d = Meet(p, 7f) - p.transform.position; d.y = 0;
            p.Move(d.normalized * Mathf.Clamp01(d.magnitude), d.magnitude > 2.5f);
        }

        // Stay goal-side of the man on the ball, close in, and pick a moment.
        void Jockey(Player p, bool sprint, float chance)
        {
            var o = ball.owner;
            var goal = new Vector3(-HalfL * p.team.dir, 0, 0);
            var at = o.transform.position + o.velocity * 0.25f;
            float gap = Flat(o.transform.position - p.transform.position);
            var target = at + (goal - at).normalized * (gap > 3f ? 1.4f : 0.7f);
            var d = target - p.transform.position; d.y = 0;
            p.Move(d.normalized * Mathf.Clamp01(d.magnitude * 1.5f), sprint);
            if (gap < 1.5f) TryTackle(p, 1.5f, chance);
        }

        void Cover(Player p)
        {
            var b = ball.owner.transform.position;
            var goal = new Vector3(-HalfL * p.team.dir, 0, 0);
            Go(p, b + (goal - b).normalized * 6.5f, 6f);
        }

        void Go(Player p, Vector3 target, float sprintOver)
        {
            var d = target - p.transform.position; d.y = 0;
            float m = d.magnitude;
            p.Move(m > 0.7f ? d / m * Mathf.Clamp01(m / 2.5f) : Vector3.zero, m > sprintOver);
        }

        void Position(Player p)
        {
            var t = p.team;
            var spot = FormationTarget(p);
            if (ball.owner && ball.owner.team == t) { Go(p, Support(p, spot), 7f); return; }
            // Pick up the nearest free man near your zone, goal-side.
            Player man = null;
            float bd = p.slot.x < -0.5f ? 13f : 9f;
            foreach (var o in t.opp.players)
            {
                if (o.isKeeper || marked.Contains(o)) continue;
                float d = Flat(o.transform.position - spot);
                if (d < bd) { bd = d; man = o; }
            }
            if (man)
            {
                marked.Add(man);
                var goal = new Vector3(-HalfL * t.dir, 0, 0);
                var m = man.transform.position + man.velocity * 0.3f;
                // Tighter near our own goal, looser upfield.
                float tight = Mathf.InverseLerp(20f, -40f, m.x * t.dir);
                spot = Vector3.Lerp(spot, m + (goal - m).normalized * Mathf.Lerp(5f, 2.4f, tight), Mathf.Lerp(0.25f, 0.75f, tight));
            }
            Go(p, spot, 6f);
        }

        // Second-last opponent: nobody may wait beyond him.
        public float OffsideLine(Team t)
        {
            float last = -99f, second = -99f;
            foreach (var o in t.opp.players)
            {
                float x = o.transform.position.x * t.dir;
                if (x > last) { second = last; last = x; } else if (x > second) second = x;
            }
            return Mathf.Max(0f, second, ball.transform.position.x * t.dir);
        }

        // Off the ball: front men threaten the space behind, the rest offer an angle.
        Vector3 Support(Player p, Vector3 spot)
        {
            var t = p.team;
            var b = ball.transform.position;
            float phase = Mathf.PerlinNoise(p.number * 7.3f, Time.time * 0.22f); // each man's own rhythm
            float x = spot.x * t.dir, line = OffsideLine(t);
            if (p.slot.x > -0.3f || (p.slot.x > -0.45f && phase > 0.62f))
            {
                x = Mathf.Max(x, line - (phase > 0.5f ? 0.8f : 6f));
                spot.z += (phase - 0.5f) * 22f;
            }
            x = Mathf.Min(x, line - 0.6f, HalfL - 5f);
            if (Time.time < runUntil && p == receiver) x += 8f;
            spot.x = x * t.dir;
            // Step out from behind a marker.
            foreach (var o in t.opp.players)
                if (DistToSegment(o.transform.position, b, spot) < 1.6f) { spot.z += Mathf.Sign(spot.z - o.transform.position.z + 0.01f) * 3.5f; break; }
            spot.z = Mathf.Clamp(spot.z, -HalfW + 1.5f, HalfW - 1.5f);
            return spot;
        }

        Vector3 FormationTarget(Player p)
        {
            var t = p.team;
            var b = ball.transform.position;
            bool attacking = ball.owner && ball.owner.team == t;
            float prog = Mathf.Clamp(b.x * t.dir / HalfL, -1f, 1f);
            float x = Mathf.Clamp(p.slot.x + 0.24f + prog * 0.55f + (attacking ? 0.26f : 0f), -0.9f, 0.85f);
            float z = Mathf.Clamp(p.slot.y * HalfW * (attacking ? 0.95f : 0.68f) + b.z * (attacking ? 0.15f : 0.32f), -HalfW + 2f, HalfW - 2f);
            return new Vector3(x * HalfL * t.dir, 0, z);
        }

        void Carry(Player p)
        {
            var t = p.team;
            var pos = p.transform.position;
            if (p.Winding) return;
            var goal = new Vector3(HalfL * t.dir, 0, 0);
            var toGoal = goal - pos; toGoal.y = 0;
            float dg = toGoal.magnitude;
            float dOpp = Flat(Nearest(t.opp.players, pos, false).transform.position - pos);

            if (p.decide <= 0)
            {
                p.decide = Random.Range(0.25f, 0.5f);
                float angle = Mathf.Abs(pos.z) / Mathf.Max(1f, HalfL - pos.x * t.dir);
                float want = Mathf.InverseLerp(33f, 14f, dg) * (angle > 1.6f ? 0.25f : 1f) * (Blocked(pos, goal, t) ? 0.45f : 1.1f);
                if (dg < 30f && Random.value < want) { Shoot(p, Random.Range(0.55f, 1f), Random.Range(-0.95f, 0.95f)); return; }
                bool wide = Mathf.Abs(pos.z) > 17f && pos.x * t.dir > HalfL - 20f;
                bool pressed = dOpp < 3f;
                if (Random.value < (pressed ? 0.75f : wide ? 0.6f : 0.25f))
                {
                    bool through = Random.value < (pressed ? 0.2f : 0.5f);
                    var mate = BestPass(p, wide ? new Vector3(0, 0, -Mathf.Sign(pos.z)) : toGoal.normalized, pressed ? 0.6f : 1.6f, through);
                    // With time on the ball, only a pass that gains ground beats running with it.
                    if (mate && (pressed || wide || through || (mate.transform.position.x - pos.x) * t.dir > 4f)) { Pass(p, mate, through); return; }
                }
            }
            // Dribble: of several headings, take the one with room that still goes forward.
            Vector3 best = toGoal.normalized;
            float bs = -99f;
            for (int a = -100; a <= 100; a += 20)
            {
                var dir = Quaternion.Euler(0, a, 0) * toGoal.normalized;
                float s = Mathf.Cos(a * Mathf.Deg2Rad) * 1.3f + Vector3.Dot(dir, p.transform.forward) * 0.35f;
                var ahead = pos + dir * 5f;
                if (Mathf.Abs(ahead.z) > HalfW - 1f || Mathf.Abs(ahead.x) > HalfL - 0.5f) s -= 3f;
                foreach (var o in t.opp.players)
                {
                    float d = DistToSegment(o.transform.position + o.velocity * 0.25f, pos, ahead);
                    if (d < 3f) s -= (3f - d) * 0.7f;
                }
                if (s > bs) { bs = s; best = dir; }
            }
            p.Move(best, dOpp > 4.5f || Vector3.Dot(best, p.transform.forward) > 0.9f && dOpp < 2.5f);
        }

        bool Blocked(Vector3 from, Vector3 to, Team t)
        {
            foreach (var o in t.opp.players)
                if (!o.isKeeper && DistToSegment(o.transform.position, from, to) < 0.8f && Flat(o.transform.position - from) < 9f) return true;
            return false;
        }

        void Keeper(Player k)
        {
            var t = k.team;
            float gx = -HalfL * t.dir;
            var b = ball.transform.position;
            if (ball.owner == k)
            {
                k.Move(Vector3.zero, false);
                if (k.decide <= 0 && !k.Winding)
                {
                    var mate = BestPass(k, new Vector3(t.dir, 0, 0), 0.6f, false);
                    if (mate) Pass(k, mate, false);
                    k.decide = 0.6f;
                }
                return;
            }
            TrySave(k);
            if (k.Lunging) return;

            var goal = new Vector3(gx, 0, 0);
            var out_ = b - goal; out_.y = 0;
            float bd = out_.magnitude;
            Vector3 target;
            var first = Nearest(AllPlayers(), b, false);
            if (bd < 17f && Mathf.Abs(b.z) < 19f && !ball.owner && ball.rb.velocity.magnitude < 10f && first == k) target = b;
            // One on one: come out and make the goal small.
            else if (ball.owner && ball.owner.team != t && bd < 16f && !Covered(k, goal)) target = goal + out_ * 0.55f;
            else target = goal + out_.normalized * Mathf.Lerp(1.2f, 5f, Mathf.InverseLerp(12f, 50f, bd));
            target.z = Mathf.Clamp(target.z, -9f, 9f);
            var d = target - k.transform.position; d.y = 0;
            k.Move(d.magnitude > 0.25f ? d.normalized * Mathf.Clamp01(d.magnitude / 1.5f) : Vector3.zero, d.magnitude > 3f);
            if (ball.owner && ball.owner.team != t && Flat(b - k.transform.position) < 1.3f && Time.time > k.saveLock)
            {
                k.saveLock = Time.time + 1f; // smothers it at the striker's feet, or doesn't
                if (Random.value < Mathf.Lerp(0.35f, 0.7f, k.Skill(k.stats.keep))) { ball.owner.stunUntil = Time.time + 0.7f; k.Act("gk_catch"); Claim(k); }
            }
        }

        bool Covered(Player k, Vector3 goal)
        {
            foreach (var p in k.team.players)
                if (p != k && Flat(p.transform.position - goal) < Flat(ball.transform.position - goal) - 0.5f && DistToSegment(p.transform.position, ball.transform.position, goal) < 2.5f) return true;
            return false;
        }

        void Claim(Player k)
        {
            ball.Take(k);
            receiver = offside = null;
            k.decide = 1.4f;
        }

        // Reads the shot, throws himself at where it will cross, and only stops what he reaches.
        void TrySave(Player k)
        {
            if (ball.owner || !ball.CanTake(k)) return;
            var b = ball.transform.position;
            var v = ball.rb.velocity;
            var pos = k.transform.position;
            float side = shootout ? 1f : -k.team.dir;      // +1: defending the +x goal
            float skill = k.Skill(k.stats.keep);
            float speed = v.magnitude;
            if (!k.Lunging && Time.time >= k.saveLock && v.x * side > 7f)
            {
                float time = (pos.x - b.x) / v.x;
                if (time > 0 && time < Mathf.Lerp(0.5f, 0.68f, skill))
                {
                    float z = b.z + v.z * time, y = b.y + v.y * time - 4.9f * time * time;
                    float toLine = (HalfL * side - b.x) / v.x, zLine = b.z + v.z * toLine;
                    if (Mathf.Abs(zLine) < GoalHalf + 0.8f && y < 3.2f)
                    {
                        float dz = z - pos.z + Random.Range(-1f, 1f) * Mathf.Lerp(0.45f, 0.1f, skill);
                        k.saveLock = Time.time + 1.3f;
                        if (Mathf.Abs(dz) < 0.7f) { k.Act("gk_catch"); k.Lunge(new Vector3(0, 0, dz / Mathf.Max(time, 0.12f)), Mathf.Max(time, 0.12f)); }
                        else Dive(k, dz, Mathf.Lerp(4.8f, 6.2f, skill));
                    }
                }
            }
            // Hands: a body's height standing, further along the dive.
            var hands = pos + Vector3.up * Mathf.Clamp(b.y, 0.3f, k.Lunging ? 2.3f : 2.1f);
            if (k.Lunging) hands += k.velocity.normalized * 0.7f;
            var gap = b - hands;
            if (Mathf.Abs(gap.x) > 0.9f || new Vector2(gap.y, gap.z).magnitude > 0.92f) return;
            if (speed > 12f && !shootout) k.team.opp.onTarget++;
            k.saveLock = Time.time + 0.8f;
            if (Random.value < Mathf.Clamp(1.25f - speed * 0.035f + skill * 0.2f, 0.15f, 0.98f))
            {
                Event($"Save by {k.playerName}");
                Claim(k);
                return;
            }
            Event($"{k.playerName} parries");
            ball.lastTouch = k;
            ball.Deflect(new Vector3(-v.x * 0.25f, Random.Range(1f, 3f), (gap.z >= 0 ? 1 : -1) * Random.Range(4f, 8f)), k);
        }

        void Dive(Player k, float dz, float speed)
        {
            // The clip throws him to his left; the mirrored one to his right.
            bool left = Vector3.Dot(new Vector3(0, 0, dz), -k.transform.right) > 0;
            k.Act(left ? "gk_dive" : "gk_dive_m");
            k.Lunge(new Vector3(0, 0, Mathf.Sign(dz) * Mathf.Min(speed, Mathf.Abs(dz) * 3.2f)), 0.75f);
            k.stunUntil = Time.time + 1.5f;
        }

        // ---------- Actions ----------

        Player BestPass(Player from, Vector3 pref, float alignWeight, bool through)
        {
            var t = from.team;
            var pos = from.transform.position;
            float line = OffsideLine(t);
            Player best = null;
            float bestScore = -2.2f;
            foreach (var m in t.players)
            {
                if (m == from || m.isKeeper) continue;
                var to = m.transform.position + (through ? Ahead(m) : m.velocity * 0.4f);
                var v = to - pos; v.y = 0;
                float d = v.magnitude;
                if (d < 4f || d > 45f) continue;
                float score = Vector3.Dot(v / d, pref) * alignWeight + v.x * t.dir * (through ? 0.08f : 0.055f) - d * 0.018f;
                if (m.transform.position.x * t.dir > line + 0.2f) score -= 3f;
                float open = 99f;
                foreach (var o in t.opp.players)
                {
                    var op = o.transform.position + o.velocity * 0.3f;
                    open = Mathf.Min(open, Flat(op - to));
                    float near = DistToSegment(op, pos, to);
                    if (near < 2f && d < 28f) score -= (2f - near) * 1.4f;
                }
                score += Mathf.Min(open, 7f) * 0.22f;
                if (score > bestScore) { bestScore = score; best = m; }
            }
            // The user always gets a pass away; the AI may prefer to keep it.
            return best ? best : from.team.user && from == controlled ? NearestMate(from, pref) : null;
        }

        Player NearestMate(Player from, Vector3 pref)
        {
            Player best = null;
            float bs = float.MaxValue;
            foreach (var m in from.team.players)
            {
                if (m == from || m.isKeeper) continue;
                var v = m.transform.position - from.transform.position;
                float s = Flat(v) * (1.6f - Vector3.Dot(v.normalized, pref));
                if (s < bs) { bs = s; best = m; }
            }
            return best;
        }

        Vector3 Ahead(Player m) => new Vector3(m.team.dir * 7f, 0, 0) + m.velocity * 0.6f;

        void Pass(Player from, Player to, bool through)
        {
            var look = to.transform.position - from.transform.position; look.y = 0;
            from.transform.rotation = Quaternion.LookRotation(look);
            from.Strike("pass", 0.15f, () =>
            {
                var pos = from.transform.position;
                var target = to.transform.position;
                float d = Flat(target - pos), speed = 0;
                for (int i = 0; i < 2; i++) // lead the runner by the ball's travel time
                {
                    speed = Mathf.Min(8f + d * 0.52f, 27f);
                    target = to.transform.position + (through ? Ahead(to) : to.velocity * (d / speed * 0.9f));
                    target.x = Mathf.Clamp(target.x, -HalfL + 2f, HalfL - 2f);
                    target.z = Mathf.Clamp(target.z, -HalfW + 1f, HalfW - 1f);
                    d = Flat(target - pos);
                }
                var v = target - pos; v.y = 0;
                // Weaker passers miss their man by more, and more so over distance.
                float miss = d * Mathf.Lerp(0.09f, 0.01f, from.Skill(from.stats.pass));
                v = Quaternion.Euler(0, Mathf.Atan2(Random.Range(-miss, miss), d) * Mathf.Rad2Deg, 0) * v;
                offside = !setPiece && to.transform.position.x * to.team.dir > OffsideLine(to.team) + 0.35f ? to : null;
                setPiece = false;
                bool lofted = d > 27f || (d > 14f && Blocked(pos, target, from.team));
                if (lofted)
                {
                    float time = Mathf.Lerp(0.9f, 1.9f, Mathf.InverseLerp(14f, 45f, d));
                    ball.Kick(v.normalized * (d / time * 1.12f) + Vector3.up * (4.9f * time));
                }
                else ball.Kick(v.normalized * speed + Vector3.up * 0.3f);
                from.team.passes++;
                receiver = to;
                runUntil = Time.time + 2f;
                if (from.team.user && !demo) { controlled = to; switchTimer = 1.2f; }
            });
        }

        void Shoot(Player p, float power, float aim)
        {
            var t = p.team;
            var goal = new Vector3(HalfL * t.dir, 0, 0);
            var look = goal - p.transform.position; look.y = 0;
            p.transform.rotation = Quaternion.LookRotation(look);
            p.Strike("shoot", 0.2f, () =>
            {
                var pos = ball.transform.position;
                float dist = Flat(goal - pos);
                float skill = p.Skill(p.stats.shot);
                // Rushed, far-out and badly powered shots stray.
                float rushed = penalty ? 0 : Mathf.InverseLerp(3f, 0.8f, Flat(Nearest(t.opp.players, pos, true).transform.position - pos));
                float wild = Mathf.Lerp(0.17f, 0.055f, skill) * (1f + rushed * 0.7f + Mathf.Max(0, power - 0.85f) * 3f);
                float z = Mathf.Clamp(aim, -1f, 1f) * 3f + Gauss() * dist * wild * 0.75f;
                float y = Mathf.Max(0.2f, 0.35f + power * 1.25f + Gauss() * dist * wild * 0.5f);
                var target = new Vector3(HalfL * t.dir, y, z);
                float speed = 16f + power * 13f;
                var flat = target - pos; flat.y = 0;
                float time = flat.magnitude / speed;
                float vy = (y - pos.y + 0.5f * 9.81f * time * time) / time;
                if (!shootout) t.shots++;
                receiver = offside = null;
                setPiece = false;
                Event($"{p.playerName} shoots");
                ball.Kick(flat.normalized * speed * (1f + time * 0.15f) + Vector3.up * vy);
            });
        }

        static float Gauss() => (Random.value + Random.value + Random.value - 1.5f) * 1.4f;

        void TryTackle(Player p, float reach, float chance)
        {
            var owner = ball.owner;
            if (!owner || owner.isKeeper || owner.team == p.team || p.tackleCd > 0) return;
            if (Flat(owner.transform.position - p.transform.position) > reach) return;
            p.tackleCd = 0.9f;
            p.Act("pass"); // a poke with the foot; the slide is its own move
            chance = Mathf.Clamp(chance + (p.stats.defend - owner.stats.pass) * 0.006f, 0.1f, 0.8f);
            if (Random.value < chance) Win(p, owner);
            else if (Random.value < 0.07f) Foul(p, owner);
            else p.stunUntil = Time.time + 0.35f; // beaten for a stride
        }

        void Win(Player p, Player owner)
        {
            p.team.tackles++;
            owner.stunUntil = Time.time + 0.6f;
            Event($"{p.playerName} wins the ball");
            ball.Take(p);
            p.decide = 0.4f;
            if (p.team.user && !demo) controlled = p;
        }

        // Slide tackle: long reach, long recovery, and trouble if it comes from behind.
        void Slide(Player p, Vector3 dir)
        {
            if (p.Lunging || p.tackleCd > 0) return;
            var owner = ball.owner;
            var to = owner.transform.position + owner.velocity * 0.3f - p.transform.position; to.y = 0;
            if (dir.sqrMagnitude < 0.09f || Vector3.Angle(dir, to) < 50f && to.magnitude < 6f) dir = to;
            dir.Normalize();
            p.transform.rotation = Quaternion.LookRotation(dir);
            p.Act("tackle");
            p.Lunge(dir * 8.5f, 0.7f);
            p.tackleCd = 2f;
            p.stunUntil = Time.time + 1.4f;
            sliding = p;
        }

        Player sliding;
        bool setPiece;

        void SlideContact()
        {
            if (!sliding) return;
            var p = sliding;
            var owner = ball.owner;
            if (!p.Lunging || !owner || owner.team == p.team || owner.isKeeper) { sliding = null; return; }
            if (Flat(ball.transform.position - p.transform.position) > 1.25f && Flat(owner.transform.position - p.transform.position) > 0.8f) return;
            sliding = null;
            bool behind = Vector3.Dot(owner.transform.forward, p.velocity.normalized) > 0.6f;
            if (Random.value < (behind ? 0.65f : 0.15f)) { Foul(p, owner); return; }
            p.team.tackles++;
            owner.stunUntil = Time.time + 0.9f;
            Event($"{p.playerName} slides in");
            ball.owner = p;
            ball.Kick(p.velocity.normalized * 7f);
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
            if (t.user && !demo) controlled = taker;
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
                Dive(keeper, guess * Random.Range(1.2f, 2.4f), 5f);
                keeper.saveLock = Time.time + 1.3f;
                return;
            }
            penaltyTaker.Move(Vector3.zero, false);
            if ((!t.user || demo) && penaltyTaker.decide <= 0 && !penaltyTaker.Winding) Shoot(penaltyTaker, Random.Range(0.6f, 1f), Random.Range(-1f, 1f));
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
            float pace = ball.rb.velocity.magnitude;
            Player best = null;
            float bd = 1f;
            foreach (var p in AllPlayers())
            {
                if (p.isKeeper || p.Lunging || Time.time < p.stunUntil || !ball.CanTake(p)) continue;
                // The intended man takes it on the chest; anyone else needs it low, and slow enough to react to.
                bool meant = p == receiver;
                if (b.y > (meant ? 1.9f : 1.2f)) continue;
                float reach = meant ? 1.1f : pace > 15f ? 0.55f : 0.85f;
                float d = Flat(p.transform.position + p.transform.forward * 0.35f - b) / reach;
                if (d < bd) { bd = d; best = p; }
            }
            if (!best) return;
            if (best == offside) { Offside(best); return; }
            if (receiver && best.team == receiver.team) best.team.completed++;
            offside = null;
            ball.Take(best);
            best.decide = Random.Range(0.2f, 0.45f);
            if (best.team.user && !demo) controlled = best;
        }

        void Offside(Player p)
        {
            offside = receiver = null;
            Event($"Offside: {p.playerName}");
            Sound.I?.Whistle();
            var spot = p.transform.position;
            SetPiece(p.team.opp, new Vector3(Mathf.Clamp(spot.x, -HalfL + 1f, HalfL - 1f), 0, spot.z), null);
            Banner("OFFSIDE", 1.2f);
            freezeUntil = Time.time + 1.2f;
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
            setPiece = true;
            receiver = offside = sliding = null;
            if (t.user && !demo) controlled = taker;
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
