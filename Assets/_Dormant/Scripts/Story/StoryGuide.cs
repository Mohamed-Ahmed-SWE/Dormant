using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// The Mark of Divinity's pull, made visible: a faint violet wisp that drifts a few metres ahead of the player along
    /// a route, waypoint by waypoint. Waypoints within reach are dropped as the player passes them.
    /// StoryGuide.Show(points...) / StoryGuide.Hide().
    /// </summary>
    public sealed class StoryGuide : MonoBehaviour
    {
        static StoryGuide _i;
        readonly List<Vector3> _pts = new List<Vector3>();
        Light _light; Transform _orb;
        Vector3 _vel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _i = null;

        public static void Show(params Vector3[] points)
        {
            var d = StoryDirector.Instance; if (d == null) return;
            if (_i == null)
            {
                var go = new GameObject("StoryGuide");
                _i = go.AddComponent<StoryGuide>();
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(go.transform, false); orb.transform.localScale = Vector3.one * 0.16f;
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.78f, 0.62f, 1f) };
                orb.GetComponent<Renderer>().sharedMaterial = m;
                _i._orb = orb.transform;
                _i._light = go.AddComponent<Light>(); _i._light.type = LightType.Point; _i._light.range = 5f; _i._light.intensity = 2.2f;
                _i._light.color = new Color(0.6f, 0.45f, 1f);
                go.AddComponent<Dormant.World.FireEmbers>();
                go.transform.position = d.Player.position + Vector3.up * 1.6f;
            }
            _i._pts.Clear();
            _i._pts.AddRange(points);
            _i.gameObject.SetActive(points.Length > 0);
        }

        public static void Hide() { if (_i != null) { _i._pts.Clear(); _i.gameObject.SetActive(false); } }

        void Update()
        {
            var d = StoryDirector.Instance;
            if (d == null || d.Player == null || _pts.Count == 0) { gameObject.SetActive(false); return; }
            Vector3 p = d.Player.position;
            while (_pts.Count > 1 && Flat(_pts[0] - p) < 5f) _pts.RemoveAt(0);
            // a point ~6 m ahead along the route
            Vector3 target = _pts[0];
            Vector3 dir = target - p; dir.y = 0f;
            Vector3 want = Flat(dir) > 6f ? p + dir.normalized * 6f : target;
            want = StoryStage.Ground(want) + Vector3.up * (1.4f + Mathf.Sin(Time.time * 2.1f) * 0.15f);
            transform.position = Vector3.SmoothDamp(transform.position, want, ref _vel, 0.45f);
            _light.intensity = 1.8f + Mathf.Sin(Time.time * 3.3f) * 0.4f;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
