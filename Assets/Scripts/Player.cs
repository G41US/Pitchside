using UnityEngine;

namespace Pitchside
{
    public class Player : MonoBehaviour
    {
        public Team team;
        public string playerName;
        public int number;
        public Footballer stats;        // null for the referee
        public bool misplaced;          // out of position: every skill suffers
        public bool isKeeper;
        public Vector2 slot;            // formation slot: x -1 own goal .. +1 opponent goal, z -1..1
        public Vector3 velocity;
        public float decide, tackleCd, stunUntil, saveLock;

        const float Speed = 5.6f, SprintSpeed = 8.2f;
        public const float SprintClip = 5.9f; // ground speed of the sprint clip
        Vector3 moveDir;
        bool sprinting;
        float stride;
        Transform legL, legR, armL, armR;
        Animator anim;
        GameObject body;
        static GameObject model;
        static RuntimeAnimatorController keeperAnim;
        static bool modelLoaded;

        // 0 = poor, 1 = elite.
        public float Skill(int value) => Mathf.InverseLerp(42f, 92f, value - (misplaced ? 10 : 0));

        static readonly Color[] Skins =
        {
            new Color(0.36f, 0.22f, 0.14f), new Color(0.25f, 0.16f, 0.1f), new Color(0.55f, 0.38f, 0.26f),
            new Color(0.85f, 0.66f, 0.52f), new Color(0.72f, 0.52f, 0.38f), new Color(0.95f, 0.78f, 0.66f)
        };

        public bool HasBall => Match.I && Match.I.ball.owner == this;

        public static Player Create(Team team, Vector2 slot, bool keeper)
        {
            var root = new GameObject(team.code + (keeper ? " GK" : " Player"));
            var p = root.AddComponent<Player>();
            p.team = team;
            p.slot = slot;
            p.isKeeper = keeper;

            if (!modelLoaded)
            {
                model = Resources.Load<GameObject>("Footballer");
                keeperAnim = Resources.Load<RuntimeAnimatorController>("KeeperAnim");
                modelLoaded = true;
            }
            if (model)
            {
                var body = Instantiate(model, root.transform);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                p.anim = body.GetComponent<Animator>();
                if (keeper && keeperAnim) p.anim.runtimeAnimatorController = keeperAnim;
                p.body = body;
                if (p.anim.isHuman)
                {
                    // Read before the first animation frame, while he still stands in his rest pose facing forward.
                    p.head = p.anim.GetBoneTransform(HumanBodyBones.Head);
                    p.upperL = p.anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    p.upperR = p.anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    p.headForward = Quaternion.Inverse(p.head.rotation) * root.transform.forward;
                }
                root.transform.localScale = Vector3.one * Random.Range(0.97f, 1.04f);
                return p;
            }

            var skin = World.Mat(Skins[Random.Range(0, Skins.Length)], 0.25f);
            var shirt = World.Mat(keeper ? team.keeperColor : team.shirt, 0.2f);
            var shorts = World.Mat(team.shorts, 0.2f);
            var socks = World.Mat(keeper ? team.keeperColor : team.socks, 0.2f);
            var boots = World.Mat(new Color(0.08f, 0.08f, 0.08f), 0.5f);
            var hair = World.Mat(new Color(0.07f, 0.05f, 0.04f), 0.1f);
            var t = root.transform;
            float s = Random.Range(0.96f, 1.06f);
            t.localScale = Vector3.one * s;

            p.legL = Limb(t, "LegL", new Vector3(-0.11f, 0.92f, 0), 0.92f, 0.17f, skin, socks, boots);
            p.legR = Limb(t, "LegR", new Vector3(0.11f, 0.92f, 0), 0.92f, 0.17f, skin, socks, boots);
            World.Box("Shorts", new Vector3(0, 0.88f, 0), new Vector3(0.44f, 0.28f, 0.27f), shorts, t);
            World.Box("Torso", new Vector3(0, 1.3f, 0), new Vector3(0.48f, 0.6f, 0.26f), shirt, t);
            World.Box("Neck", new Vector3(0, 1.64f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin, t);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(t, false);
            head.transform.localPosition = new Vector3(0, 1.8f, 0);
            head.transform.localScale = new Vector3(0.24f, 0.27f, 0.25f);
            head.GetComponent<Renderer>().sharedMaterial = skin;
            World.Box("Hair", new Vector3(0, 1.9f, -0.01f), new Vector3(0.24f, 0.08f, 0.24f), hair, t);
            p.armL = Limb(t, "ArmL", new Vector3(-0.31f, 1.56f, 0), 0.62f, 0.12f, shirt, skin);
            p.armR = Limb(t, "ArmR", new Vector3(0.31f, 1.56f, 0), 0.62f, 0.12f, shirt, skin);
            return p;
        }

        // A pivot at the joint with an upper and lower segment, so it can swing.
        static Transform Limb(Transform parent, string name, Vector3 joint, float length, float width, Material upper, Material lower, Material boot = null)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = joint;
            World.Box("Upper", new Vector3(0, -length * 0.3f, 0), new Vector3(width, length * 0.6f, width), upper, pivot);
            World.Box("Lower", new Vector3(0, -length * 0.8f, 0), new Vector3(width * 0.9f, length * 0.4f, width * 0.9f), lower, pivot);
            if (boot)
                World.Box("Boot", new Vector3(0, -length + 0.04f, 0.05f), new Vector3(width, 0.08f, 0.26f), boot, pivot);
            return pivot;
        }

        Transform head, upperL, upperR;
        Vector3 headForward;
        float ease;

        // On top of the clips: eyes follow the ball, and arms hang closer when standing.
        void LateUpdate()
        {
            if (!head || !anim) return;
            bool free = anim.GetCurrentAnimatorStateInfo(0).IsName("Locomotion") && !anim.IsInTransition(0);
            ease = Mathf.MoveTowards(ease, free ? 1 : 0, Time.deltaTime * 5f);
            if (ease <= 0) return;
            float still = ease * Mathf.InverseLerp(2.5f, 0.3f, velocity.magnitude);
            var fwd = transform.forward;
            upperL.rotation = Quaternion.AngleAxis(13f * still, fwd) * upperL.rotation;
            upperR.rotation = Quaternion.AngleAxis(-13f * still, fwd) * upperR.rotation;
            var m = Match.I;
            var want = m && m.live && !HasBall ? m.ball.transform.position + Vector3.up * 0.8f - head.position : fwd * 8f;
            want = Vector3.RotateTowards(fwd, want.normalized, 1.1f, 0);
            want.y = Mathf.Clamp(want.y, -0.25f, 0.2f);
            var now = head.rotation * headForward;
            head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), 0.85f * ease) * head.rotation;
        }

        // Momentum: quick on the spot, wide turns at a sprint.
        void Steer(Vector3 want, float dt)
        {
            float v = velocity.magnitude, target = want.magnitude;
            if (v < 2f || target < 0.1f)
            {
                velocity = Vector3.MoveTowards(velocity, want, (target < 0.1f ? 13f : 16f) * dt);
                return;
            }
            float off = Vector3.Angle(velocity, want) * Mathf.Deg2Rad;
            var dir = Vector3.RotateTowards(velocity / v, want / target, Mathf.Lerp(9f, 4.2f, Mathf.InverseLerp(3f, SprintSpeed, v)) * dt, 0);
            float cornering = Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(0.5f, 2.6f, off));
            float goal = target * cornering;
            velocity = dir * Mathf.MoveTowards(v, goal, (goal > v ? 7.5f : 15f) * dt);
        }

        // Dresses the body: kit, number and a face that always belongs to the same name.
        public void Dress()
        {
            if (body) Look.Apply(body, team, isKeeper, number, playerName);
        }

        void OnDestroy()
        {
            if (!anim) return;
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials) Destroy(m); // kit materials are per player
        }

        // Where each clip is worth starting: the wind-up before these times is too slow for play.
        static float StartOf(string clip) => clip == "pass" ? 0.3f : clip == "shoot" ? 0.55f : clip.StartsWith("gk_dive") ? 0.5f : clip == "gk_catch" ? 0.2f : 0f;

        public void Act(string clip)
        {
            if (anim && anim.HasState(0, Animator.StringToHash(clip))) anim.CrossFadeInFixedTime(clip, 0.07f, 0, StartOf(clip));
        }

        // A kick leaves the boot when the foot arrives, not when the button is pressed.
        System.Action contact;
        float contactAt;
        public bool Winding => contact != null;

        public void Strike(string clip, float delay, System.Action onContact)
        {
            Act(clip);
            contact = onContact;
            contactAt = Time.time + delay;
        }

        // Committed movement (slide tackles, dives): nothing can steer it until it ends.
        Vector3 lunge;
        float lungeUntil, lungeTime;
        public bool Lunging => Time.time < lungeUntil;

        public void Lunge(Vector3 v, float seconds)
        {
            lunge = v;
            lungeTime = seconds;
            lungeUntil = Time.time + seconds;
        }

        public void Move(Vector3 dir, bool sprint)
        {
            dir.y = 0;
            moveDir = Vector3.ClampMagnitude(dir, 1f);
            sprinting = sprint;
        }

        public void Teleport(Vector3 pos, Vector3 face)
        {
            transform.position = pos;
            velocity = Vector3.zero;
            moveDir = Vector3.zero;
            contact = null;
            lungeUntil = 0;
            face.y = 0;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            decide -= dt;
            tackleCd -= dt;
            if (contact != null && Time.time >= contactAt)
            {
                var c = contact;
                contact = null;
                if (HasBall && !Match.I.Frozen) c();
            }
            if (Lunging) velocity = lunge * Mathf.Clamp01((lungeUntil - Time.time) / lungeTime * 1.6f);
            else
            {
                float top = (sprinting ? SprintSpeed : Speed) * (HasBall ? 0.93f : 1f) * (stats == null || isKeeper ? 1f : Mathf.Lerp(0.9f, 1.08f, Skill(stats.pace)));
                if (Time.time < stunUntil) top *= 0.25f;
                if (Winding) top *= 0.55f;
                Steer(moveDir * top, dt);
            }
            var pos = transform.position + velocity * dt;
            pos.x = Mathf.Clamp(pos.x, -Match.HalfL - 3f, Match.HalfL + 3f);
            pos.z = Mathf.Clamp(pos.z, -Match.HalfW - 3f, Match.HalfW + 3f);
            pos.y = 0;
            transform.position = pos;

            Vector3 face = velocity.sqrMagnitude > 1.2f && !(isKeeper && (Lunging || !HasBall)) ? velocity
                : Match.I && Match.I.live && !HasBall ? Match.I.ball.transform.position - pos : transform.forward;
            if (Winding) face = transform.forward;
            face.y = 0;
            if (face.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 1f - Mathf.Exp(-12f * dt));

            if (anim)
            {
                float v = velocity.magnitude;
                anim.SetFloat("Speed", v);
                anim.SetFloat("Rate", Mathf.Max(1f, v / SprintClip)); // legs keep up with the ground
                return;
            }

            // Procedural run cycle.
            float spd = velocity.magnitude;
            stride += spd * dt * 1.7f;
            float amp = Mathf.Clamp01(spd / 5f) * 38f;
            float swing = Mathf.Sin(stride) * amp;
            legL.localRotation = Quaternion.Euler(swing, 0, 0);
            legR.localRotation = Quaternion.Euler(-swing, 0, 0);
            armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0, -6);
            armR.localRotation = Quaternion.Euler(swing * 0.8f, 0, 6);
        }
    }
}
