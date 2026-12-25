using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Builds the story's grey-box set pieces at runtime (the map belongs to a teammate): the stone platform where the
    /// caravan camps, its bonfire, the Bloodbane bushes along the road. Everything is tracked by the director, so dying
    /// or jumping rebuilds it cleanly.
    /// </summary>
    public static class StoryStage
    {
        static StoryDirector D => StoryDirector.Instance;

        // ------------------------------------------------------------------ the stone platform
        public struct PlatformInfo
        {
            public Vector3 centre;      // on the road, at the platform
            public Vector3 along;       // the road's direction (uphill)
            public Vector3 outward;     // toward the drop
            public Vector3 fire;        // bonfire spot
            public Vector3 wagonSpot;   // where the wagon stands, its back to the drop
            public Vector3 edge;        // the lip of the drop, in front of the wagon
            public float top;           // the platform's walking height
        }

        static GameObject _platform;
        static PlatformInfo _info;

        public static PlatformInfo Platform(MarchLine m)
        {
            if (_platform != null) return _info;
            Vector3 c = StoryPoints.Pos("Platform");
            Vector3 along, outward; Vector3? wagonOnRoad = null;
            if (m != null)
            {
                float s = NearestS(m, c);
                along = m.TangentAt(s); outward = m.OutwardAt(s);
                wagonOnRoad = m.At(s + 9.5f, 0.2f);          // the wagon stops ON the road beyond the fire, not out over the drop
            }
            else
            {
                Vector3 inward = c - new Vector3(0f, c.y, 110f); inward.y = 0f;
                outward = inward.normalized; along = Vector3.Cross(outward, Vector3.up);
            }
            float top = Ground(c).y + 0.02f;
            _platform = new GameObject("StonePlatform");
            D.Track(_platform);
            var mat = RockMaterial();
            // no artificial slab: the new map has a real pull-out here, the camp stands on the natural ground
            // The Citadel already has a retaining wall along the road.
            _info = new PlatformInfo
            {
                centre = new Vector3(c.x, top, c.z), along = along, outward = outward, top = top,
                fire = new Vector3(c.x, top, c.z) + outward * 2.5f - along * 2f,
                wagonSpot = wagonOnRoad ?? (new Vector3(c.x, top, c.z) + along * 8.5f + outward * 6.5f),
                edge = new Vector3(c.x, top, c.z) + along * 8.5f + outward * 10.6f,
            };
            return _info;
        }

        public static bool HasPlatform => _platform != null;

        static float NearestS(MarchLine m, Vector3 p)
        {
            float best = 0f, bd = float.MaxValue;
            for (float s = 0f; s <= m.Length; s += 1f)
            {
                float d = (m.At(s) - p).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        static void Slab(Transform parent, Vector3 centre, Vector3 along, Vector3 outward, Vector3 size, Material mat)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "Shelf"; s.transform.SetParent(parent, false);
            s.transform.position = centre;
            s.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            s.transform.localScale = new Vector3(size.x, size.y, size.z);
            // LookRotation(along): local X = right of along. Make local X point outward.
            if (Vector3.Dot(s.transform.right, outward) < 0f) s.transform.rotation = Quaternion.LookRotation(-along, Vector3.up);
            s.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material _rock;
        /// <summary>A material the loaded map already uses, by name (so set pieces are made of the same stone as the place).</summary>
        public static Material SceneMaterial(string name)
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) foreach (var m in r.sharedMaterials) if (m != null && m.name == name) return m;
            return null;
        }

        public static Material RockMaterial()
        {
            if (_rock != null) return _rock;
            _rock = SceneMaterial("FC_FrozenRock"); if (_rock != null) return _rock;
            var face = GameObject.Find("Level_WinterMountain/SummitCave/rock_face_01");
            var r = face != null ? face.GetComponentInChildren<Renderer>() : null;
            if (r != null && r.sharedMaterial != null) { _rock = r.sharedMaterial; return _rock; }
            _rock = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.22f, 0.22f, 0.24f) };
            return _rock;
        }

        // ------------------------------------------------------------------ the bonfire
        public static Dormant.World.Campfire Bonfire(Vector3 pos, string id, string name)
        {
            var src = Resources.Load<GameObject>("Story/CaravanFire") ?? GameObject.Find("Level_WinterMountain/Camp_Caravan/Campfire");
            GameObject go;
            if (src != null) go = Object.Instantiate(src);
            else { go = new GameObject("Bonfire"); go.AddComponent<Dormant.World.Campfire>(); }
            go.name = "StoryBonfire";
            go.transform.position = Ground(pos);
            D.Track(go);
            var cf = go.GetComponent<Dormant.World.Campfire>();
            if (cf != null) cf.Configure(id, name);
            var light = new GameObject("BonfireLight").AddComponent<Light>();
            light.transform.SetParent(go.transform, false); light.transform.localPosition = Vector3.up * 1.4f;
            light.type = LightType.Point; light.range = 16f; light.intensity = 3.2f; light.color = new Color(1f, 0.55f, 0.25f);
            light.gameObject.AddComponent<Dormant.World.LightFlicker>();
            return cf;
        }

        // ------------------------------------------------------------------ Bloodbane
        public static List<GameObject> Bloodbane(MarchLine m, float from, float to, int count)
        {
            var list = new List<GameObject>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = new Color(0.7f, 0.02f, 0.04f);
            mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(0.5f, 0.02f, 0.03f));
            var leaf = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.12f, 0.07f) };
            for (int i = 0; i < count; i++)
            {
                float s = Mathf.Lerp(from, to, (i + 0.5f) / count) + Random.Range(-2f, 2f);
                Vector3 p = m.At(s, 1.75f + Random.Range(-0.15f, 0.25f));
                var bush = new GameObject("Bloodbane");
                bush.transform.position = p;
                D.Track(bush);
                bush.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                if (_thorn == null) _thorn = ThornMesh();
                var b = new GameObject("Thorns"); b.transform.SetParent(bush.transform, false);
                b.AddComponent<MeshFilter>().sharedMesh = _thorn; b.AddComponent<MeshRenderer>().sharedMaterial = leaf;
                for (int k = 0; k < 9; k++)
                {
                    var berry = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(berry.GetComponent<Collider>());
                    berry.name = "Berry";
                    berry.transform.SetParent(bush.transform, false);
                    berry.transform.localScale = Vector3.one * Random.Range(0.025f, 0.04f);
                    float a = k * 2.4f, h = 0.12f + 0.025f * k;
                    berry.transform.localPosition = new Vector3(Mathf.Cos(a) * (0.26f - h * 0.35f), h, Mathf.Sin(a) * (0.26f - h * 0.35f));
                    berry.GetComponent<Renderer>().sharedMaterial = mat;
                }
                list.Add(bush);
            }
            return list;
        }

        static Mesh _thorn;
        /// <summary>A low winter thorn bush: thin bent twigs with small leaves, two-sided.</summary>
        static Mesh ThornMesh()
        {
            var v = new List<Vector3>(); var t = new List<int>(); var r = new System.Random(7);
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            void Quad(Vector3 a, Vector3 b, Vector3 side, float wa, float wb)
            {
                int n = v.Count; v.Add(a - side * wa); v.Add(a + side * wa); v.Add(b + side * wb); v.Add(b - side * wb);
                v.Add(a - side * wa); v.Add(a + side * wa); v.Add(b + side * wb); v.Add(b - side * wb);
                t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3, n + 4, n + 6, n + 5, n + 4, n + 7, n + 6 });
            }
            for (int i = 0; i < 26; i++)
            {
                float a = R(0f, 6.283f), len = R(0.22f, 0.46f), lean = R(0.35f, 1.1f);
                Vector3 dir = new Vector3(Mathf.Cos(a) * lean, 1f, Mathf.Sin(a) * lean).normalized, side = Vector3.Cross(dir, Vector3.up).normalized, p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.04f;
                for (int s = 0; s < 4; s++)
                {
                    Vector3 q = p + dir * (len / 4f); Quad(p, q, side, 0.007f - s * 0.0015f, 0.0055f - s * 0.0015f); Quad(p, q, Vector3.Cross(side, dir), 0.007f - s * 0.0015f, 0.0055f - s * 0.0015f);
                    if (s > 0) for (int l = 0; l < 2; l++) { var o = new Vector3(R(-1f, 1f), R(-0.2f, 0.8f), R(-1f, 1f)).normalized; Quad(q, q + o * R(0.04f, 0.07f), Vector3.Cross(o, Vector3.up).normalized, 0.014f, 0.002f); }
                    p = q; dir = (dir + new Vector3(R(-0.3f, 0.3f), -0.12f, R(-0.3f, 0.3f))).normalized;
                }
            }
            var m = new Mesh { name = "Thorns" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>
        /// The ground under a point (searching from 4 m above it), ignoring characters - actors, larvae, the King and the
        /// player - so nothing ever stands on its own collider and climbs into the sky.
        /// </summary>
        public static Vector3 Ground(Vector3 p)
        {
            Vector3 from = p + Vector3.up * 4f;
            float best = float.MaxValue; Vector3 g = p; bool hit = false;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsCharacter(h.collider)) continue;
                if (h.distance < best) { best = h.distance; g = h.point; hit = true; }
            }
            if (hit) return g;
            // nothing under (inside a rock, over a gap): the highest ground from above, never the point itself + 4
            float top = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 400f, p.z), Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsCharacter(h.collider)) continue;
                if (h.point.y > top) top = h.point.y;
            }
            return top > float.MinValue ? new Vector3(p.x, top, p.z) : p;
        }

        static bool IsCharacter(Collider c)
        {
            if (c is CharacterController) return true;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true;
            return c.GetComponentInParent<StoryActor>() != null || c.GetComponentInParent<StoryKing>() != null || c.GetComponentInParent<Dormant.Player.PlayerCombat>() != null;
        }

        /// <summary>Walks an actor (no physics) to a point, then faces a direction.</summary>
        public static IEnumerator Walk(StoryActor a, Vector3 to, float speed = 1.3f, Vector3? faceAfter = null)
        {
            if (a == null) yield break;
            to = Ground(to);
            while (a != null && !a.Dead)
            {
                Vector3 d = to - a.transform.position; d.y = 0f;
                if (d.magnitude < 0.08f) break;
                Vector3 step = d.normalized * Mathf.Min(d.magnitude, speed * Time.deltaTime);
                Vector3 np = a.transform.position + step;
                np.y = Ground(np).y;
                a.transform.position = np;
                a.transform.rotation = Quaternion.RotateTowards(a.transform.rotation, Quaternion.LookRotation(d.normalized), 360f * Time.deltaTime);
                yield return null;
            }
            if (a != null && !a.Dead && faceAfter.HasValue)
            {
                Vector3 f = faceAfter.Value; f.y = 0f;
                for (float t = 0f; t < 0.6f && f.sqrMagnitude > 1e-4f && a != null && !a.Dead; t += Time.deltaTime)
                {
                    a.transform.rotation = Quaternion.RotateTowards(a.transform.rotation, Quaternion.LookRotation(f), 300f * Time.deltaTime);
                    yield return null;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _platform = null; _rock = null; }
    }
}
