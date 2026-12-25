using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Story
{
    /// <summary>
    /// Something in the story the player can use with E (gamepad X): talk to someone, take a key, pick berries...
    /// The nearest usable one in range shows its prompt; pressing E calls its action.
    /// </summary>
    public sealed class StoryInteractable : MonoBehaviour
    {
        public static readonly List<StoryInteractable> All = new List<StoryInteractable>();

        public string prompt = "Use";
        public float radius = 2f;
        public int priority;                       // higher wins when several are in range
        public Func<bool> available;               // null = always
        public Action onUse;
        public Vector3 offset = Vector3.zero;

        public Vector3 Point => transform.position + offset;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static StoryInteractable Add(GameObject go, string prompt, float radius, Action onUse, Func<bool> available = null, int priority = 0)
        {
            var i = go.AddComponent<StoryInteractable>();
            i.prompt = prompt; i.radius = radius; i.onUse = onUse; i.available = available; i.priority = priority;
            return i;
        }
    }

    /// <summary>Lives on the StoryDirector: picks the interactable to prompt for, and uses it on E.</summary>
    public sealed class StoryInteractor : MonoBehaviour
    {
        StoryInteractable _shown;
        Dormant.UI.PlayerHUD _hud;
        public static bool Blocked;                // set while a cutscene owns the player

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Blocked = false; StoryInteractable.All.Clear(); }

        void Update()
        {
            var d = StoryDirector.Instance;
            if (d == null || d.Player == null) return;
            if (_hud == null) _hud = FindAnyObjectByType<Dormant.UI.PlayerHUD>();

            StoryInteractable best = null; float bestScore = float.MaxValue;
            if (!Blocked && !StoryUI.ChoiceOpen && !GameplayManager.IsPaused)
            {
                Vector3 p = d.Player.position;
                foreach (var i in StoryInteractable.All)
                {
                    if (i == null || !i.isActiveAndEnabled) continue;
                    Vector3 dv = i.Point - p; dv.y *= 0.5f;
                    float dist = dv.magnitude;
                    if (dist > i.radius) continue;
                    if (i.available != null && !i.available()) continue;
                    float score = dist - i.priority * 10f;
                    if (score < bestScore) { bestScore = score; best = i; }
                }
            }

            // ReferenceEquals: a destroyed interactable compares equal to null, which used to leave its prompt on screen
            if (!ReferenceEquals(best, _shown))
            {
                _shown = best;
                if (_hud != null) { if (best != null) _hud.ShowPrompt("[E]  " + best.prompt); else _hud.HidePrompt(); }
            }
            if (best == null) return;
            var k = Keyboard.current; var g = Gamepad.current;
            bool pressed = (k != null && k.eKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame);
            if (pressed)
            {
                var use = best.onUse;
                _shown = null;
                if (_hud != null) _hud.HidePrompt();
                use?.Invoke();
            }
        }
    }
}
