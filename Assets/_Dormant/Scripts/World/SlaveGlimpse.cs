using System.Collections;
using Dormant.UI;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// The Slave is not an NPC: he is a power bound inside the final guardian and only shows up in short glimpses.
    /// This stands somewhere with its model hidden. When the player comes within range (or when the guardian falls, if
    /// <see cref="onBossDefeated"/> is set) the old man fades in, turns toward the player, says his lines through the HUD,
    /// then dissolves into purple-black motes and the object disables itself. He never attacks and cannot be reached.
    /// </summary>
    public class SlaveGlimpse : MonoBehaviour
    {
        [TextArea] public string[] lines = { "You shouldn't be here..." };
        public float triggerRange = 14f;
        public bool onBossDefeated;
        public float secondsPerLine = 2.6f;

        Renderer[] _renders;
        Transform _player;
        bool _played;
        Light _glow;

        void Awake()
        {
            _renders = GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
            _glow = gameObject.AddComponent<Light>();
            _glow.type = LightType.Point; _glow.color = new Color(0.55f, 0.25f, 1f); _glow.range = 7f; _glow.intensity = 0f;
            if (onBossDefeated) BossEncounter.BossDefeated += OnBoss;
        }

        void OnDestroy() { if (onBossDefeated) BossEncounter.BossDefeated -= OnBoss; }

        void OnBoss() { if (!_played) StartCoroutine(Play()); }

        void Update()
        {
            if (_played || onBossDefeated) return;
            if (_player == null)
            {
                var go = GameObject.FindWithTag("Player");
                if (go == null) return;
                _player = go.transform;
            }
            var d = _player.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude < triggerRange * triggerRange) StartCoroutine(Play());
        }

        void SetVisible(bool on) { foreach (var r in _renders) if (r != null) r.enabled = on; }

        IEnumerator Play()
        {
            _played = true;
            if (_player == null) { var go = GameObject.FindWithTag("Player"); if (go != null) _player = go.transform; }
            SetVisible(true);
            var hud = FindAnyObjectByType<PlayerHUD>();
            for (float t = 0f; t < 1f; t += Time.deltaTime) { _glow.intensity = t * 3f; yield return null; }
            foreach (var line in lines)
            {
                if (_player != null)
                {
                    var look = _player.position - transform.position; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                }
                if (hud != null) hud.ShowRune(line, secondsPerLine);
                yield return new WaitForSeconds(secondsPerLine);
            }
            // dissolve into dark motes
            var burst = new GameObject("SlaveMotes").AddComponent<ParticleSystem>();
            burst.transform.position = transform.position + Vector3.up * 1f;
            var main = burst.main; main.startColor = new Color(0.5f, 0.2f, 0.9f); main.startSize = 0.12f; main.startLifetime = 2.2f;
            main.startSpeed = 1.2f; main.gravityModifier = -0.1f; main.loop = false;
            var em = burst.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });
            var sh = burst.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.9f, 1.8f, 0.6f);
            var rend = burst.GetComponent<ParticleSystemRenderer>();
            rend.material = new Material(ParticleMaterials.Soft(true));
            rend.material.SetColor("_BaseColor", new Color(0.55f, 0.25f, 1f));
            burst.Play(); Destroy(burst.gameObject, 4f);
            SetVisible(false);
            for (float t = 1f; t > 0f; t -= Time.deltaTime * 1.5f) { _glow.intensity = t * 3f; yield return null; }
            gameObject.SetActive(false);
        }
    }
}
