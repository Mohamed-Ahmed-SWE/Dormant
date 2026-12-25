using System.Collections;
using Dormant.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// Souls-like start screen: engraved logo over drifting fog and embers, three save slots as plain text rows,
    /// centred under the logo. An empty slot asks for a name, then sends the player into
    /// the First Nightmare. A used slot continues where it was saved. The UI is built from code in Awake
    /// (see UIFactory / UIEffects).
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        /// <summary>New games start straight in the First Nightmare (scene name is set in NightmareTracker).</summary>
        static string FirstNightmareScene => Dormant.World.NightmareTracker.NightmareScene;

        /// <summary>The storyboard (MangaIntro) that tells how it all began, before a new run.</summary>
        static readonly bool PlayIntroOnNewGame = true;

        /// <summary>Online story co-op only spawns the host so far, so its button stays hidden. The LAN team battle has its own badge.</summary>
        static readonly bool ShowOnlineCoop = false;

        [SerializeField] int maxNameLength = 16;

        static readonly string[] Roman = { "I", "II", "III", "IV", "V" };

        GameObject _mainPanel, _namePanel;
        InputField _nameField;
        Text _nameError;
        Image _fade;
        Image _backdrop, _fogLow, _fogMid;
        Text _fadeText;
        readonly Text[] _slotLabels = new Text[SaveSystem.SlotCount];
        readonly Button[] _deleteButtons = new Button[SaveSystem.SlotCount];
        readonly bool[] _deleteArmed = new bool[SaveSystem.SlotCount];
        int _pendingSlot = -1;
        bool _starting;

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSession.End();
            UIFactory.EnsureEventSystem();
            Build();
            ApplyTheme();
            GameSettings.ThemeChanged += ApplyTheme;
            RefreshSlots();
            IntroFilm.PlayOnce(_fade.canvas.transform);
        }

        void OnDestroy() => GameSettings.ThemeChanged -= ApplyTheme;

        void Update()
        {
            if (IntroFilm.Playing) return;
            if (_namePanel != null && _namePanel.activeSelf && Keyboard.current != null)
            {
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                    ConfirmName();
                else if (Keyboard.current.escapeKey.wasPressedThisFrame && !SettingsUI.OwnsEsc)
                    ShowMain();
            }
        }

        // ---------- UI construction ----------

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("TitleCanvas", 10);
            canvas.transform.SetParent(transform, false);
            var root = canvas.transform;

            BuildBackdrop(root);
            BuildLogo(root);

            // ---- Left column: the 3 slots + quit ----
            _mainPanel = new GameObject("SlotsPanel", typeof(RectTransform));
            _mainPanel.transform.SetParent(root, false);
            UIFactory.Place(UIFactory.Rect(_mainPanel), new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(900, 600));
            UIFactory.VerticalGroup(_mainPanel, 14, TextAnchor.UpperCenter);

            var heading = UIFactory.Label(_mainPanel.transform, "CHOOSE YOUR SAVE SLOT", 24, TextAnchor.MiddleLeft, UIFactory.MutedText);
            heading.font = UIFactory.DisplayFont;
            UIFactory.Rect(heading.gameObject).sizeDelta = new Vector2(840, 44);

            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                int slot = i;
                var row = UIFactory.MenuRow(_mainPanel.transform, () => OnSlotClicked(slot), new Vector2(840, 100), 38);
                _slotLabels[i] = row.GetComponentInChildren<Text>();
                _slotLabels[i].horizontalOverflow = HorizontalWrapMode.Overflow;   // never wrap onto the underline
                row.transform.Find("Numeral").GetComponent<Text>().text = Roman[Mathf.Min(i, Roman.Length - 1)];

                var del = UIFactory.LinkButton(row.transform, "DELETE", () => OnDeleteClicked(slot), new Vector2(170, 56), 22,
                    UIFactory.MutedText, new Color(0.86f, 0.32f, 0.34f));
                UIFactory.Place(UIFactory.Rect(del.gameObject), new Vector2(1f, 0.5f), new Vector2(-16, 0), new Vector2(170, 56));
                _deleteButtons[i] = del;
            }

            UIFactory.LinkButton(_mainPanel.transform, "SETTINGS", () => SettingsUI.Open(null), new Vector2(300, 40), 26, UIFactory.MutedText, UIFactory.RuneColor);
            if (ShowOnlineCoop) UIFactory.LinkButton(_mainPanel.transform, "MULTIPLAYER", () => OnlineLobbyUI.Open(null), new Vector2(300, 40), 26, UIFactory.MutedText, UIFactory.RuneColor);
            UIFactory.LinkButton(_mainPanel.transform, "WATCH INTRO", () => IntroFilm.Play(_fade.canvas.transform), new Vector2(300, 40), 26, UIFactory.MutedText, UIFactory.RuneColor);
            UIFactory.LinkButton(_mainPanel.transform, "QUIT", Quit, new Vector2(300, 40), 26, UIFactory.MutedText, UIFactory.RuneColor);

            BuildLanBadge(root);

            // ---- Name entry panel ----
            var namePanelImg = UIFactory.Panel(root, "NamePanel", UIFactory.A(UIFactory.Night, 0.94f));
            _namePanel = namePanelImg.gameObject;
            var frame = _namePanel.AddComponent<Outline>();
            frame.effectColor = new Color(UIFactory.RuneColor.r, UIFactory.RuneColor.g, UIFactory.RuneColor.b, 0.35f);
            frame.effectDistance = new Vector2(2f, -2f);
            UIFactory.Place(UIFactory.Rect(_namePanel), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1000, 500));
            var nameGroup = UIFactory.VerticalGroup(_namePanel, 28, TextAnchor.MiddleCenter);
            nameGroup.padding = new RectOffset(40, 40, 40, 40);

            var ask = UIFactory.DisplayLabel(_namePanel.transform, "WHO ARE YOU, SLEEPER?", 42, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Rect(ask.gameObject).sizeDelta = new Vector2(900, 70);
            _nameField = UIFactory.InputField(_namePanel.transform, "Enter your name", new Vector2(700, 90), maxNameLength);
            _nameError = UIFactory.Label(_namePanel.transform, "", 28, TextAnchor.MiddleCenter, new Color(0.88f, 0.42f, 0.42f));
            UIFactory.Rect(_nameError.gameObject).sizeDelta = new Vector2(900, 36);

            var buttons = new GameObject("Buttons", typeof(RectTransform));
            buttons.transform.SetParent(_namePanel.transform, false);
            UIFactory.Rect(buttons).sizeDelta = new Vector2(700, 80);
            var h = buttons.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 30; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            UIFactory.Button(buttons.transform, "Back", ShowMain, new Vector2(270, 76));
            var begin = UIFactory.Button(buttons.transform, "Begin", ConfirmName, new Vector2(270, 76));
            begin.GetComponentInChildren<Text>().color = UIFactory.RuneColor;
            _namePanel.SetActive(false);

            // ---- Footer ----
            var dim = new Color(UIFactory.MutedText.r, UIFactory.MutedText.g, UIFactory.MutedText.b, 0.65f);
            var hint = UIFactory.Label(root, "ENTER  Select      ·      ESC  Back", 22, TextAnchor.MiddleCenter, dim);
            hint.font = UIFactory.DisplayFont;
            UIFactory.Place(UIFactory.Rect(hint.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(1200, 34));
            var ver = UIFactory.Label(root, "Dormant  ·  v" + Application.version, 20, TextAnchor.MiddleLeft, dim);
            UIFactory.Place(UIFactory.Rect(ver.gameObject), new Vector2(0f, 0f), new Vector2(44, 32), new Vector2(340, 32));   // bottom-left: the LAN icon owns the bottom-right

            // ---- Fade overlay used for the transition into the Nightmare ----
            _fade = UIFactory.Panel(root, "Fade", Color.black);
            UIFactory.Stretch(UIFactory.Rect(_fade.gameObject));
            _fadeText = UIFactory.Label(_fade.transform, "", 46, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            _fadeText.fontStyle = FontStyle.Italic;
            UIFactory.Stretch(UIFactory.Rect(_fadeText.gameObject));
            _fade.raycastTarget = true;
            _fade.gameObject.SetActive(false);
        }

        void BuildBackdrop(Transform root)
        {
            _backdrop = UIFactory.Panel(root, "Background", Color.white);
            _backdrop.raycastTarget = false;
            UIFactory.Stretch(UIFactory.Rect(_backdrop.gameObject));

            _fogLow = Fog(root, "FogLow", new Vector2(0.5f, 0.16f), new Vector2(2800, 640), 160f, 0.05f, 0f);
            _fogMid = Fog(root, "FogMid", new Vector2(0.5f, 0.40f), new Vector2(2400, 520), 220f, 0.035f, 2.1f);

            var embers = new GameObject("Embers", typeof(RectTransform), typeof(UIEmbers));
            embers.transform.SetParent(root, false);
            UIFactory.Stretch(UIFactory.Rect(embers));

            var vig = UIFactory.Panel(root, "Vignette", new Color(0f, 0f, 0f, 0.9f));
            vig.sprite = UISprites.Vignette;
            vig.raycastTarget = false;
            UIFactory.Stretch(UIFactory.Rect(vig.gameObject));
        }

        static readonly Sprite[] ThemeBackgrounds = new Sprite[3];

        void ApplyTheme()
        {
            int theme = GameSettings.Theme;
            if (ThemeBackgrounds[theme] == null)
            {
                switch (theme)
                {
                    case 1:
                        ThemeBackgrounds[theme] = UISprites.VerticalGradient(new Color(0.15f, 0.065f, 0.045f), new Color(0.025f, 0.009f, 0.008f));
                        break;
                    case 2:
                        ThemeBackgrounds[theme] = UISprites.VerticalGradient(new Color(0.14f, 0.12f, 0.065f), new Color(0.018f, 0.015f, 0.008f));
                        break;
                    default:
                        ThemeBackgrounds[theme] = UISprites.VerticalGradient(UIFactory.Dusk, UIFactory.Void);   // #260656 down to #080121
                        break;
                }
            }

            _backdrop.sprite = ThemeBackgrounds[theme];
            Color accent = GameSettings.Accent;
            _fogLow.color = new Color(accent.r, accent.g, accent.b, 0.11f);
            _fogMid.color = new Color(accent.r, accent.g, accent.b, 0.08f);
        }

        static Image Fog(Transform root, string name, Vector2 anchor, Vector2 size, float amplitude, float speed, float phase)
        {
            var img = UIFactory.Panel(root, name, Color.white);
            img.sprite = UISprites.SoftCircle;
            img.raycastTarget = false;
            UIFactory.Place(UIFactory.Rect(img.gameObject), anchor, Vector2.zero, size);
            var d = img.gameObject.AddComponent<UIDrift>();
            d.amplitude = amplitude;
            d.speed = speed;
            d.phase = phase;
            d.breathe = 0.25f;
            return img;
        }

        void BuildLogo(Transform root)
        {
            var title = UIFactory.DisplayLabel(root, UIFactory.Spaced("DORMANT", 92), 124, TextAnchor.MiddleCenter, UIFactory.TextColor);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIFactory.Place(UIFactory.Rect(title.gameObject), new Vector2(0.5f, 1f), new Vector2(0, -56), new Vector2(1800, 170));
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(0f, -6f);
            var glow = title.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(UIFactory.RuneColor.r, UIFactory.RuneColor.g, UIFactory.RuneColor.b, 0.22f);
            glow.effectDistance = new Vector2(2f, -2f);

            UIFactory.Place(UIFactory.Divider(root, 640), new Vector2(0.5f, 1f), new Vector2(0, -282), new Vector2(640, 20));

            var sub = UIFactory.Label(root, "The Spell is watching.", 40, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            sub.fontStyle = FontStyle.Italic;
            UIFactory.Place(UIFactory.Rect(sub.gameObject), new Vector2(0.5f, 1f), new Vector2(0, -322), new Vector2(1400, 56));
        }

        void RefreshSlots()
        {
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                _deleteArmed[i] = false;
                var data = SaveSystem.Load(i);
                if (data == null)
                {
                    _slotLabels[i].text = "<color=#6E5A8C>New Nightmare</color>";
                    _deleteButtons[i].gameObject.SetActive(false);
                }
                else
                {
                    string aspect = string.IsNullOrEmpty(data.trueName) ? data.aspect : $"{data.aspect}  ·  \"{data.trueName}\"";
                    _slotLabels[i].text =
                        $"{data.playerName}\n<size=24><color=#9A84B8>{data.areaName}  ·  {aspect}  ·  {SaveSystem.FormatPlayTime(data.playTimeSeconds)}</color></size>";
                    _deleteButtons[i].gameObject.SetActive(true);
                    _deleteButtons[i].GetComponentInChildren<Text>().text = "DELETE";
                }
            }
        }

        // ---------- Actions ----------

        void OnSlotClicked(int slot)
        {
            if (_starting) return;
            var data = SaveSystem.Load(slot);
            if (data == null)
            {
                _pendingSlot = slot;
                _nameField.text = "";
                _nameError.text = "";
                _mainPanel.SetActive(false);
                _namePanel.SetActive(true);
                EventSystem.current?.SetSelectedGameObject(_nameField.gameObject);
                _nameField.ActivateInputField();
            }
            else
            {
                StartCoroutine(EnterGame(data, $"[ Welcome back, {data.playerName}. ]"));
            }
        }

        void OnDeleteClicked(int slot)
        {
            if (!_deleteArmed[slot])
            {
                _deleteArmed[slot] = true;
                _deleteButtons[slot].GetComponentInChildren<Text>().text = "SURE?";
                return;
            }
            SaveSystem.Delete(slot);
            RefreshSlots();
        }

        void ConfirmName()
        {
            if (_starting) return;
            string name = _nameField.text.Trim();
            if (name.Length == 0)
            {
                _nameError.text = "The Spell needs a name.";
                return;
            }
            var data = SaveSystem.CreateNew(_pendingSlot, name);
            data.sceneName = FirstNightmareScene;
            data.areaName = Dormant.World.NightmareTracker.NightmareAreaName;
            SaveSystem.Save(data);
            StartCoroutine(EnterGame(data, $"[ Sleeper {name}, prepare for your First Nightmare. ]", playIntro: PlayIntroOnNewGame));
        }

        void ShowMain()
        {
            _namePanel.SetActive(false);
            _mainPanel.SetActive(true);
            RefreshSlots();
        }

        /// <summary>
        /// The multiplayer entry: its own framed badge in the corner, outside the story save slots.
        /// White team against Black team in the arena (the story stays a single-player game).
        /// </summary>
        /// <summary>A small diamond icon in the bottom-right corner (not a big panel): "LAN" inside, "Team battle" under it.</summary>
        void BuildLanBadge(Transform root)
        {
            var icon = UIFactory.Panel(root, "LanIcon", UIFactory.A(UIFactory.Night, 0.95f));
            icon.sprite = UIStyle.DiamondFill;
            UIFactory.Place(UIFactory.Rect(icon.gameObject), new Vector2(1f, 0f), new Vector2(-70f, 96f), new Vector2(92f, 92f));
            var ring = UIFactory.Panel(icon.transform, "Ring", UIStyle.GoldA(0.85f));
            ring.sprite = UIStyle.DiamondRing;
            ring.raycastTarget = false;
            UIFactory.Stretch(UIFactory.Rect(ring.gameObject));

            var button = icon.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.6f, 1.8f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.9f, 1f);
            button.colors = colors;
            button.onClick.AddListener(EnterTeamBattle);
            button.onClick.AddListener(Dormant.Audio.SceneAudioDirector.PlayUi);

            var label = UIFactory.DisplayLabel(icon.transform, "LAN", 22, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Stretch(UIFactory.Rect(label.gameObject));
            label.raycastTarget = false;
            var sub = UIFactory.Label(root, "Team battle", 18, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(sub.gameObject), new Vector2(1f, 0f), new Vector2(-70f, 32f), new Vector2(200f, 26f));
            sub.raycastTarget = false;
        }

        LanLobbyUI _lobby;

        /// <summary>Opens the Team Battle menu: host a room, join one found on the network, or practise against bots.</summary>
        void EnterTeamBattle()
        {
            if (_starting || _lobby != null) return;
            _lobby = LanLobbyUI.Open(null);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator EnterGame(SaveData data, string runeLine, bool playIntro = false)
        {
            _starting = true;
            GameSession.Begin(data);

            _fade.gameObject.SetActive(true);
            _fadeText.text = runeLine;
            var c = _fade.color;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.8f)
            {
                _fade.color = new Color(c.r, c.g, c.b, t);
                _fadeText.color = new Color(UIFactory.RuneColor.r, UIFactory.RuneColor.g, UIFactory.RuneColor.b, t);
                yield return null;
            }
            _fade.color = Color.black;
            yield return new WaitForSecondsRealtime(1.6f);
            if (playIntro)
            {
                _fadeText.text = "";
                yield return MangaIntro.Play(_fade.canvas.transform, data.playerName);
            }

            string scene = string.IsNullOrEmpty(data.sceneName) ? FirstNightmareScene : data.sceneName;
            SceneManager.LoadScene(scene);
        }
    }
}
