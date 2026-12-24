using UnityEngine;

namespace Pitchside
{
    // Every sound is synthesised at startup: no audio files.
    public class Sound : MonoBehaviour
    {
        public static Sound I;
        const int Rate = 22050;
        AudioSource crowd, fx;
        AudioClip kick, whistle, roar;
        float excite;

        public static bool On
        {
            get => PlayerPrefs.GetInt("sound", 1) == 1;
            set { PlayerPrefs.SetInt("sound", value ? 1 : 0); AudioListener.volume = value ? 1 : 0; }
        }

        void Awake()
        {
            I = this;
            AudioListener.volume = On ? 1 : 0;
            crowd = gameObject.AddComponent<AudioSource>();
            fx = gameObject.AddComponent<AudioSource>();
            kick = Clip("Kick", 0.14f, t => Mathf.Sin(2 * Mathf.PI * (150f - 500f * t) * t) * Mathf.Exp(-28f * t));
            whistle = Clip("Whistle", 0.55f, t => Mathf.Sin(2 * Mathf.PI * 2350f * t + 5f * Mathf.Sin(2 * Mathf.PI * 32f * t)) * 0.35f * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.55f - t) * 20f));
            roar = Noise("Roar", 3.6f, false);
            crowd.clip = Noise("Crowd", 6f, true);
            crowd.loop = true;
            crowd.volume = 0.12f;
            crowd.Play();
        }

        static AudioClip Clip(string name, float seconds, System.Func<float, float> wave)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = wave(i / (float)Rate);
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // Band-limited noise with a slow swell sounds like a full stand.
        static AudioClip Noise(string name, float seconds, bool loop)
        {
            int n = (int)(seconds * Rate), fade = loop ? Rate / 2 : 0;
            var d = new float[n + fade];
            float lo = 0, hi = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lo += (Random.value * 2 - 1 - lo) * 0.16f;
                hi += (lo - hi) * 0.03f;
                float env = loop ? 0.8f + 0.2f * Mathf.Sin(t * 2 * Mathf.PI / seconds * 2) : Mathf.Clamp01(t * 5f) * Mathf.Clamp01((seconds - t) / 2.2f);
                d[i] = (lo - hi) * 1.7f * env;
            }
            for (int i = 0; i < fade; i++) d[i] = Mathf.Lerp(d[n + i], d[i], i / (float)fade); // seamless loop
            var c = AudioClip.Create(name, n, 1, Rate, false);
            System.Array.Resize(ref d, n);
            c.SetData(d, 0);
            return c;
        }

        public void Kick(float power) => fx.PlayOneShot(kick, Mathf.Clamp(power, 0.25f, 1f));
        public void Whistle() => fx.PlayOneShot(whistle, 0.5f);
        public void Roar(float v) { fx.PlayOneShot(roar, v); excite = 1; }

        void Update()
        {
            // The crowd lifts as the ball nears either goal.
            var m = Match.I;
            float near = m && m.live ? Mathf.InverseLerp(18f, 48f, Mathf.Abs(m.ball.transform.position.x)) : 0;
            excite = Mathf.MoveTowards(excite, near * 0.6f, Time.unscaledDeltaTime * 0.4f);
            crowd.volume = Mathf.Lerp(m && m.live ? 0.2f : 0.08f, 0.6f, excite);
        }
    }
}
