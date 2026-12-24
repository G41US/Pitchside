using System;
using System.Collections;
using UnityEngine;

namespace Pitchside
{
    // TV director: menu orbit, stadium flyover, line-up walkout and goal close-ups.
    // While a shot runs, BroadcastCam stands aside.
    public class Director : MonoBehaviour
    {
        public static Director I;
        public bool Busy { get; private set; }
        Coroutine running;

        void Awake() => I = this;

        void Run(IEnumerator e)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Wrap(e));
        }

        IEnumerator Wrap(IEnumerator e)
        {
            Busy = true;
            yield return e;
            Busy = false;
            running = null;
        }

        public void MenuOrbit() => Run(Orbit());

        // Hands the camera straight back to the match.
        public void Cut()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            Busy = false;
        }

        IEnumerator Orbit()
        {
            while (true)
            {
                float a = Time.unscaledTime * 0.07f;
                transform.position = new Vector3(Mathf.Sin(a) * 92f, 34f, -Mathf.Cos(a) * 92f);
                transform.LookAt(new Vector3(0, 2f, 0));
                yield return null;
            }
        }

        static bool Tapped(float since) => Time.unscaledTime - since > 0.6f && Input.GetMouseButtonDown(0);

        public void Intro(Action done) => Run(IntroSeq(done));

        IEnumerator IntroSeq(Action done)
        {
            var m = Match.I;
            float start = Time.unscaledTime;
            m.Banner("PITCHSIDE ARENA", 2.5f);
            float a0 = Time.unscaledTime * 0.07f;
            for (float t = 0; t < 5f; t += Time.deltaTime)
            {
                if (Tapped(start)) { done(); yield break; }
                float k = Mathf.SmoothStep(0, 1, t / 5f);
                if (t > 2.5f && string.IsNullOrEmpty(m.banner)) m.Banner($"{m.home.name}  vs  {m.away.name}", 2.5f);
                float a = a0 + k * 1.4f;
                float rad = Mathf.Lerp(95f, 60f, k);
                transform.position = new Vector3(Mathf.Sin(a) * rad, Mathf.Lerp(34f, 14f, k), -Mathf.Cos(a) * rad);
                transform.LookAt(new Vector3(0, 1.5f, 0));
                yield return null;
            }
            m.Banner("STARTING LINE-UPS", 2.5f);
            for (float t = 0; t < 5.5f; t += Time.deltaTime)
            {
                if (Tapped(start)) { done(); yield break; }
                float k = Mathf.SmoothStep(0, 1, t / 5.5f);
                float x = Mathf.Lerp(-16f, 16f, k);
                transform.position = new Vector3(x, 1.9f, -9.5f);
                transform.LookAt(new Vector3(x * 0.9f, 1.3f, -2f));
                yield return null;
            }
            m.Banner("KICK OFF", 1.2f);
            done();
        }

        public void Celebrate(Player p)
        {
            if (p) Run(CelebrateSeq(p));
        }

        IEnumerator CelebrateSeq(Player p)
        {
            for (float t = 0; t < 3.3f; t += Time.deltaTime)
            {
                float a = t * 0.6f;
                var c = p.transform.position + Vector3.up * 1.3f;
                transform.position = c + new Vector3(Mathf.Sin(a) * 4.5f, 0.6f, -Mathf.Cos(a) * 4.5f);
                transform.LookAt(c);
                yield return null;
            }
        }
    }
}
