using System.Collections.Generic;
using UnityEngine;

namespace Pitchside
{
    // Dresses the shared body: kit in the club's colours, a number, and a face, skin and hair picked from the player's name.
    public static class Look
    {
        // The shirt mesh spans this box in metres (see Tools/footballer.py); front is the left half of the texture, back the right.
        const float X0 = -0.4f, X1 = 0.4f, Y0 = 0.74f, Y1 = 1.6f;
        const int W = 1024, H = 512;

        static readonly Color[] Skins =
        {
            new Color(0.4f, 0.26f, 0.19f), new Color(0.48f, 0.32f, 0.23f), new Color(0.56f, 0.38f, 0.28f), new Color(0.64f, 0.45f, 0.33f),
            new Color(0.86f, 0.67f, 0.54f), new Color(0.94f, 0.76f, 0.64f)
        };
        static readonly string[] Styles = { "Hair_Buzz", "Hair_Short", "Hair_Afro", "Hair_Swept", "Hair_Mohawk", "", "Hair_Short", "Hair_Buzz" };
        static readonly Dictionary<string, Color32[]> bases = new Dictionary<string, Color32[]>();
        static Texture2D[] skins;
        static Texture2D eye, digits;
        static Color32[] ink;

        public static void Apply(GameObject body, Team team, bool keeper, int number, string name)
        {
            if (skins == null)
            {
                skins = new[] { Resources.Load<Texture2D>("People/Skin0"), Resources.Load<Texture2D>("People/Skin1"), Resources.Load<Texture2D>("People/Skin2") };
                eye = Resources.Load<Texture2D>("People/Eye");
                digits = Resources.Load<Texture2D>("People/Digits");
                if (digits) ink = digits.GetPixels32();
            }
            int seed = 17;
            foreach (char c in name) seed = seed * 31 + c;
            var r = new System.Random(seed);
            int tone = r.Next(Skins.Length);
            // Face shapes 0-2 suit the darker tones, 3-5 the lighter; each man leans a little towards a second one.
            int face = tone < 4 ? r.Next(3) : 3 + r.Next(3), second = tone < 4 ? r.Next(3) : 3 + r.Next(3);
            float lean = (float)r.NextDouble() * 0.4f;
            string style = Styles[tone >= 4 && r.Next(3) > 0 ? (r.Next(2) == 0 ? 1 : 3) : r.Next(Styles.Length)];
            if (tone >= 4 && style == "Hair_Afro") style = "Hair_Short";
            int beard = r.Next(3);
            var hair = tone >= 4 && r.Next(3) == 0 ? new Color(0.34f, 0.21f, 0.11f) : new Color(0.055f, 0.042f, 0.036f);
            var shirt = keeper ? team.keeperColor : team.shirt;

            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool isHair = smr.name.StartsWith("Hair_");
                smr.gameObject.SetActive(!isHair || smr.name == style);
                if (!smr.gameObject.activeSelf) continue;
                for (int i = 0; i < smr.sharedMesh.blendShapeCount; i++)
                    smr.SetBlendShapeWeight(i, i == face ? 100 * (face == second ? 1 : 1 - lean) : i == second ? 100 * lean : 0);
                var old = smr.sharedMaterials;
                var mats = new Material[old.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = old[i] ? old[i].name : "";
                    Material m;
                    if (n.StartsWith("Skin")) m = Paint(Skins[tone], 0.32f, skins[beard]);
                    else if (n.StartsWith("Eyes")) m = Paint(Color.white, 0.8f, eye);
                    else if (n.StartsWith("Shirt")) m = Paint(Color.white, 0.12f, Shirt(team, keeper, shirt, number));
                    else if (n.StartsWith("Shorts")) m = Paint(keeper ? shirt * 0.6f : team.shorts, 0.12f, null);
                    else if (n.StartsWith("Socks")) m = Paint(keeper ? shirt : team.socks, 0.08f, null);
                    else if (n.StartsWith("Boots")) m = Paint(seed % 3 == 0 ? new Color(0.92f, 0.92f, 0.9f) : seed % 3 == 1 ? new Color(0.95f, 0.38f, 0.1f) : new Color(0.06f, 0.06f, 0.07f), 0.5f, null);
                    else m = Paint(hair, 0.18f, null);
                    if (Application.isPlaying && old[i] && old[i].name.EndsWith("(Dressed)")) { if (n.StartsWith("Shirt")) Object.Destroy(old[i].mainTexture); Object.Destroy(old[i]); }
                    m.name = n.Split(' ')[0] + " (Dressed)";
                    mats[i] = m;
                }
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = false;
            }
        }

        static Material Paint(Color c, float smooth, Texture tex)
        {
            c.a = 1;
            var m = new Material(World.Mat(Color.white, 0.1f)) { color = c, mainTexture = tex };
            m.SetFloat("_Glossiness", smooth);
            return m;
        }

        static float Bright(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        static Texture2D Shirt(Team t, bool keeper, Color main, int number)
        {
            string key = t.code + main + t.style;
            var trim = Mathf.Abs(Bright(t.shorts) - Bright(main)) > 0.2f ? t.shorts : Bright(main) > 0.5f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
            if (keeper) trim = Color.Lerp(main, Color.black, 0.6f);
            if (!bases.TryGetValue(key, out var px)) bases[key] = px = Cloth(main, trim, keeper || number == 0 ? 0 : t.style);
            var own = (Color32[])px.Clone();
            if (number > 0 && ink != null)
            {
                var on = keeper || t.style == 0 || t.style == 3 ? main : Color.Lerp(main, trim, 0.4f);
                Color nc = Bright(on) > 0.5f ? new Color(0.06f, 0.06f, 0.09f) : Color.white;
                Stamp(own, number, 0.75f, 1.235f, 0.25f, nc, Bright(nc) > 0.5f ? new Color(0.06f, 0.06f, 0.09f) : Color.white);
                Stamp(own, number, 0.25f - 0.055f, 1.36f, 0.075f, nc, Bright(nc) > 0.5f ? new Color(0.06f, 0.06f, 0.09f) : Color.white);
            }
            var tex = new Texture2D(W, H, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels32(own);
            tex.Apply(true, true);
            return tex;
        }

        // Pattern, trim and soft folds.
        static Color32[] Cloth(Color main, Color trim, int style)
        {
            var px = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                bool back = i >= W / 2;
                float x = Mathf.Lerp(X0, X1, (i % (W / 2) + 0.5f) / (W / 2)), y = Mathf.Lerp(Y0, Y1, (j + 0.5f) / H);
                float ax = Mathf.Abs(x);
                bool body = ax < 0.24f;
                bool second = style == 1 ? body && Mathf.Repeat(x + 0.0325f, 0.13f) > 0.065f
                    : style == 2 ? body && Mathf.Repeat(y, 0.17f) > 0.085f
                    : style == 3 ? !back && Mathf.Abs(x + (y - 1.2f) * 0.75f) < 0.05f
                    : style == 4 && (back ? x < 0 : x > 0);
                var c = second ? trim : main;
                if (ax > 0.36f) c = trim;                                  // cuffs
                float fold = Mathf.PerlinNoise(x * 9f + (back ? 40 : 0), y * 3.2f) * 0.6f + Mathf.PerlinNoise(x * 26f + y * 9f, y * 7f + 9f) * 0.4f;
                float low = Mathf.InverseLerp(1.35f, 0.85f, y);
                float shade = 1f + (fold - 0.5f) * Mathf.Lerp(0.12f, 0.34f, low);
                shade *= 1f - 0.16f * Mathf.Exp(-Mathf.Pow((ax - 0.2f) / 0.035f, 2)) * Mathf.InverseLerp(1.42f, 1.25f, y); // under the arms
                c *= shade;
                c.a = 1;
                px[j * W + i] = c;
            }
            return px;
        }

        // Digits.png holds 0-9 side by side: red is the figure, green the outline round it.
        static void Stamp(Color32[] px, int number, float u, float metresY, float tall, Color fill, Color edge)
        {
            string s = number.ToString();
            int cw = digits.width / 10, ch = digits.height;
            float ppy = H / (Y1 - Y0), ppx = W / 2 / (X1 - X0);
            int dh = Mathf.RoundToInt(tall * ppy), dw = Mathf.RoundToInt(tall * cw / ch * ppx);
            int x0 = Mathf.RoundToInt(u * W) - dw * s.Length / 2, y0 = Mathf.RoundToInt((metresY - Y0) * ppy) - dh / 2;
            for (int k = 0; k < s.Length; k++)
            for (int j = 0; j < dh; j++)
            for (int i = 0; i < dw; i++)
            {
                var d = ink[(int)((j + 0.5f) / dh * ch) * digits.width + (s[k] - '0') * cw + (int)((i + 0.5f) / dw * cw)];
                int at = (y0 + j) * W + x0 + k * dw + i;
                Color c = px[at];
                c = Color.Lerp(c, edge, d.g / 255f);
                px[at] = Color.Lerp(c, fill, d.r / 255f);
            }
        }
    }
}
