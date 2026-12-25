using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Pitchside
{
    // Builds the whole game at startup: no hand-made scene or prefabs needed.
    public static class World
    {
        static Material baseMat;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            new GameObject("Diagnostics").AddComponent<Diagnostics>();
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            var args = System.Environment.GetCommandLineArgs();
            System.Func<string, bool> Has = a => System.Array.IndexOf(args, a) >= 0;
            if (Has("-noshadows")) QualitySettings.shadows = ShadowQuality.Disable;
            else
            {
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = 170f;
                QualitySettings.shadowCascades = 2;
            }
            // MSAA is set at build time: changing it at runtime can leave Android with a black screen.
            if (Has("-nophysics")) Physics.simulationMode = SimulationMode.Script;

            baseMat = Resources.Load<Material>("Std");
            if (baseMat == null) baseMat = new Material(Shader.Find("Standard"));

            if (!Has("-noworld"))
            {
                Lighting();
                Pitch();
                Goal(1);
                Goal(-1);
                Stadium();
            }

            var ball = Ball.Create();
            var camGo = new GameObject("Broadcast Camera");
            camGo.SetActive(false); // post-processing must be initialised before the camera first renders
            var cam = camGo.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.allowHDR = true;
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.07f);
            cam.transform.position = new Vector3(0, 23, -58);
            cam.gameObject.AddComponent<BroadcastCam>().target = ball.transform;
            cam.gameObject.AddComponent<Director>();
            camGo.AddComponent<AudioListener>();
            PostFx(cam);
            camGo.SetActive(true);
            new GameObject("Sound").AddComponent<Sound>();

            var match = new GameObject("Match").AddComponent<Match>();
            match.Init(ball, cam);
            Career.Load();
            if (Has("-smoketest")) Career.SelfCheck();
            if (!Has("-nohud")) new GameObject("HUD").AddComponent<Hud>();
            Debug.Log("PITCHSIDE BOOT OK");
        }

        static void PostFx(Camera cam)
        {
            var holder = Resources.Load<PostFxHolder>("PostFX");
            if (!holder || !holder.resources) return;
            var layer = cam.gameObject.AddComponent<PostProcessLayer>();
            layer.Init(holder.resources);
            layer.volumeTrigger = cam.transform;
            layer.volumeLayer = 1; // Default layer
            layer.antialiasingMode = PostProcessLayer.Antialiasing.None;

            var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            var bloom = profile.AddSettings<Bloom>();
            bloom.intensity.Override(0.8f);
            bloom.threshold.Override(1.1f);
            bloom.softKnee.Override(0.6f);
            var grade = profile.AddSettings<ColorGrading>();
            grade.tonemapper.Override(Tonemapper.ACES);
            grade.postExposure.Override(0.45f);
            grade.saturation.Override(8f);
            grade.contrast.Override(12f);
            grade.temperature.Override(4f);
            var vignette = profile.AddSettings<Vignette>();
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);

            var vol = new GameObject("PostFX").AddComponent<PostProcessVolume>();
            vol.isGlobal = true;
            vol.priority = 1;
            vol.sharedProfile = profile;
        }

        static Texture2D GrassNormal()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
            var h = new float[n * n];
            for (int i = 0; i < h.Length; i++)
            {
                int x = i % n, y = i / n;
                h[i] = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) * 0.5f + Random.value * 0.5f; // blades + clumps
            }
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n];
                float dy = h[((y + 1) % n) * n + x] - h[((y + n - 1) % n) * n + x];
                var nrm = new Vector3(-dx, -dy, 1f).normalized;
                px[y * n + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1);
            }
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 8;
            return t;
        }

        public static Material Mat(Color c, float smooth = 0.15f)
        {
            if (cache.TryGetValue(c, out var m)) return m;
            m = new Material(baseMat) { color = c };
            m.SetFloat("_Glossiness", smooth);
            cache[c] = m;
            return m;
        }

        public static GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null, bool collider = false, bool shadows = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (parent) g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
            return g;
        }

        // Night match: a high floodlight key with soft shadows, a cool fill, dark sky.
        static void Lighting()
        {
            var key = new GameObject("Floodlights").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.98f, 0.94f);
            key.intensity = 1.05f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.55f;
            key.transform.rotation = Quaternion.Euler(52f, 28f, 0f) /* from the camera's side, so faces are lit */;
            RenderSettings.sun = key;
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.8f, 0.86f, 1f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(45f, 208f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.2f, 0.23f, 0.32f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.35f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.17f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.08f);
            RenderSettings.fogStartDistance = 140f;
            RenderSettings.fogEndDistance = 360f;
        }

        static Material Glow(Color c, float strength)
        {
            var src = Resources.Load<Material>("StdEmissive");
            var m = new Material(src ? src : baseMat) { color = c * 0.5f };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * strength);
            return m;
        }

        static Texture2D GrassTexture()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var light = new Color(0.27f, 0.52f, 0.19f);
            var dark = new Color(0.21f, 0.43f, 0.15f);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = x < n / 2 ? light : dark;
                float noise = (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) - 0.5f) * 0.05f + (Random.value - 0.5f) * 0.025f;
                px[y * n + x] = new Color(c.r + noise, c.g + noise * 1.4f, c.b + noise, 1);
            }
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return t;
        }

        static void Pitch()
        {
            var root = new GameObject("Pitch").transform;
            var outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
            outer.name = "Surround";
            outer.transform.localScale = new Vector3(30, 1, 22);
            outer.transform.position = new Vector3(0, -0.02f, 0);
            outer.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.2f, 0.36f, 0.16f));

            var grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
            grass.name = "Grass";
            grass.transform.SetParent(root);
            grass.transform.localScale = new Vector3(12.6f, 1, 8.6f); // 126 x 86 m, the ball physics floor
            var normalBase = Resources.Load<Material>("StdNormal");
            var gm = new Material(normalBase ? normalBase : baseMat) { mainTexture = GrassTexture() };
            gm.SetFloat("_Glossiness", 0.18f);
            if (normalBase)
            {
                gm.SetTexture("_BumpMap", GrassNormal());
                gm.SetFloat("_BumpScale", 0.35f);
                gm.EnableKeyword("_NORMALMAP");
            }
            gm.mainTextureScale = new Vector2(126f / 10.5f, 86f / 10.5f); // 2 mowing stripes per 10.5 m (20 across the pitch)
            gm.mainTextureOffset = new Vector2(0.5f, 0);
            grass.GetComponent<Renderer>().sharedMaterial = gm;
            grass.GetComponent<Collider>().material = new PhysicMaterial { bounciness = 0.55f, dynamicFriction = 0.5f, staticFriction = 0.5f, bounceCombine = PhysicMaterialCombine.Maximum };

            var white = Mat(new Color(0.95f, 0.95f, 0.95f), 0.05f);
            float L = Match.HalfL, W = Match.HalfW;
            lineRoot = root;
            lineMat = white;
            Rect(-L, L, -W, W);
            Line(new Vector3(0, 0, -W), new Vector3(0, 0, W));
            Arc(Vector3.zero, 9.15f, 0, 360, 48);
            foreach (var s in new[] { -1f, 1f })
            {
                Rect(s * L, s * (L - 16.5f), -20.16f, 20.16f);
                Rect(s * L, s * (L - 5.5f), -9.16f, 9.16f);
                var spot = new Vector3(s * (L - 11f), 0, 0);
                Box("Spot", spot + Vector3.up * 0.006f, new Vector3(0.3f, 0.01f, 0.3f), white, root, false, false);
                // Penalty arc: only the part outside the box.
                float half = Mathf.Acos(5.5f / 9.15f) * Mathf.Rad2Deg;
                if (s > 0) Arc(spot, 9.15f, 180 - half, 180 + half, 14); else Arc(spot, 9.15f, -half, half, 14);
            }
            Box("Spot", new Vector3(0, 0.006f, 0), new Vector3(0.3f, 0.01f, 0.3f), white, root, false, false);
        }

        static Transform lineRoot;
        static Material lineMat;

        static void Line(Vector3 a, Vector3 b)
        {
            var mid = (a + b) / 2;
            var len = Vector3.Distance(a, b);
            var g = Box("Line", new Vector3(mid.x, 0.006f, mid.z), new Vector3(0.12f, 0.01f, len + 0.12f), lineMat, lineRoot, false, false);
            g.transform.rotation = Quaternion.LookRotation(b - a);
        }

        static void Rect(float x0, float x1, float z0, float z1)
        {
            Line(new Vector3(x0, 0, z0), new Vector3(x1, 0, z0));
            Line(new Vector3(x1, 0, z0), new Vector3(x1, 0, z1));
            Line(new Vector3(x1, 0, z1), new Vector3(x0, 0, z1));
            Line(new Vector3(x0, 0, z1), new Vector3(x0, 0, z0));
        }

        static void Arc(Vector3 c, float r, float from, float to, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.Lerp(from, to, i / (float)seg) * Mathf.Deg2Rad, a1 = Mathf.Lerp(from, to, (i + 1) / (float)seg) * Mathf.Deg2Rad;
                Line(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r);
            }
        }

        static void Goal(int side)
        {
            var root = new GameObject("Goal").transform;
            float x = side * Match.HalfL;
            var white = Mat(Color.white, 0.6f);
            var net = Mat(new Color(0.85f, 0.85f, 0.85f), 0f);
            float h = Match.GoalH, w = Match.GoalHalf, d = 2f;
            Box("Post", new Vector3(x + side * 0.06f, h / 2, -w - 0.06f), new Vector3(0.12f, h, 0.12f), white, root, true);
            Box("Post", new Vector3(x + side * 0.06f, h / 2, w + 0.06f), new Vector3(0.12f, h, 0.12f), white, root, true);
            Box("Bar", new Vector3(x + side * 0.06f, h + 0.06f, 0), new Vector3(0.12f, 0.12f, 2 * w + 0.24f), white, root, true);
            // Net drawn as thin strings.
            for (float z = -w; z <= w + 0.01f; z += 0.5f)
            {
                Box("Net", new Vector3(x + side * d, h * 0.45f, z), new Vector3(0.025f, h * 0.9f, 0.025f), net, root, false, false);
                var top = Box("Net", new Vector3(x + side * d / 2, h - 0.1f, z), new Vector3(d, 0.025f, 0.025f), net, root, false, false);
                top.transform.rotation = Quaternion.Euler(0, 0, side * -9f);
            }
            for (float y = 0.3f; y < h; y += 0.5f)
            {
                Box("Net", new Vector3(x + side * d, y * 0.9f, 0), new Vector3(0.025f, 0.025f, 2 * w), net, root, false, false);
                Box("Net", new Vector3(x + side * d / 2, y, -w), new Vector3(d, 0.025f, 0.025f), net, root, false, false);
                Box("Net", new Vector3(x + side * d / 2, y, w), new Vector3(d, 0.025f, 0.025f), net, root, false, false);
            }
        }

        static Texture2D crowdTex;

        // One 8x8 px cell per fan: head over a shirt, on a dark seat. A tile is 32 x 16 fans = 16 m x 12 m.
        static Material Crowd(float width, float height)
        {
            if (!crowdTex)
            {
                const int w = 256, h = 128;
                crowdTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
                Color[] shirts = { new Color(0.8f, 0.1f, 0.12f), new Color(0.8f, 0.1f, 0.12f), Color.white, new Color(0.1f, 0.22f, 0.7f), new Color(0.1f, 0.22f, 0.7f), new Color(0.12f, 0.12f, 0.14f), new Color(0.9f, 0.8f, 0.2f) };
                Color[] skins = { new Color(0.36f, 0.22f, 0.14f), new Color(0.55f, 0.38f, 0.26f), new Color(0.85f, 0.66f, 0.52f) };
                var seat = new Color(0.1f, 0.11f, 0.14f);
                var px = new Color[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = seat;
                for (int cy = 0; cy < h / 8; cy++)
                for (int cx = 0; cx < w / 8; cx++)
                {
                    if (Random.value > 0.88f) continue; // empty seat
                    var shirt = shirts[Random.Range(0, shirts.Length)] * Random.Range(0.7f, 1f);
                    var skin = skins[Random.Range(0, skins.Length)];
                    int ox = cx * 8 + Random.Range(1, 3), oy = cy * 8;
                    for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++) px[(oy + y) * w + ox + x] = shirt;
                    for (int y = 5; y < 7; y++) for (int x = 1; x < 4; x++) px[(oy + y) * w + ox + x] = skin;
                }
                crowdTex.SetPixels(px);
                crowdTex.Apply(true);
                crowdTex.filterMode = FilterMode.Bilinear;
                crowdTex.anisoLevel = 4;
            }
            var m = new Material(baseMat) { mainTexture = crowdTex };
            m.SetFloat("_Glossiness", 0f);
            m.mainTextureScale = new Vector2(width / 16f, height / 12f);
            return m;
        }

        // A raked seating bowl: one sloped slab of crowd, a back wall and an optional roof.
        static void Stand(Transform root, Vector3 center, float length, float depth, float height, float yaw, bool roof)
        {
            var s = new GameObject("Stand").transform;
            s.SetParent(root);
            s.position = center;
            s.rotation = Quaternion.Euler(0, yaw, 0);
            float slope = Mathf.Sqrt(depth * depth + height * height);
            var slab = Box("Seats", new Vector3(0, height / 2, depth / 2), new Vector3(length, 0.6f, slope), Crowd(length, slope), s);
            slab.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(height, depth) * Mathf.Rad2Deg, 0, 0);
            var concrete = Mat(new Color(0.5f, 0.52f, 0.56f));
            Box("Front", new Vector3(0, 1f, -0.3f), new Vector3(length, 2f, 0.6f), concrete, s);
            Box("Back", new Vector3(0, height * 0.6f, depth + 0.5f), new Vector3(length, height * 1.2f, 1f), concrete, s);
            if (roof) Box("Roof", new Vector3(0, height * 1.3f, depth * 0.55f), new Vector3(length, 0.8f, depth * 1.0f), Mat(new Color(0.28f, 0.3f, 0.34f), 0.4f), s);
        }

        static void Stadium()
        {
            var root = new GameObject("Stadium").transform;
            var lamp = Glow(new Color(1f, 0.97f, 0.9f), 6f);
            var steel = Mat(new Color(0.35f, 0.37f, 0.4f), 0.5f);
            // Light banks along the roof edges of the three covered stands.
            for (float x = -55; x <= 55; x += 11) Box("Lamp", new Vector3(x, 29.5f, 40.5f), new Vector3(8f, 1.2f, 0.4f), lamp, root, false, false);
            foreach (var sx in new[] { -1f, 1f })
                for (float z = -30; z <= 30; z += 12) Box("Lamp", new Vector3(sx * 60.5f, 21.5f, z), new Vector3(0.4f, 1.2f, 8f), lamp, root, false, false);
            // Corner pylons.
            foreach (var cx in new[] { -1f, 1f })
                foreach (var cz in new[] { -1f, 1f })
                {
                    var bas = new Vector3(cx * 66f, 0, cz * 48f);
                    Box("Pylon", bas + Vector3.up * 19f, new Vector3(0.9f, 38f, 0.9f), steel, root);
                    var head = Box("PylonLamps", bas + Vector3.up * 38.5f, new Vector3(7f, 4f, 0.6f), lamp, root, false, false);
                    head.transform.rotation = Quaternion.LookRotation(-bas.normalized + Vector3.down * 0.6f);
                }
            // Fan flags on the stand fronts.
            Color[] flagCols = { new Color(0.8f, 0.1f, 0.12f), Color.white, new Color(0.1f, 0.22f, 0.7f), new Color(0.95f, 0.8f, 0.15f) };
            for (int i = 0; i < 14; i++)
            {
                var pos = new Vector3(Random.Range(-55f, 55f), Random.Range(5f, 14f), 40f + Random.Range(6f, 16f));
                var f = Box("Flag", pos, new Vector3(2.4f, 1.5f, 0.05f), Mat(flagCols[i % flagCols.Length], 0.1f), root, false, false);
                f.AddComponent<Wave>();
            }
            Stand(root, new Vector3(0, 0, 40), 132, 26, 22, 0, true);      // main stand, far side
            Stand(root, new Vector3(60, 0, 0), 84, 20, 16, 90, true);      // ends
            Stand(root, new Vector3(-60, 0, 0), 84, 20, 16, -90, true);
            Stand(root, new Vector3(0, 0, -40), 132, 20, 8, 180, false);   // near side, kept low under the camera

            // Ad boards in club colours.
            var a = Mat(new Color(0.05f, 0.35f, 0.85f), 0.5f);
            var b = Mat(new Color(0.95f, 0.95f, 0.95f), 0.5f);
            int k = 0;
            for (float x = -57; x < 57; x += 6, k++)
            {
                Box("Ad", new Vector3(x + 3, 0.5f, 38.5f), new Vector3(5.9f, 1f, 0.2f), k % 2 == 0 ? a : b, root);
                Box("Ad", new Vector3(x + 3, 0.5f, -38.5f), new Vector3(5.9f, 1f, 0.2f), k % 2 == 0 ? b : a, root);
            }
            for (float z = -36; z < 36; z += 6, k++)
            {
                if (Mathf.Abs(z + 3) < 5) continue; // keep the goal clear
                Box("Ad", new Vector3(57.5f, 0.5f, z + 3), new Vector3(0.2f, 1f, 5.9f), k % 2 == 0 ? a : b, root);
                Box("Ad", new Vector3(-57.5f, 0.5f, z + 3), new Vector3(0.2f, 1f, 5.9f), k % 2 == 0 ? b : a, root);
            }
        }
    }

    public class Wave : MonoBehaviour
    {
        float phase;
        Quaternion baseRot;
        void Start() { phase = Random.value * 10f; baseRot = transform.rotation; }
        void Update() => transform.rotation = baseRot * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3f + phase) * 25f);
    }

    // High TV-style side camera that tracks the ball.
    public class BroadcastCam : MonoBehaviour
    {
        public Transform target;
        Vector3 vel, look;

        void LateUpdate()
        {
            if (!target || (Director.I && Director.I.Busy)) return;
            var m = Match.I;
            if (m && m.penalty && m.penaltyTaker)
            {
                // Behind the taker, looking at goal.
                var tp = m.penaltyTaker.transform.position;
                int dir = m.penaltyTaker.team.dir;
                var want0 = tp + new Vector3(-dir * 7f, 2.6f, -1.5f);
                transform.position = Vector3.SmoothDamp(transform.position, want0, ref vel, 0.25f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(Match.HalfL * dir, 1f, 0) - transform.position), 1f - Mathf.Exp(-6f * Time.deltaTime));
                return;
            }
            var b = target.position;
            // Side-on TV angle, close enough to read the players.
            var want = new Vector3(Mathf.Clamp(b.x, -44f, 44f), 16f, Mathf.Clamp(b.z, -30f, 30f) * 0.6f - 34f);
            transform.position = Vector3.SmoothDamp(transform.position, want, ref vel, 0.35f);
            var lookT = new Vector3(b.x, 0f, b.z * 0.85f);
            look = Vector3.Lerp(look, lookT, 1f - Mathf.Exp(-4f * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(look - transform.position);
        }
    }

    // Shows the first error on screen so a failed start isn't just a black screen.
    // In CI, -smoketest lets the AI play for a while and then quits.
    public class Diagnostics : MonoBehaviour
    {
        string error;
        float quitAt = -1;
        GUIStyle style;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (error == null && (type == LogType.Exception || type == LogType.Error || type == LogType.Assert))
                    error = msg + "\n" + stack;
            };
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-smoketest") >= 0) quitAt = 60f;
            StartCoroutine(EndOfFrames());
        }

        System.Collections.IEnumerator EndOfFrames()
        {
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForEndOfFrame();
                Debug.Log($"PITCHSIDE end of frame {Time.frameCount}");
            }
        }

        void LateUpdate()
        {
            if (Time.frameCount <= 3) Debug.Log($"PITCHSIDE late {Time.frameCount}");
        }

        float nextBeat;

        void Update()
        {
            if (Time.frameCount <= 3 || Time.realtimeSinceStartup > nextBeat)
            {
                nextBeat = Time.realtimeSinceStartup + 5f;
                Debug.Log($"PITCHSIDE frame {Time.frameCount} t={Time.realtimeSinceStartup:0.0} dt={Time.unscaledDeltaTime:0.000}");
            }
            if (quitAt < 0 || Time.realtimeSinceStartup < quitAt) return;
            var m = Match.I;
            Debug.Log(m ? $"PITCHSIDE SMOKE minute={m.Minute:0} score={m.home.score}-{m.away.score} ball={m.ball.transform.position}" : "PITCHSIDE SMOKE no match");
            Application.Quit(error == null && m ? 0 : 1);
            quitAt = float.MaxValue;
        }

        void OnGUI()
        {
            if (error == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(18, Screen.height / 40), wordWrap = true, normal = { textColor = Color.white } };
            var r = new Rect(20, 20, Screen.width - 40, Screen.height / 2f);
            GUI.color = new Color(0.8f, 0.1f, 0.1f, 0.9f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 12, r.y + 12, r.width - 24, r.height - 24), "Error (screenshot this):\n" + error, style);
        }
    }
}
