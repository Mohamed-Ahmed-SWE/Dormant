using System.Collections.Generic;
using Dormant.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// Teaches the goal without any text: a small cold-blue light drifts a few metres ahead of the player toward the
    /// next thing that matters (the nearest item still lying in the world, then the campfire, then the exit).
    /// It waits for the player, dims when they get close, then moves on. Story scenes only (not the title or the arena).
    /// </summary>
    public class GuideWisp : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (s, _) => Spawn(s);
            Spawn(SceneManager.GetActiveScene());
        }

        static void Spawn(Scene s)
        {
            if (s.name == "Title" || s.name.StartsWith("TeamArena")) return;
            if (FindAnyObjectByType<GuideWisp>() != null) return;
            if (FindAnyObjectByType<PlayerInventory>() == null) return;
            new GameObject("GuideWisp").AddComponent<GuideWisp>();
        }

        Transform _player;
        Light _light;
        Transform _orb;
        readonly HashSet<Object> _reached = new HashSet<Object>();
        float _bob;

        void Start()
        {
            var inv = FindAnyObjectByType<PlayerInventory>();
            _player = inv != null ? inv.transform : null;
            _orb = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            Destroy(_orb.GetComponent<Collider>());
            _orb.SetParent(transform, false);
            _orb.localScale = Vector3.one * 0.09f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) _orb.GetComponent<Renderer>().material = new Material(shader) { color = new Color(0.75f, 0.86f, 1f) };
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(0.55f, 0.72f, 1f);
            _light.range = 6f;
            _light.intensity = 3f;
            if (_player != null) transform.position = _player.position + _player.forward * 2f + Vector3.up * 1.6f;
        }

        Component NextTarget()
        {
            Component best = null; float bd = float.MaxValue;
            foreach (var p in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
            {
                if (!p.isActiveAndEnabled || _reached.Contains(p)) continue;
                float d = (p.transform.position - _player.position).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            if (best != null) return best;
            foreach (var c in FindObjectsByType<Campfire>(FindObjectsSortMode.None))
                if (!_reached.Contains(c)) return c;
            foreach (var e in FindObjectsByType<SceneExit>(FindObjectsSortMode.None))
                if (!_reached.Contains(e)) return e;
            return null;
        }

        void Update()
        {
            if (_player == null) { Destroy(gameObject); return; }
            var target = NextTarget();
            _bob += Time.deltaTime;
            if (target == null) { _light.intensity = Mathf.MoveTowards(_light.intensity, 0f, Time.deltaTime); _orb.gameObject.SetActive(_light.intensity > 0.05f); return; }

            Vector3 goal = target.transform.position;
            float playerToGoal = Vector3.Distance(_player.position, goal);
            if (playerToGoal < 3f) { _reached.Add(target); return; }

            // stay 4-6 m ahead of the player on the way to the goal, and wait if the player falls behind
            Vector3 dir = (goal - _player.position); dir.y = 0f; dir.Normalize();
            // well ahead and off to the right of the way, so it never sits on the hero's own head or on what he is aiming at
            float lead = Mathf.Min(8f, playerToGoal - 1f);
            Vector3 aside = Vector3.Cross(Vector3.up, dir) * Mathf.Min(2.4f, lead * 0.4f);
            Vector3 want = _player.position + dir * lead + aside + Vector3.up * (1.9f + Mathf.Sin(_bob * 2f) * 0.15f);
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            float near = Vector3.Distance(transform.position, _player.position);
            _light.intensity = Mathf.Lerp(1.2f, 3.2f, Mathf.InverseLerp(2f, 6f, near)) * (0.85f + 0.15f * Mathf.Sin(_bob * 5f));
        }
    }
}
