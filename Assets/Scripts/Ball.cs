using UnityEngine;

namespace Pitchside
{
    public class Ball : MonoBehaviour
    {
        public const float Radius = 0.16f; // slightly oversized so it reads from the broadcast camera
        public Rigidbody rb;
        public Player owner, lastTouch;
        Player kicker;
        float kickerLockUntil, anyLockUntil;

        public static Ball Create()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Ball";
            g.transform.localScale = Vector3.one * Radius * 2;
            g.GetComponent<Renderer>().sharedMaterial = World.Mat(new Color(0.97f, 0.97f, 0.97f), 0.5f);
            g.GetComponent<Collider>().material = new PhysicMaterial { bounciness = 0.6f, dynamicFriction = 0.4f, staticFriction = 0.4f, bounceCombine = PhysicMaterialCombine.Maximum };
            var b = g.AddComponent<Ball>();
            b.rb = g.AddComponent<Rigidbody>();
            b.rb.mass = 0.43f;
            b.rb.drag = 0.3f;
            b.rb.angularDrag = 1.2f;
            b.rb.interpolation = RigidbodyInterpolation.Interpolate;
            b.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return b;
        }

        public bool CanTake(Player p) =>
            owner == null && Time.time >= anyLockUntil && (p != kicker || Time.time >= kickerLockUntil);

        public void Take(Player p)
        {
            owner = p;
            lastTouch = p;
            rb.isKinematic = true;
        }

        public void Kick(Vector3 velocity)
        {
            kicker = owner;
            if (owner) lastTouch = owner;
            owner = null;
            rb.isKinematic = false;
            rb.velocity = velocity;
            Sound.I?.Kick(velocity.magnitude / 28f);
            rb.angularVelocity = Vector3.Cross(Vector3.up, velocity) * 2f;
            kickerLockUntil = Time.time + 0.4f;
            anyLockUntil = Time.time + 0.08f;
        }

        // Off a keeper's gloves: he can't touch it again straight away.
        public void Deflect(Vector3 velocity, Player by)
        {
            rb.velocity = velocity;
            kicker = by;
            kickerLockUntil = Time.time + 0.7f;
        }

        public void Place(Vector3 pos)
        {
            owner = null;
            rb.isKinematic = true;
            transform.position = pos;
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        void LateUpdate()
        {
            if (!owner) return;
            var t = owner.transform;
            // Ball runs a little ahead at pace and is nudged with each touch.
            float spd = owner.velocity.magnitude;
            float ahead = 0.5f + spd * 0.07f + Mathf.Abs(Mathf.Sin(Time.time * 6f)) * Mathf.Clamp01(spd / 6f) * 0.25f;
            var target = t.position + t.forward * ahead + Vector3.up * Radius;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-25f * Time.deltaTime));
            transform.Rotate(t.right, owner.velocity.magnitude * Time.deltaTime / Radius * Mathf.Rad2Deg, Space.World);
        }
    }
}
