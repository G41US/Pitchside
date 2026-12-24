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

        const float Speed = 6.4f, SprintSpeed = 8.6f;
        Vector3 moveDir;
        bool sprinting;
        float stride;
        Transform legL, legR, armL, armR;
        Animator anim;
        System.Collections.Generic.HashSet<string> triggers;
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
                p.triggers = new System.Collections.Generic.HashSet<string>();
                foreach (var prm in p.anim.parameters)
                    if (prm.type == AnimatorControllerParameterType.Trigger) p.triggers.Add(prm.name);
                // Mixamo bot: main surface takes the shirt colour, joints take the shorts colour.
                foreach (var r in body.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials;
                    foreach (var m in mats)
                    {
                        bool joints = m.name.ToLowerInvariant().Contains("joint");
                        m.color = joints ? team.shorts * 0.9f : (keeper ? team.keeperColor : team.shirt);
                        m.SetFloat("_Glossiness", 0.35f);
                    }
                    r.materials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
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

        void OnDestroy()
        {
            if (!anim) return;
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials) Destroy(m); // kit materials are per player
        }

        public void Act(string trigger)
        {
            if (anim && triggers.Contains(trigger)) anim.SetTrigger(trigger);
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
            face.y = 0;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            decide -= dt;
            tackleCd -= dt;
            float top = (sprinting ? SprintSpeed : Speed) * (HasBall ? 0.9f : 1f) * (isKeeper ? 1.1f : stats == null ? 1f : Mathf.Lerp(0.9f, 1.08f, Skill(stats.pace)));
            if (Time.time < stunUntil) top *= 0.3f;
            velocity = Vector3.MoveTowards(velocity, moveDir * top, 22f * dt);
            var pos = transform.position + velocity * dt;
            pos.x = Mathf.Clamp(pos.x, -Match.HalfL - 3f, Match.HalfL + 3f);
            pos.z = Mathf.Clamp(pos.z, -Match.HalfW - 3f, Match.HalfW + 3f);
            pos.y = 0;
            transform.position = pos;

            Vector3 face = velocity.sqrMagnitude > 0.2f ? velocity : (Match.I && Match.I.live ? Match.I.ball.transform.position - pos : transform.forward);
            face.y = 0;
            if (face.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 1f - Mathf.Exp(-12f * dt));

            if (anim)
            {
                anim.SetFloat("Speed", velocity.magnitude);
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
