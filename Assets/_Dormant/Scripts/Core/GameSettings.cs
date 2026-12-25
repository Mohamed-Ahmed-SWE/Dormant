using System;
using UnityEngine;

namespace Dormant.Core
{
    /// <summary>
    /// Player options saved in PlayerPrefs: look / scope sensitivity, invert Y and the UI colour theme.
    /// Theme accents and the title backdrop update as soon as the selected theme changes.
    /// </summary>
    public static class GameSettings
    {
        public static readonly string[] ThemeNames = { "Umbral" };     // one fixed look: blackish purple and black

        public static float Look
        {
            get => PlayerPrefs.GetFloat("sens_look", 1f);
            set => PlayerPrefs.SetFloat("sens_look", Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.2f, 3f));
        }

        public static float Scope
        {
            get => PlayerPrefs.GetFloat("sens_scope", 1f);
            set => PlayerPrefs.SetFloat("sens_scope", Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.2f, 2f));
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt("invert_y", 0) == 1;
            set => PlayerPrefs.SetInt("invert_y", value ? 1 : 0);
        }

        // cached so the theme colour can be read anywhere, even from field initializers (PlayerPrefs is not allowed there)
        static int _theme;
        static int _defaultQuality;
        static bool _defaultFullscreen;

        public static event Action ThemeChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            _theme = Mathf.Clamp(PlayerPrefs.GetInt("ui_theme", 0), 0, ThemeNames.Length - 1);
            _defaultQuality = QualitySettings.GetQualityLevel();
            _defaultFullscreen = Screen.fullScreen;
        }

        public static int Theme
        {
            get => _theme;
            set
            {
                _theme = ((value % ThemeNames.Length) + ThemeNames.Length) % ThemeNames.Length;
                PlayerPrefs.SetInt("ui_theme", _theme);
                ThemeChanged?.Invoke();
            }
        }

        // ---- audio (0..1) ----
        public static float Master { get => PlayerPrefs.GetFloat("vol_master", 1f); set { PlayerPrefs.SetFloat("vol_master", Step01(value)); AudioListener.volume = Master; } }
        public static float Music  { get => PlayerPrefs.GetFloat("vol_music", 0.8f); set => PlayerPrefs.SetFloat("vol_music", Step01(value)); }
        public static float Sfx    { get => PlayerPrefs.GetFloat("vol_sfx", 1f);    set => PlayerPrefs.SetFloat("vol_sfx", Step01(value)); }
        static float Step01(float v) => Mathf.Clamp01(Mathf.Round(v * 20f) / 20f);

        // ---- gameplay / display ----
        public static readonly string[] CrosshairNames = { "White", "Ember", "Cold Blue" };
        public static int Crosshair
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("crosshair", 0), 0, CrosshairNames.Length - 1);
            set => PlayerPrefs.SetInt("crosshair", ((value % CrosshairNames.Length) + CrosshairNames.Length) % CrosshairNames.Length);
        }
        public static Color CrosshairColor
        {
            get
            {
                switch (Crosshair)
                {
                    case 1: return new Color(0.91f, 0.46f, 0.17f, 0.95f);
                    case 2: return new Color(0.55f, 0.75f, 1f, 0.95f);
                    default: return new Color(1f, 1f, 1f, 0.9f);
                }
            }
        }
        public static float Fov { get => PlayerPrefs.GetFloat("fov", 60f); set => PlayerPrefs.SetFloat("fov", Mathf.Clamp(Mathf.Round(value), 50f, 90f)); }
        public static bool ShowFps { get => PlayerPrefs.GetInt("show_fps", 0) == 1; set => PlayerPrefs.SetInt("show_fps", value ? 1 : 0); }
        public static int Quality
        {
            get => QualitySettings.GetQualityLevel();
            set
            {
                int n = QualitySettings.names.Length;
                if (n > 0) QualitySettings.SetQualityLevel(((value % n) + n) % n, true);
            }
        }
        public static bool Fullscreen { get => Screen.fullScreen; set => Screen.fullScreen = value; }

        /// <summary>Back to factory settings, including display quality and fullscreen state.</summary>
        public static void ResetToDefault()
        {
            foreach (var k in new[] { "sens_look", "sens_scope", "invert_y", "ui_theme", "vol_master", "vol_music", "vol_sfx", "crosshair", "fov", "show_fps" })
                PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            _theme = 0;
            if (QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(_defaultQuality, 0, QualitySettings.names.Length - 1), true);
            Screen.fullScreen = _defaultFullscreen;
            AudioListener.volume = 1f;
            ThemeChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyAudio() => AudioListener.volume = PlayerPrefs.GetFloat("vol_master", 1f);

        /// <summary>The accent colour of the chosen theme (titles, frames, highlights). No green in any theme.</summary>
        public static Color Accent
        {
            get
            {
                switch (Theme)
                {
                    case 1: return new Color(0.91f, 0.52f, 0.25f, 1f);   // ember
                    case 2: return new Color(0.84f, 0.74f, 0.51f, 1f);   // old gold
                    default: return new Color(0.647f, 0.502f, 0.792f, 1f);  // #A580CA lilac
                }
            }
        }
    }
}
