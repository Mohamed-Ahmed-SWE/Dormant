using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// Grey-box HUD built from code: health pips, essence bar, lock-on reticle,
    /// a Hollow Knight-style area title on arrival, rune-text messages, soul shards and an interact prompt.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        Canvas _canvas;

        void OnEnable() => GameplayManager.OverlayChanged += OnOverlayChanged;
        void OnDisable() => GameplayManager.OverlayChanged -= OnOverlayChanged;
        // hide while the Memories screen or the runes are open
        void OnOverlayChanged(bool open) { if (_canvas != null) _canvas.enabled = !open; }

        [SerializeField] Health playerHealth;
        [SerializeField] PlayerCombat playerCombat;
        [SerializeField] PlayerLockOn playerLockOn;

        readonly List<Image> _pips = new List<Image>();
        Transform _pipRow;
        Image _essenceFill;
        RectTransform _reticle;
        Text _nameLabel, _areaTitle, _areaSub, _rune, _shards, _prompt;
        GameObject _promptRoot;
        Coroutine _runeRoutine;

        static readonly Color PipFull = new Color(0.9f, 0.92f, 0.96f);
        static readonly Color PipEmpty = new Color(0.149f, 0.024f, 0.337f, 0.85f);   // #260656
        static readonly Color EssenceColor = new Color(0.647f, 0.502f, 0.792f);   // #A580CA
        static readonly Color StaminaColor = new Color(0.86f, 0.82f, 0.94f);   // pale lilac
        static readonly Color HealthColor = new Color(0.86f, 0.30f, 0.26f);
        Text _essenceLabel;
        static bool Duel => Dormant.Duel.DuelMatch.Instance != null;
        Image _staminaFill, _staminaBg, _essenceBg;
        float _staminaFlashUntil;

        public void Bind(Health health, PlayerCombat combat, PlayerLockOn lockOn)
        {
            EnsureBuilt();
            if (playerHealth != null) playerHealth.Changed -= RefreshHealth;
            if (playerCombat != null) playerCombat.StaminaFailed -= OnStaminaFailed;
            playerHealth = health;
            playerCombat = combat;
            if (playerCombat != null) playerCombat.StaminaFailed += OnStaminaFailed;
            playerLockOn = lockOn;
            if (playerHealth != null) playerHealth.Changed += RefreshHealth;
            RefreshHealth();
        }

        bool _built;

        void Awake() => EnsureBuilt();

        // Bind() can be called by GameplayManager before this Awake runs, so build on first use.
        void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Build();
        }

        void Start()
        {
            if (playerHealth != null) Bind(playerHealth, playerCombat, playerLockOn);
            if (GameSession.Current != null) _nameLabel.text = GameSession.Current.playerName;
        }

        void OnDestroy()
        {
            if (playerHealth != null) playerHealth.Changed -= RefreshHealth;
        }

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("HUDCanvas", 20);
            _canvas = canvas;
            canvas.transform.SetParent(transform, false);
            var root = canvas.transform;

            // name + health pips (top-left)
            _nameLabel = UIFactory.DisplayLabel(root, "", 30, TextAnchor.MiddleLeft, UIFactory.RuneColor);
            // one left margin (56) and one block width (360) for everything in the corner, with clear gaps between the groups
            const float X = 56f, W = 360f;
            UIFactory.Place(UIFactory.Rect(_nameLabel.gameObject), new Vector2(0f, 1f), new Vector2(X, -34), new Vector2(600, 40));
            var rule = UIFactory.Panel(root, "NameRule", UIStyle.GoldA(0.35f));
            rule.raycastTarget = false;
            UIFactory.Place(UIFactory.Rect(rule.gameObject), new Vector2(0f, 1f), new Vector2(X, -78), new Vector2(W, 2));

            var row = new GameObject("HealthPips", typeof(RectTransform));
            row.transform.SetParent(root, false);
            UIFactory.Place(UIFactory.Rect(row), new Vector2(0f, 1f), new Vector2(X - 3, -104), new Vector2(600, 44));
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            _pipRow = row.transform;

            // stamina + essence bars
            _staminaFill = UIFactory.Bar(root, "StaminaBar", new Vector2(0f, 1f), new Vector2(X, -170), new Vector2(W, 20), StaminaColor, out _staminaBg);
            var stamLabel = UIFactory.DisplayLabel(root, "STAMINA", 16, TextAnchor.MiddleLeft, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(stamLabel.gameObject), new Vector2(0f, 1f), new Vector2(X + W + 16, -168), new Vector2(200, 24));

            _essenceFill = UIFactory.Bar(root, "EssenceBar", new Vector2(0f, 1f), new Vector2(X, -208), new Vector2(W, 20), EssenceColor, out _essenceBg);
            var essenceLabel = UIFactory.DisplayLabel(root, "ESSENCE", 16, TextAnchor.MiddleLeft, UIFactory.MutedText);
            _essenceLabel = essenceLabel;
            UIFactory.Place(UIFactory.Rect(essenceLabel.gameObject), new Vector2(0f, 1f), new Vector2(X + W + 16, -206), new Vector2(200, 24));

            // lock-on reticle (a gold diamond ring with a dot)
            var ret = UIFactory.Panel(root, "LockOnReticle", UIFactory.A(UIFactory.Lilac, 0.95f));
            ret.sprite = UIStyle.DiamondRing;
            ret.raycastTarget = false;
            _reticle = UIFactory.Rect(ret.gameObject);
            _reticle.sizeDelta = new Vector2(38, 38);
            var dot = UIFactory.Panel(ret.transform, "Dot", UIFactory.A(UIFactory.Lilac, 0.95f));
            dot.sprite = UIStyle.DiamondFill;
            dot.raycastTarget = false;
            UIFactory.Place(UIFactory.Rect(dot.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            ret.gameObject.SetActive(false);

            // area title (centre, fades in and out)
            _areaTitle = UIFactory.Label(root, "", 76, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Place(UIFactory.Rect(_areaTitle.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1600, 110));
            _areaSub = UIFactory.Label(root, "", 30, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_areaSub.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1600, 50));

            // rune message line (bottom centre)
            _rune = UIFactory.Label(root, "", 34, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_rune.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(1600, 60));

            // soul shards (top-left, under essence)
            var shardIcon = UIFactory.IconImage(root, IconKind.Shard, UIFactory.RuneColor, 26);
            UIFactory.Place(UIFactory.Rect(shardIcon.gameObject), new Vector2(0f, 1f), new Vector2(X, -256), new Vector2(26, 26));
            _shards = UIFactory.Label(root, "", 24, TextAnchor.MiddleLeft, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_shards.gameObject), new Vector2(0f, 1f), new Vector2(X + 38, -254), new Vector2(400, 30));

            // interact prompt (centre-bottom, above the hotbar)
            var promptBg = UIFactory.Framed(root, "Prompt", UIFactory.A(UIFactory.Night, 0.9f), UIStyle.GoldA(0.5f));
            UIFactory.Place(UIFactory.Rect(promptBg.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 310), new Vector2(560, 56));
            _prompt = UIFactory.Label(promptBg.transform, "", 28, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Stretch(UIFactory.Rect(_prompt.gameObject));
            _promptRoot = promptBg.gameObject;
            _promptRoot.SetActive(false);
        }

        void RefreshHealth()
        {
            if (playerHealth == null || _pipRow == null) return;
            var duel = Dormant.Duel.DuelMatch.Instance;
            int max = duel != null ? Dormant.Duel.DuelMatch.StartLives : playerHealth.Max;
            int cur = duel != null ? duel.PlayerLives : playerHealth.Current;
            while (_pips.Count < max)
            {
                var pip = UIFactory.Panel(_pipRow, "Pip", PipFull);
                pip.sprite = UIStyle.DiamondFill;
                pip.raycastTarget = false;
                UIFactory.Rect(pip.gameObject).sizeDelta = new Vector2(40, 40);
                var le = pip.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 40; le.preferredHeight = 40;
                var ring = UIFactory.Panel(pip.transform, "Ring", UIStyle.GoldA(0.9f));
                ring.sprite = UIStyle.DiamondRing;
                ring.raycastTarget = false;
                UIFactory.Stretch(UIFactory.Rect(ring.gameObject));
                _pips.Add(pip);
            }
            for (int i = 0; i < _pips.Count; i++)
            {
                bool full = i < cur;
                _pips[i].gameObject.SetActive(i < max);
                _pips[i].color = full ? PipFull : PipEmpty;
                _pips[i].transform.GetChild(0).GetComponent<Image>().color = full ? UIStyle.GoldA(0.95f) : UIStyle.GoldA(0.28f);
            }
        }

        Text _fps;
        float _fpsSmooth = 60f;

        void LateUpdate()
        {
            if (!_built) return;
            if (Dormant.Core.GameSettings.ShowFps)
            {
                if (_fps == null)
                {
                    _fps = UIFactory.Label(_canvas.transform, "", 18, TextAnchor.MiddleLeft, UIFactory.MutedText);
                    UIFactory.Place(UIFactory.Rect(_fps.gameObject), new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(160f, 26f));
                    _fps.raycastTarget = false;
                }
                _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
                _fps.text = Mathf.RoundToInt(_fpsSmooth) + " FPS";
            }
            else if (_fps != null) _fps.text = "";
            var data = Dormant.Core.GameSession.Current;
            var duel = Dormant.Duel.DuelMatch.Instance;
            if (duel != null)
            {
                // arena: diamonds = lives, red bar = health, blue = stamina, last line = level and XP
                _pipRow.gameObject.SetActive(false);   // no lives in the arena
                int into = duel.PlayerXp % Dormant.Duel.DuelMatch.XpPerLevel;
                _shards.text = $"LV {duel.PlayerLevel}    {into} / {Dormant.Duel.DuelMatch.XpPerLevel} XP";
                _essenceLabel.text = $"HEALTH  {Mathf.CeilToInt(duel.PlayerHp)}";
                _essenceFill.color = HealthColor;
            }
            else
            {
                if (!_pipRow.gameObject.activeSelf) _pipRow.gameObject.SetActive(true);
                if (data != null) _shards.text = $"Soul Shards  {data.soulShards}";
                _essenceLabel.text = "ESSENCE";
                _essenceFill.color = EssenceColor;
            }
            if (playerCombat != null)
            {
                float e = duel != null ? Mathf.Clamp01(duel.PlayerHp / Dormant.Duel.DuelMatch.MaxHp)
                                       : Mathf.Clamp01(playerCombat.Essence / playerCombat.MaxEssence);
                UIFactory.Rect(_essenceFill.gameObject).anchorMax = new Vector2(e, 1f);
                _essenceFill.enabled = e > 0.02f;
                _essenceFill.transform.GetChild(0).gameObject.SetActive(e > 0.02f);
                float s = Mathf.Clamp01(playerCombat.Stamina / playerCombat.MaxStamina);
                UIFactory.Rect(_staminaFill.gameObject).anchorMax = new Vector2(s, 1f);
                _staminaFill.enabled = s > 0.02f;
                _staminaFill.transform.GetChild(0).gameObject.SetActive(s > 0.02f);
                bool flash = Time.unscaledTime < _staminaFlashUntil;
                _staminaBg.color = flash ? new Color(0.5f, 0.12f, 0.12f, 0.92f) : UIFactory.A(UIFactory.Void, 0.92f);
            }

            var target = playerLockOn != null ? playerLockOn.Current : null;
            var cam = Camera.main;
            bool show = target != null && cam != null;
            if (show)
            {
                Vector3 sp = cam.WorldToScreenPoint(target.AimPoint.position);
                show = sp.z > 0f;
                if (show) _reticle.position = new Vector3(sp.x, sp.y, 0f);
            }
            if (_reticle.gameObject.activeSelf != show) _reticle.gameObject.SetActive(show);
        }

        // ---------- Messages ----------

        void OnStaminaFailed() => _staminaFlashUntil = Time.unscaledTime + 0.25f;

        public void ShowPrompt(string text)
        {
            EnsureBuilt();
            _prompt.text = text;
            _promptRoot.SetActive(true);
        }

        public void HidePrompt()
        {
            if (_promptRoot != null) _promptRoot.SetActive(false);
        }

        public void ShowAreaTitle(string title, string subtitle)
        {
            StartCoroutine(AreaTitleRoutine(title, subtitle));
        }

        IEnumerator AreaTitleRoutine(string title, string subtitle)
        {
            _areaTitle.text = title;
            _areaSub.text = subtitle;
            yield return FadeTexts(0f, 1f, 1.2f, _areaTitle, _areaSub);
            yield return new WaitForSeconds(2.2f);
            yield return FadeTexts(1f, 0f, 1.2f, _areaTitle, _areaSub);
        }

        public void ShowRune(string message, float seconds = 3f)
        {
            if (_runeRoutine != null) StopCoroutine(_runeRoutine);
            _runeRoutine = StartCoroutine(RuneRoutine(message, seconds));
        }

        IEnumerator RuneRoutine(string message, float seconds)
        {
            _rune.text = message;
            if (message.Length > 14) Dormant.Audio.GameAudio.SpeakText(message);      // the Spell reads its own lines
            yield return FadeTexts(0f, 1f, 0.4f, _rune);
            yield return new WaitForSecondsRealtime(seconds);
            yield return FadeTexts(1f, 0f, 0.6f, _rune);
        }

        static IEnumerator FadeTexts(float from, float to, float duration, params Text[] texts)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                foreach (var x in texts) { var c = x.color; c.a = Mathf.Lerp(from, to, t); x.color = c; }
                yield return null;
            }
            foreach (var x in texts) { var c = x.color; c.a = to; x.color = c; }
        }
    }
}
