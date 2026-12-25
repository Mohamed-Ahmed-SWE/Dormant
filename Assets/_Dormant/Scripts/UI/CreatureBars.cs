using System.Collections.Generic;
using Dormant.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// A thin health bar over a creature the player has just hurt. Its length grows with the creature's strength, so a glance tells a wolf from a giant.
    /// Bosses have their own bar at the top of the screen and get none here.
    /// </summary>
    public sealed class CreatureBars : MonoBehaviour
    {
        sealed class Bar { public Health h; public RectTransform root, fill; public CanvasGroup group; public float until, shown, height; }
        const int BossHealth = 600;
        static CreatureBars _i;
        readonly List<Bar> _bars = new List<Bar>();
        Canvas _canvas;

        public static void Hurt(Health h, GameObject source)
        {
            if (h == null || h.Max >= BossHealth || source == null || source.GetComponentInParent<Dormant.Player.PlayerCombat>() == null || h.GetComponentInParent<Dormant.Player.PlayerCombat>() != null) return;
            if (_i == null) { var g = new GameObject("CreatureBars"); _i = g.AddComponent<CreatureBars>(); }
            _i.Show(h);
        }

        void Show(Health h)
        {
            if (_canvas == null) { _canvas = UIFactory.CreateCanvas("CreatureBarsCanvas", 12); _canvas.transform.SetParent(transform, false); }
            var b = _bars.Find(x => x.h == h);
            if (b == null)
            {
                var bg = UIFactory.Panel(_canvas.transform, "Bar", UIFactory.A(UIFactory.Void, 0.85f)); bg.raycastTarget = false;
                var fill = UIFactory.Panel(bg.transform, "Fill", new Color(0.78f, 0.2f, 0.16f, 1f)); fill.raycastTarget = false;
                b = new Bar { h = h, root = UIFactory.Rect(bg.gameObject), fill = UIFactory.Rect(fill.gameObject), group = bg.gameObject.AddComponent<CanvasGroup>(), shown = 1f };
                b.root.sizeDelta = new Vector2(Mathf.Lerp(56f, 170f, Mathf.InverseLerp(30f, 320f, h.Max)), 7f);
                b.fill.anchorMin = Vector2.zero; b.fill.anchorMax = Vector2.one; b.fill.offsetMin = Vector2.one * 1.5f; b.fill.offsetMax = Vector2.one * -1.5f;
                var cc = h.GetComponent<CharacterController>(); var cap = h.GetComponent<CapsuleCollider>();
                b.height = (cc != null ? cc.center.y + cc.height * 0.5f : cap != null ? cap.center.y + cap.height * 0.5f : 1.8f) + 0.45f;
                _bars.Add(b);
            }
            b.until = Time.time + 5f;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            for (int i = _bars.Count - 1; i >= 0; i--)
            {
                var b = _bars[i];
                if (b.h != null && b.h.IsDead) b.until = Mathf.Min(b.until, Time.time + 0.6f);
                if (b.h == null || Time.time > b.until || cam == null) { if (b.root != null) Destroy(b.root.gameObject); _bars.RemoveAt(i); continue; }
                b.shown = Mathf.MoveTowards(b.shown, b.h.Current / (float)Mathf.Max(1, b.h.Max), Time.deltaTime * 1.6f);
                b.fill.anchorMax = new Vector2(Mathf.Clamp01(b.shown), 1f);
                Vector3 s = cam.WorldToScreenPoint(b.h.transform.TransformPoint(0f, b.height, 0f));
                b.group.alpha = s.z > 0f ? Mathf.Clamp01((b.until - Time.time) * 2.5f) : 0f;
                b.root.position = new Vector3(s.x, s.y, 0f);
            }
        }
    }
}
