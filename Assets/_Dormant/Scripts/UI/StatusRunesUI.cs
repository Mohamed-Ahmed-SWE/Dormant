using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Items;
using Dormant.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The Spell's runes (press C). Four pages, switched with the buttons at the top or keys 1-4:
    ///   Status   — name, rank, level, soul core, health, Aspect, Flaw, Appraisal, Attributes
    ///   Stats    — Strength / Dexterity / Vitality / Spirit / Perception; raise them with soul shards
    ///              while resting at a campfire (Campfire opens this page directly)
    ///   Memories — click any Memory to read its runes, requirements and effects; equip from here too
    ///   Echoes   — click any bound Echo to read its runes
    /// Pauses the game while open.
    /// </summary>
    public class StatusRunesUI : MonoBehaviour
    {
        public enum Page { Status, Stats, Memories, Echoes }

        [SerializeField] float lineDelay = 0.04f;

        PlayerInventory _inv;
        PlayerStats _stats;
        Health _health;
        PlayerCombat _combat;

        GameObject _root;
        readonly Dictionary<Page, GameObject> _pages = new Dictionary<Page, GameObject>();
        readonly Dictionary<Page, Button> _tabs = new Dictionary<Page, Button>();
        Text _subtitle;
        Page _current;
        bool _resting;
        Coroutine _reveal;

        // Status page
        Text _statusLeft, _statusRight;
        // Stats page
        readonly Text[] _statLabels = new Text[StatInfo.Count];
        readonly Button[] _statButtons = new Button[StatInfo.Count];
        Text _statsSummary;
        // Memories / Echoes pages
        Transform _memoryList, _echoList;
        Text _memoryDetails, _echoDetails;
        Button _memoryEquip;
        string _selectedMemory, _selectedEcho;

        public bool IsOpen => _root != null && _root.activeSelf;

        void Awake() => Build();

        void Start()
        {
            _inv = FindAnyObjectByType<PlayerInventory>();
            if (_inv == null) return;
            _stats = _inv.GetComponent<PlayerStats>();
            _health = _inv.GetComponent<Health>();
            _combat = _inv.GetComponent<PlayerCombat>();
            _inv.Changed += RefreshIfOpen;
            if (_stats != null) _stats.Changed += RefreshIfOpen;
        }

        void OnDestroy()
        {
            if (_inv != null) _inv.Changed -= RefreshIfOpen;
            if (_stats != null) _stats.Changed -= RefreshIfOpen;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool toggle = kb.cKey.wasPressedThisFrame;
            bool esc = kb.escapeKey.wasPressedThisFrame;

            if (IsOpen)
            {
                if (toggle || esc) { Close(); return; }
                if (kb.digit1Key.wasPressedThisFrame) ShowPage(Page.Status);
                else if (kb.digit2Key.wasPressedThisFrame) ShowPage(Page.Stats);
                else if (kb.digit3Key.wasPressedThisFrame) ShowPage(Page.Memories);
                else if (kb.digit4Key.wasPressedThisFrame) ShowPage(Page.Echoes);
                return;
            }
            if (toggle)
            {
                var inventory = FindAnyObjectByType<InventoryUI>();
                if (inventory != null && inventory.IsOpen) inventory.Close();
                Open(Page.Status);
            }
        }

        // ---------------------------------------------------------------------
        // Open / close
        // ---------------------------------------------------------------------

        public void Open(Page page)
        {
            if (_inv == null || GameplayManager.Instance == null) return;
            if (!GameplayManager.Instance.TryOpenOverlay(this)) return;
            _root.SetActive(true);
            ShowPage(page);
        }

        /// <summary>Called by a Campfire: opens the Stats page with leveling enabled.</summary>
        public void OpenAtCampfire()
        {
            _resting = true;
            Open(Page.Stats);
        }

        public void Close()
        {
            if (_reveal != null) StopCoroutine(_reveal);
            _resting = false;
            _root.SetActive(false);
            GameplayManager.Instance?.CloseOverlay(this);
        }

        void ShowPage(Page page)
        {
            _current = page;
            foreach (var kv in _pages) kv.Value.SetActive(kv.Key == page);
            foreach (var kv in _tabs)
            {
                bool on = kv.Key == page;
                kv.Value.GetComponent<Image>().color = on ? UIFactory.Violet : UIFactory.ButtonColor;
                kv.Value.GetComponentInChildren<Text>().color = on ? UIFactory.RuneColor : UIFactory.MutedText;
            }
            _subtitle.text = _resting && page == Page.Stats
                ? "[ You rest by the fire. Your soul may grow. ]"
                : "[ The runes answer your call. ]";
            Refresh(animate: true);
        }

        void RefreshIfOpen()
        {
            if (IsOpen) Refresh(animate: false);
        }

        void Refresh(bool animate)
        {
            switch (_current)
            {
                case Page.Status: RefreshStatus(animate); break;
                case Page.Stats: RefreshStats(); break;
                case Page.Memories: RefreshMemories(); break;
                case Page.Echoes: RefreshEchoes(); break;
            }
        }

        // ---------------------------------------------------------------------
        // Construction
        // ---------------------------------------------------------------------

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("RunesCanvas", 41);
            canvas.transform.SetParent(transform, false);

            var bg = UIFactory.Panel(canvas.transform, "Runes", UIFactory.Void);
            UIFactory.Stretch(UIFactory.Rect(bg.gameObject));
            _root = bg.gameObject;

            _subtitle = UIFactory.Label(_root.transform, "", 32, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(_subtitle.gameObject), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1600, 56));

            // page buttons
            var tabRow = new GameObject("Tabs", typeof(RectTransform));
            tabRow.transform.SetParent(_root.transform, false);
            UIFactory.Place(UIFactory.Rect(tabRow), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(1200, 66));
            var h = tabRow.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            string[] labels = { "1  Status", "2  Stats", "3  Memories", "4  Echoes" };
            for (int i = 0; i < 4; i++)
            {
                var page = (Page)i;
                _tabs[page] = UIFactory.GameButton(tabRow.transform, labels[i], () => ShowPage(page), new Vector2(270, 62), 26);
            }

            BuildStatusPage();
            BuildStatsPage();
            BuildListPage(Page.Memories, out _memoryList, out _memoryDetails, out _memoryEquip, OnMemoryEquipClicked);
            BuildListPage(Page.Echoes, out _echoList, out _echoDetails, out _, null);

            var footer = UIFactory.Label(_root.transform, "1-4 switch page  ·  click any entry to read its runes  ·  C / Esc close",
                22, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(footer.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(1600, 40));

            _root.SetActive(false);
        }

        GameObject NewPage(Page page)
        {
            var go = new GameObject(page + "Page", typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            UIFactory.Place(UIFactory.Rect(go), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1680, 800));
            _pages[page] = go;
            return go;
        }

        void BuildStatusPage()
        {
            var page = NewPage(Page.Status);
            _statusLeft = UIFactory.Label(page.transform, "", 31, TextAnchor.UpperLeft, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_statusLeft.gameObject), new Vector2(0f, 1f), new Vector2(60, 0), new Vector2(780, 800));
            _statusLeft.lineSpacing = 1.25f;
            _statusRight = UIFactory.Label(page.transform, "", 31, TextAnchor.UpperLeft, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_statusRight.gameObject), new Vector2(1f, 1f), new Vector2(-60, 0), new Vector2(760, 800));
            _statusRight.lineSpacing = 1.25f;
        }

        void BuildStatsPage()
        {
            var page = NewPage(Page.Stats);

            var col = new GameObject("StatRows", typeof(RectTransform));
            col.transform.SetParent(page.transform, false);
            UIFactory.Place(UIFactory.Rect(col), new Vector2(0f, 1f), new Vector2(40, 0), new Vector2(960, 800));
            UIFactory.VerticalGroup(col, 20, TextAnchor.UpperLeft);       // 40 px margins both sides and 40 px between the rows and the summary

            for (int i = 0; i < StatInfo.Count; i++)
            {
                var stat = (StatType)i;
                var row = UIFactory.Framed(col.transform, stat + "Row", UIFactory.PanelColor, UIStyle.GoldA(0.28f));
                UIFactory.Rect(row.gameObject).sizeDelta = new Vector2(960, 118);

                var label = UIFactory.Label(row.transform, "", 30, TextAnchor.MiddleLeft, UIFactory.TextColor);
                var lr = UIFactory.Stretch(UIFactory.Rect(label.gameObject));
                lr.offsetMin = new Vector2(28, 0);
                lr.offsetMax = new Vector2(-230, 0);
                _statLabels[i] = label;

                var btn = UIFactory.GameButton(row.transform, "+1", () => OnRaiseClicked(stat), new Vector2(190, 76), 24);
                Destroy(btn.GetComponent<LayoutElement>());
                UIFactory.Place(UIFactory.Rect(btn.gameObject), new Vector2(1f, 0.5f), new Vector2(-22, 0), new Vector2(190, 76));
                _statButtons[i] = btn;
            }

            var summaryBg = UIFactory.Framed(page.transform, "Summary", UIFactory.PanelColor, UIStyle.GoldA(0.3f));
            UIFactory.Place(UIFactory.Rect(summaryBg.gameObject), new Vector2(1f, 1f), new Vector2(-40, 0), new Vector2(600, 650));
            _statsSummary = UIFactory.Label(summaryBg.transform, "", 28, TextAnchor.UpperLeft, UIFactory.TextColor);
            var sr = UIFactory.Stretch(UIFactory.Rect(_statsSummary.gameObject));
            sr.offsetMin = new Vector2(30, 24);
            sr.offsetMax = new Vector2(-30, -24);
            _statsSummary.lineSpacing = 1.2f;
        }

        void BuildListPage(Page page, out Transform list, out Text details, out Button action, UnityEngine.Events.UnityAction onAction)
        {
            var go = NewPage(page);

            var listBg = UIFactory.Framed(go.transform, "List", UIFactory.PanelColor, UIStyle.GoldA(0.3f));
            UIFactory.Place(UIFactory.Rect(listBg.gameObject), new Vector2(0f, 1f), new Vector2(40, 0), new Vector2(700, 760));
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(listBg.transform, false);
            UIFactory.Stretch(UIFactory.Rect(content));
            var v = UIFactory.VerticalGroup(content, 6, TextAnchor.UpperLeft);
            v.padding = new RectOffset(18, 18, 16, 16);
            list = content.transform;

            var detailBg = UIFactory.Framed(go.transform, "Details", UIFactory.PanelColor, UIStyle.GoldA(0.3f));
            UIFactory.Place(UIFactory.Rect(detailBg.gameObject), new Vector2(1f, 1f), new Vector2(-40, 0), new Vector2(880, 760));
            details = UIFactory.Label(detailBg.transform, "", 27, TextAnchor.UpperLeft, UIFactory.TextColor);
            var dr = UIFactory.Stretch(UIFactory.Rect(details.gameObject));
            dr.offsetMin = new Vector2(34, 110);
            dr.offsetMax = new Vector2(-34, -28);
            details.lineSpacing = 1.15f;

            action = null;
            if (onAction != null)
            {
                action = UIFactory.GameButton(detailBg.transform, "Equip", onAction, new Vector2(300, 70), 26);
                Destroy(action.GetComponent<LayoutElement>());
                UIFactory.Place(UIFactory.Rect(action.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(300, 70));
            }
        }

        // ---------------------------------------------------------------------
        // Page content
        // ---------------------------------------------------------------------

        static string L(string key, string value) => $"{key}: <color=#E4DEEE>{value}</color>";
        static string Dash(string s) => string.IsNullOrEmpty(s) ? "—" : s;

        static string Bracketed(IEnumerable<string> names)
        {
            var list = new List<string>();
            foreach (var n in names) list.Add($"[{n}]");
            return list.Count == 0 ? "—" : string.Join(", ", list);
        }

        void RefreshStatus(bool animate)
        {
            var d = _inv.Data;
            var left = new List<string>
            {
                L("Name", d.playerName + "."),
                L("True Name", Dash(d.trueName) + "."),
                L("Rank", d.rank + "."),
                L("Level", (_stats != null ? _stats.Level : 1) + "."),
                L("Soul Core", d.soulCore + "."),
                L("Soul Shards", $"[{d.soulShards}]."),
                "",
                L("Health", $"[{_health.Current}/{_health.Max}]."),
                L("Essence", $"[{Mathf.FloorToInt(_combat.Essence)}/{Mathf.FloorToInt(_combat.MaxEssence)}]."),
                "",
                L("Aspect", $"[{d.aspect}]."),
                L("Aspect Rank", d.aspectRank + "."),
                L("Aspect Abilities", d.aspectAbilities.Count == 0 ? "—." : Bracketed(d.aspectAbilities) + "."),
                L("Flaw", string.IsNullOrEmpty(d.flaw) ? "—." : $"[{d.flaw}]."),
            };

            var stats = new List<string>();
            for (int i = 0; i < StatInfo.Count; i++)
                stats.Add($"{StatInfo.Short((StatType)i)} {(_stats != null ? _stats.Get((StatType)i) : StatInfo.StartValue)}");

            var summoned = new List<string>();
            foreach (var m in _inv.EquippedMemories()) summoned.Add(m.displayName);
            int memoryCount = 0;
            foreach (var _ in _inv.OwnedMemories()) memoryCount++;

            var right = new List<string>
            {
                L("Appraisal", Dash(d.appraisalGrade) + "."),
                L("Attributes", Bracketed(d.attributes) + "."),
                "",
                L("Stats", string.Join("  ·  ", stats) + "."),
                "",
                L("Summoned", Bracketed(summoned) + "."),
                L("Memories", $"[{memoryCount}]  <size=24><color=#8C78AA>(page 3)</color></size>"),
                L("Echoes", $"[{d.echoes.Count}]  <size=24><color=#8C78AA>(page 4)</color></size>"),
            };

            if (_reveal != null) StopCoroutine(_reveal);
            if (animate) _reveal = StartCoroutine(Reveal(left, right));
            else { _statusLeft.text = string.Join("\n", left); _statusRight.text = string.Join("\n", right); }
        }

        IEnumerator Reveal(List<string> left, List<string> right)
        {
            _statusLeft.text = "";
            _statusRight.text = "";
            int n = Mathf.Max(left.Count, right.Count);
            for (int i = 0; i < n; i++)
            {
                if (i < left.Count) _statusLeft.text += left[i] + "\n";
                if (i < right.Count) _statusRight.text += right[i] + "\n";
                yield return new WaitForSecondsRealtime(lineDelay);
            }
        }

        void RefreshStats()
        {
            if (_stats == null) return;
            for (int i = 0; i < StatInfo.Count; i++)
            {
                var stat = (StatType)i;
                _statLabels[i].text =
                    $"<color=#A580CA><b>{stat}</b></color>   <size=40>{_stats.Get(stat)}</size>\n<size=22><color=#8C78AA>{StatInfo.Effect(stat)}</color></size>";
                _statButtons[i].gameObject.SetActive(_resting);
                _statButtons[i].interactable = _resting && _stats.CanRaise(stat);
                _statButtons[i].GetComponentInChildren<Text>().text = $"+1  ({_stats.NextLevelCost})";
            }

            string where = _resting
                ? $"<color=#8FCB8F>Resting at a campfire.</color>\nRaising any stat costs <color=#A580CA>{_stats.NextLevelCost}</color> soul shards."
                : "<color=#8C78AA>Rest at a campfire (F) to spend soul shards on your stats.</color>";

            _statsSummary.text =
                $"<color=#A580CA>Level:</color> {_stats.Level}\n" +
                $"<color=#A580CA>Soul Shards:</color> {_stats.Shards}\n\n" +
                $"{where}\n\n" +
                "<color=#A580CA>Your soul, in numbers</color>\n" +
                $"Health  {_stats.MaxHealth}\n" +
                $"Essence  {Mathf.RoundToInt(_stats.MaxEssence)}\n" +
                $"Stamina  {Mathf.RoundToInt(_stats.MaxStamina)}\n" +
                $"Damage bonus  +{_stats.DamageBonus}\n" +
                $"Attack speed  {Mathf.RoundToInt(_stats.AttackSpeed * 100)}%\n" +
                $"Essence gain  {Mathf.RoundToInt(_stats.EssenceGain * 100)}%\n" +
                $"Critical chance  {Mathf.RoundToInt(_stats.CritChance * 100)}%";
        }

        void RefreshMemories()
        {
            ClearList(_memoryList);
            var owned = new List<MemoryDefinition>(_inv.OwnedMemories());
            if (owned.Count == 0) ListHeader(_memoryList, "Your soul holds no Memories.");
            foreach (MemoryType type in System.Enum.GetValues(typeof(MemoryType)))
            {
                var ofType = owned.FindAll(m => m.type == type);
                if (ofType.Count == 0) continue;
                ListHeader(_memoryList, type.ToString());
                foreach (var m in ofType)
                {
                    string name = _inv.CanSummon(m) ? m.displayName : $"<color=#D97A6C>{m.displayName}</color>";
                    string tag = _inv.IsEquipped(m.id) ? "  <color=#A580CA>• summoned</color>" : "";
                    string id = m.id;
                    ListEntry(_memoryList, id == _selectedMemory,
                        $"{name}  <size=20><color=#8C78AA>{m.rank} · {RankNames.Tier(m.tier)}</color></size>{tag}",
                        () => { _selectedMemory = id; RefreshMemories(); }, id);
                }
            }

            var sel = ItemDatabase.Instance.GetMemory(_selectedMemory);
            if (sel == null || !_inv.Owns(sel.id))
            {
                _memoryDetails.text = "<color=#8C78AA>Click a Memory to read its runes.</color>";
                _memoryEquip.gameObject.SetActive(false);
                return;
            }
            _memoryDetails.text = RuneText.Memory(sel, _stats, _inv);
            bool equippable = sel.type != MemoryType.Tool;
            bool equipped = _inv.IsEquipped(sel.id);
            bool can = _inv.CanSummon(sel);
            _memoryEquip.gameObject.SetActive(equippable);
            _memoryEquip.interactable = equipped || can;
            _memoryEquip.GetComponentInChildren<Text>().text = equipped ? "Unequip" : can ? "Equip" : "Too weak";
        }

        void RefreshEchoes()
        {
            ClearList(_echoList);
            var db = ItemDatabase.Instance;
            if (_inv.Data.echoes.Count == 0)
            {
                ListHeader(_echoList, "No Echoes are bound to your soul.");
                _echoDetails.text = "<color=#8C78AA>Defeat powerful creatures to bind their Echoes.</color>";
                return;
            }
            foreach (var id in _inv.Data.echoes)
            {
                var e = db.GetEcho(id);
                if (e == null) continue;
                string echoId = id;
                ListEntry(_echoList, id == _selectedEcho, $"{e.displayName}  <size=20><color=#8C78AA>{e.rank} {e.creatureClass}</color></size>",
                    () => { _selectedEcho = echoId; RefreshEchoes(); }, echoId);
            }
            var sel = db.GetEcho(_selectedEcho);
            _echoDetails.text = sel != null ? RuneText.Echo(sel) : "<color=#8C78AA>Click an Echo to read its runes.</color>";
        }

        static void ClearList(Transform list)
        {
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                var child = list.GetChild(i).gameObject;
                child.SetActive(false); // hide now; Destroy happens at end of frame
                Destroy(child);
            }
        }

        static void ListHeader(Transform list, string text) => UIFactory.SectionHeader(list, text, 660);

        static void ListEntry(Transform list, bool selected, string text, UnityEngine.Events.UnityAction onClick, string itemId)
        {
            UIFactory.ItemRow(list, new Vector2(660, 58), itemId, text, selected, onClick);
        }

        // ---------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------

        void OnRaiseClicked(StatType stat)
        {
            if (_stats != null && _resting && _stats.TryRaise(stat)) RefreshStats();
        }

        void OnMemoryEquipClicked()
        {
            if (string.IsNullOrEmpty(_selectedMemory)) return;
            if (_inv.IsEquipped(_selectedMemory)) _inv.Unequip(_selectedMemory);
            else _inv.Equip(_selectedMemory);
        }
    }
}
