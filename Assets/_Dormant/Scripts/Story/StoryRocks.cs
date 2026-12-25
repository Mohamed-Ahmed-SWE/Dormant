using System.Collections;
using System.Collections.Generic;
using Dormant.Audio;
using Dormant.World;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>Real boulders: they come off the slope above, roll over the actual ground throwing snow, and go over the edge or come to rest.</summary>
    public static class StoryRocks
    {
        static StoryDirector D => StoryDirector.Instance;
        static GameObject _prefab; static Material _stone;

        static Transform Boulder(Vector3 at, float size)
        {
            if (_prefab == null) _prefab = Resources.Load<GameObject>("Story/Boulder");
            GameObject g;
            if (_prefab != null) g = Object.Instantiate(_prefab, at, Random.rotation);
            else { g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial(); g.transform.position = at; }
            if (_prefab != null)
            {   // the desert rock of the scan turned into the dark, frosted stone of this mountain
                if (_stone == null)
                {
                    _stone = StoryStage.RockMaterial();
                }
                foreach (var r in g.GetComponentsInChildren<Renderer>()) { var m = new Material[r.sharedMaterials.Length]; for (int i = 0; i < m.Length; i++) m[i] = _stone; r.sharedMaterials = m; }
            }
            g.name = "Boulder"; g.transform.localScale = Vector3.one * size; D.Track(g); return g.transform;
        }

        /// <summary>A burst of snow and dust.</summary>
        public static void Puff(Vector3 at, float size, int count)
        {
            var g = new GameObject("SnowPuff"); g.transform.position = at; g.SetActive(false); var ps = g.AddComponent<ParticleSystem>();
            var m = ps.main; m.loop = false; m.duration = 0.2f; m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.7f); m.startSpeed = new ParticleSystem.MinMaxCurve(size, size * 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 1.5f); m.startColor = new Color(0.80f, 0.86f, 0.95f, 0.30f); m.gravityModifier = 0.25f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var s = ps.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = size * 0.4f; g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var c = ps.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }); c.color = gr;
            g.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterials.Soft(false); g.SetActive(true);
        }

        /// <summary>
        /// Rolls from <paramref name="uphill"/> metres above <paramref name="at"/>, through it, and on past it. <paramref name="onPass"/> fires once as it reaches the point.
        /// Off the edge of the road it falls for real; on flat ground it slows down and stays.
        /// </summary>
        public static IEnumerator Roll(Vector3 at, Vector3 outward, float uphill, float size, float speed, bool over, System.Action<Vector3> onPass)
        {
            outward.y = 0f; outward.Normalize();
            Vector3 p = at - outward * uphill; float r = size * 0.42f, vy = 0f, puff = 0f, v = speed * 0.55f, along = -uphill; bool passed = false;
            p.y = StoryStage.Ground(new Vector3(p.x, at.y + uphill * 0.9f, p.z)).y + r;
            var b = Boulder(p, size); Vector3 axis = Vector3.Cross(Vector3.up, outward);
            Puff(p, size, 14);
            for (float t = 0f; t < 9f && b != null; t += Time.deltaTime)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                v = passed && !over ? Mathf.MoveTowards(v, 0f, speed * 0.9f * dt) : Mathf.MoveTowards(v, speed, speed * 0.8f * dt);
                p += outward * (v * dt); along += v * dt; vy -= 19f * dt; p.y += vy * dt;
                float g = StoryStage.Ground(p).y + r;
                if (p.y <= g)
                {
                    if (vy < -5f)
                    {
                        CameraShake.Shake(Mathf.Clamp(0.05f * size, 0.04f, 0.2f), 0.2f); Puff(p - Vector3.up * r, size * 0.8f, 10); GameAudio.PlayAt("BodyFall", p, 0.9f, 60f, 0.7f);
                        vy = Mathf.Min(3.4f, -vy * 0.28f);
                    }
                    else vy = 0f;
                    p.y = g;
                    if (Time.time > puff) { puff = Time.time + 0.12f; Puff(p - Vector3.up * r, size * 0.45f, 4); }
                }
                b.position = p; b.Rotate(axis, v / Mathf.Max(0.2f, r) * Mathf.Rad2Deg * dt, Space.World);
                if (!passed && along >= -0.4f) { passed = true; onPass?.Invoke(p); }
                if (passed && !over && v < 0.05f) yield break;                       // it stays where it stopped
                if (p.y < at.y - 45f) break;
                yield return null;
            }
            if (b != null) Object.Destroy(b.gameObject);
        }
    }

    /// <summary>A limp human body driven by physics: a man swept off the road falls and tumbles instead of sliding through the air in a pose.</summary>
    public static class StoryRagdoll
    {
        public static void Make(StoryActor a, Vector3 velocity)
        {
            if (a == null || a.Anim == null || !a.Anim.isHuman) return;
            var an = a.Anim; a.Die(); an.Update(0f);
            foreach (var c in a.GetComponentsInChildren<Collider>()) c.enabled = false;
            var bodies = new Dictionary<HumanBodyBones, Rigidbody>();
            void Part(HumanBodyBones bone, HumanBodyBones end, HumanBodyBones parent, float radius, float mass, float swing)
            {
                var t = an.GetBoneTransform(bone); if (t == null) return; var e = an.GetBoneTransform(end);
                var rb = t.gameObject.AddComponent<Rigidbody>(); rb.mass = mass; rb.linearDamping = 0.05f; rb.angularDamping = 0.6f; rb.interpolation = RigidbodyInterpolation.Interpolate; t.gameObject.layer = 2;
                float k = 1f / Mathf.Max(0.0001f, t.lossyScale.x);
                if (e != null && e != t)
                {
                    Vector3 local = t.InverseTransformPoint(e.position); var cap = t.gameObject.AddComponent<CapsuleCollider>(); int ax = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                    cap.direction = ax; cap.center = local * 0.5f; cap.height = local.magnitude; cap.radius = radius * k;
                }
                else { var s = t.gameObject.AddComponent<SphereCollider>(); s.radius = radius * k; s.center = t.InverseTransformPoint(t.position + Vector3.up * radius * 0.8f); }
                if (bodies.TryGetValue(parent, out var pb) && bone != parent)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>(); j.connectedBody = pb; j.enablePreprocessing = false; j.enableProjection = true;
                    j.lowTwistLimit = new SoftJointLimit { limit = -25f }; j.highTwistLimit = new SoftJointLimit { limit = 25f }; j.swing1Limit = new SoftJointLimit { limit = swing }; j.swing2Limit = new SoftJointLimit { limit = swing * 0.6f };
                }
                bodies[bone] = rb;
            }
            // colliders sit inside the skin
            Part(HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Hips, 0.15f, 14f, 0f);
            Part(HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Hips, 0.15f, 14f, 25f);
            Part(HumanBodyBones.Head, HumanBodyBones.Head, HumanBodyBones.Chest, 0.11f, 5f, 35f);
            foreach (var l in new[] { true, false })
            {
                Part(l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, HumanBodyBones.Hips, 0.08f, 8f, 55f);
                Part(l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, 0.06f, 5f, 45f);
                Part(l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, HumanBodyBones.Chest, 0.05f, 3f, 70f);
                Part(l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, 0.045f, 2f, 50f);
            }
            an.enabled = false;
            var settle = a.GetComponent<Dormant.Enemies.CorpseSettle>(); if (settle != null) Object.Destroy(settle);
            if (a.Hands != null) a.Hands.enabled = false;
            a.gameObject.AddComponent<RagdollRest>().Init(new List<Rigidbody>(bodies.Values));
            foreach (var rb in bodies.Values) { rb.linearVelocity = velocity * Random.Range(0.85f, 1.15f); rb.angularVelocity = Random.insideUnitSphere * 5f; }
            foreach (var s in a.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
        }
    }

    /// <summary>Brings a thrown body to rest: it loses speed once it lies on something, then it is fixed there for good.</summary>
    public sealed class RagdollRest : MonoBehaviour
    {
        List<Rigidbody> _parts; float _t, _still;
        public void Init(List<Rigidbody> parts)
        {
            _parts = parts;
            foreach (var p in parts) { p.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; p.maxDepenetrationVelocity = 2f; }
        }

        void FixedUpdate()
        {
            _t += Time.fixedDeltaTime; if (_t < 0.9f) return;
            float v = 0f; foreach (var p in _parts) v += p.linearVelocity.magnitude; v /= Mathf.Max(1, _parts.Count);
            bool falling = Mathf.Abs(_parts[0].linearVelocity.y) > 4f;
            foreach (var p in _parts) { p.linearDamping = falling ? 0.05f : 2.5f; p.angularDamping = falling ? 0.6f : 5f; }
            _still = v < 0.35f ? _still + Time.fixedDeltaTime : 0f;
            if (_still < 0.4f && _t < 12f) return;
            // from here on it is part of the ground; the root follows, so the story can still find and carry the body
            Vector3 hips = _parts[0].position, root = new Vector3(hips.x, StoryStage.Ground(hips).y, hips.z), move = root - transform.position;
            foreach (var j in GetComponentsInChildren<CharacterJoint>()) Destroy(j);
            foreach (var p in _parts) { p.interpolation = RigidbodyInterpolation.None; p.isKinematic = true; var c = p.GetComponent<Collider>(); if (c != null) c.enabled = false; }
            transform.position = root; foreach (Transform child in transform) child.position -= move;
            enabled = false;
        }
    }
}
