using System;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Items;
using Dormant.UI;
using Dormant.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Player
{
    /// <summary>
    /// The player's Memories, consumables, Echoes and the 4-slot hotbar.
    /// All state lives in GameSession.Current (the save slot), so it is saved automatically.
    ///
    /// Memories follow the novel: they are not carried in a bag, they are woven into the soul and summoned.
    /// Weapon / Armor / Charm Memories are equipped (stat bonuses). Tool Memories and consumables go on the hotbar.
    ///
    /// Hotbar: keys 1-4 or D-pad (up, right, down, left).
    /// </summary>
    [RequireComponent(typeof(Health), typeof(PlayerCombat))]
    public class PlayerInventory : MonoBehaviour
    {
        public const int HotbarSize = 4;
        public const int CharmSlots = 2;

        [SerializeField] float hotbarCooldown = 0.35f;

        [Header("Starter kit (given once per save)")]
        // No sword and no shield at the start: the Novice's Blade is a pickup the player finds (see StarterBladePlacer).
        // Deliberately NOT serialized, so older scenes that stored the blade in this list cannot give it back.
        string[] starterMemories = { "lantern_drowned" };
        [SerializeField] string starterConsumable = "healing_draught";
        [SerializeField] int starterConsumableCount = 2;

        public event Action Changed;
        /// <summary>(slot index, succeeded)</summary>
        public event Action<int, bool> HotbarUsed;

        public SaveData Data => GameSession.Current;
        public ItemDatabase Db => ItemDatabase.Instance;
        public bool LanternOn => _lantern != null && _lantern.enabled;
        /// <summary>False until a sword has been found and equipped: no blade in the hand, no sword attacks.</summary>
        public bool HasWeapon => Data != null && !string.IsNullOrEmpty(Data.equippedWeapon);

        bool _gunDrawn;
        string _currentGunId;
        /// <summary>True while the Ashen Pistol is drawn: the attack button fires it instead of swinging the sword.</summary>
        public bool GunDrawn => _gunDrawn;
        public string CurrentGunId => _currentGunId;
        /// <summary>Lets other systems (ammo counter) ask the hotbar and inventory to redraw.</summary>
        public void RefreshUI() => Changed?.Invoke();

        Health _health;
        PlayerCombat _combat;
        PlayerStats _stats;
        float _nextHotbarTime;
        Light _lantern;
        PlayerHUD _hud;

        void Awake()
        {
            _health = GetComponent<Health>();
            _combat = GetComponent<PlayerCombat>();
            _stats = GetComponent<PlayerStats>();
        }

        void Start()
        {
            _hud = FindAnyObjectByType<PlayerHUD>();
            if (Data == null) return;
            if (Data.hotbar == null || Data.hotbar.Length != HotbarSize) Data.hotbar = new string[HotbarSize];
            if (!Data.inventoryInitialized) GiveStarterKit();
            for (int i = 0; i < Data.hotbar.Length; i++)         // one item, one slot (earlier test saves had the pistol twice)
                for (int j = i + 1; j < Data.hotbar.Length; j++)
                    if (!string.IsNullOrEmpty(Data.hotbar[i]) && Data.hotbar[i] == Data.hotbar[j]) Data.hotbar[j] = null;
            UnequipWhatIsTooHeavy();
            ApplyStats(refillHealth: true);
            Changed?.Invoke();
        }

        void Update()
        {
            if (Data == null || GameplayManager.IsPaused || _health.IsDead) return;
            if (Dormant.Story.StoryDirector.Active && (Time.timeScale <= 0f || Dormant.Story.StoryUI.ChoiceOpen)) return;

            var kb = Keyboard.current;
            var gp = Gamepad.current;
            if (IsDuelScene) { LegacyHotbarInput(kb, gp); return; }

            // Bottom bar controls: 1 / D-pad up = swap weapon, 2 / D-pad down = use item, 3 / D-pad right = next item
            bool swap = (kb != null && kb.digit1Key.wasPressedThisFrame) || (gp != null && gp.dpad.up.wasPressedThisFrame);
            bool use = (kb != null && kb.digit2Key.wasPressedThisFrame) || (gp != null && gp.dpad.down.wasPressedThisFrame);
            bool next = (kb != null && kb.digit3Key.wasPressedThisFrame) || (gp != null && gp.dpad.right.wasPressedThisFrame);
            if (swap) SwapWeapon();
            else if (use) UseSelectedItem();
            else if (next) CycleItem(+1);
        }

        /// <summary>Team Battle keeps the old 4-slot hotbar (guns found in the arena go there).</summary>
        public static bool IsDuelScene =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("TeamArena") || Dormant.Duel.DuelMatch.Instance != null;

        void LegacyHotbarInput(Keyboard kb, Gamepad gp)
        {
            int slot = -1;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) slot = 0;
                else if (kb.digit2Key.wasPressedThisFrame) slot = 1;
                else if (kb.digit3Key.wasPressedThisFrame) slot = 2;
                else if (kb.digit4Key.wasPressedThisFrame) slot = 3;
            }
            if (slot < 0 && gp != null)
            {
                if (gp.dpad.up.wasPressedThisFrame) slot = 0;
                else if (gp.dpad.right.wasPressedThisFrame) slot = 1;
                else if (gp.dpad.down.wasPressedThisFrame) slot = 2;
                else if (gp.dpad.left.wasPressedThisFrame) slot = 3;
            }
            if (slot >= 0) UseHotbar(slot);
        }

        // =====================================================================
        // Bottom bar: one weapon slot + one quick item slot
        // =====================================================================

        /// <summary>Fired when the weapon in hand changes (sword <-> pistol).</summary>
        public event Action WeaponSwapped;

        /// <summary>The first gun Memory the player owns and can summon, or null.</summary>
        public MemoryDefinition OwnedGun
        {
            get
            {
                if (Data == null || Db == null) return null;
                if (!string.IsNullOrEmpty(_currentGunId)) { var cur = Db.GetMemory(_currentGunId); if (cur != null) return cur; }
                foreach (var id in Data.memories)
                {
                    var m = Db.GetMemory(id);
                    if (m != null && m.type == MemoryType.Tool && m.toolEffect == ToolEffect.Gun) return m;
                }
                return null;
            }
        }

        /// <summary>The equipped melee weapon Memory, or null.</summary>
        public MemoryDefinition EquippedWeaponMemory => HasWeapon && Db != null ? Db.GetMemory(Data.equippedWeapon) : null;

        /// <summary>Sword <-> pistol. Does nothing (with a rune) when there is only one weapon.</summary>
        public void SwapWeapon()
        {
            if (Time.time < _nextHotbarTime || _combat.IsBusy) return;
            var gun = OwnedGun;
            if (gun == null) { Rune("[ You have no other weapon. ]", 1.2f); return; }
            if (!_gunDrawn && !CanSummon(gun)) { Rune("[ Your soul is not strong enough to summon this Memory. ]", 1.5f); return; }
            _nextHotbarTime = Time.time + hotbarCooldown;
            UseTool(gun);
            WeaponSwapped?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>Everything the item slot can hold: consumables you have, and tool Memories that are not guns (the lantern).</summary>
        public List<string> QuickItems()
        {
            var list = new List<string>();
            if (Data == null || Db == null) return list;
            foreach (var s in Data.consumables)
                if (s != null && s.count > 0 && Db.GetConsumable(s.id) != null) list.Add(s.id);
            foreach (var id in Data.memories)
            {
                var m = Db.GetMemory(id);
                if (m != null && m.type == MemoryType.Tool && m.toolEffect != ToolEffect.Gun) list.Add(id);
            }
            return list;
        }

        /// <summary>The item shown in the slot (falls back to the first one you have).</summary>
        public string SelectedItem
        {
            get
            {
                var items = QuickItems();
                if (items.Count == 0) return null;
                if (!string.IsNullOrEmpty(Data.selectedItem) && items.Contains(Data.selectedItem)) return Data.selectedItem;
                Data.selectedItem = items[0];
                return items[0];
            }
        }

        public void CycleItem(int dir)
        {
            var items = QuickItems();
            if (items.Count == 0) return;
            int i = items.IndexOf(SelectedItem);
            i = ((i + dir) % items.Count + items.Count) % items.Count;
            Data.selectedItem = items[i];
            Changed?.Invoke();
        }

        /// <summary>Fired after the item slot is used: (item id, it worked).</summary>
        public event Action<string, bool> ItemUsed;

        public void UseSelectedItem()
        {
            if (Time.time < _nextHotbarTime || _combat.IsBusy) return;
            string id = SelectedItem;
            if (string.IsNullOrEmpty(id)) { Rune("[ You carry nothing to use. ]", 1.2f); return; }
            _nextHotbarTime = Time.time + hotbarCooldown;
            UseItem(id);
        }

        /// <summary>Use a consumable or a (non-gun) tool by id. Used by the item slot and by the inventory screen.</summary>
        public bool UseItem(string id)
        {
            if (string.IsNullOrEmpty(id) || Db == null) return false;
            bool ok = false;
            var consumable = Db.GetConsumable(id);
            if (consumable != null) ok = UseConsumable(consumable);
            else
            {
                var memory = Db.GetMemory(id);
                if (memory != null && memory.type == MemoryType.Tool)
                {
                    if (CanSummon(memory)) ok = UseTool(memory);
                    else Rune("[ Your soul is not strong enough to summon this Memory. ]", 1.5f);
                }
            }
            ItemUsed?.Invoke(id, ok);
            Changed?.Invoke();
            return ok;
        }

        /// <summary>The pistol is not a starter item: it is found in the world (see GunCrate). Goes on the first empty hotbar slot.</summary>
        public bool FindPistol()
        {
            const string id = "ashen_pistol";
            if (Db == null || Db.GetMemory(id) == null || Owns(id)) return false;
            AddMemory(id, announce: true);                       // tools already land on a free hotbar slot when the player can use them
            if (HotbarSlotOf(id) < 0)
                for (int i = 0; i < Data.hotbar.Length; i++)
                    if (string.IsNullOrEmpty(Data.hotbar[i])) { Data.hotbar[i] = id; break; }
            Changed?.Invoke();
            return true;
        }

        void GiveStarterKit()
        {
            if (Data.aspect == "Dormant") Data.aspect = "Chapel Novice"; // saves made before this system
            foreach (var id in starterMemories) AddMemory(id, announce: false);
            AddConsumable(starterConsumable, starterConsumableCount, announce: false);
            Data.hotbar[0] = starterConsumable;
            Data.hotbar[1] = "lantern_drowned";
            Data.inventoryInitialized = true;
        }

        // =====================================================================
        // Queries
        // =====================================================================

        public bool Owns(string memoryId) => Data.memories.Contains(memoryId);

        public IEnumerable<MemoryDefinition> OwnedMemories()
        {
            foreach (var id in Data.memories)
            {
                var m = Db.GetMemory(id);
                if (m != null) yield return m;
            }
        }

        public int CountOf(string consumableId)
        {
            var s = Data.consumables.Find(x => x.id == consumableId);
            return s != null ? s.count : 0;
        }

        public bool IsEquipped(string memoryId) =>
            !string.IsNullOrEmpty(memoryId) &&
            (Data.equippedWeapon == memoryId || Data.equippedArmor == memoryId || Data.equippedCharms.Contains(memoryId));

        public int HotbarSlotOf(string id) => Array.IndexOf(Data.hotbar, id);

        // =====================================================================
        // Adding things
        // =====================================================================

        public MemoryDefinition AddMemory(string id, bool announce = true)
        {
            var def = Db.GetMemory(id);
            if (def == null) { Debug.LogWarning($"[Inventory] Unknown Memory '{id}'"); return null; }
            if (!Owns(id)) Data.memories.Add(id);

            // fill an empty equip slot automatically (only if the player can summon it)
            if (!CanSummon(def)) { }
            else if (def.type == MemoryType.Weapon && string.IsNullOrEmpty(Data.equippedWeapon)) Data.equippedWeapon = id;
            else if (def.type == MemoryType.Armor && string.IsNullOrEmpty(Data.equippedArmor)) Data.equippedArmor = id;
            else if (def.type == MemoryType.Charm && Data.equippedCharms.Count < CharmSlots && !Data.equippedCharms.Contains(id)) Data.equippedCharms.Add(id);
            else if (def.type == MemoryType.Tool) PutInFreeHotbarSlot(id);

            if (announce) Rune($"[ You have received a Memory: {def.displayName}. ]");
            ApplyStats(refillHealth: false);
            Changed?.Invoke();
            return def;
        }

        public void AddConsumable(string id, int count, bool announce = true)
        {
            var def = Db.GetConsumable(id);
            if (def == null) { Debug.LogWarning($"[Inventory] Unknown consumable '{id}'"); return; }
            var s = Data.consumables.Find(x => x.id == id);
            if (s == null) { s = new ItemStack { id = id, count = 0 }; Data.consumables.Add(s); }
            int before = s.count;
            s.count = Mathf.Min(def.maxStack, s.count + count);
            if (s.count > 0) PutInFreeHotbarSlot(id);
            if (announce)
                Rune(s.count > before ? $"[ You found: {def.displayName} ×{s.count - before}. ]" : $"[ You cannot carry more {def.displayName}. ]");
            Changed?.Invoke();
        }

        public void AddEcho(string id)
        {
            var def = Db.GetEcho(id);
            if (def == null || Data.echoes.Contains(id)) return;
            Data.echoes.Add(id);
            Rune($"[ You have received an Echo: {def.displayName}. ]");
            Changed?.Invoke();
        }

        void PutInFreeHotbarSlot(string id)
        {
            if (HotbarSlotOf(id) >= 0) return;
            for (int i = 0; i < HotbarSize; i++)
                if (string.IsNullOrEmpty(Data.hotbar[i])) { Data.hotbar[i] = id; return; }
        }

        // =====================================================================
        // Equipping
        // =====================================================================

        /// <summary>In the Team Arena everyone is equal: stat requirements do not apply there.</summary>
        public bool CanSummon(MemoryDefinition def) => Dormant.Duel.DuelMatch.Instance != null || _stats == null || _stats.MeetsAll(def);

        public bool Equip(string id)
        {
            var def = Db.GetMemory(id);
            if (def == null || !Owns(id)) return false;
            if (!CanSummon(def))
            {
                Rune("[ Your soul is not strong enough to summon this Memory. ]", 2f);
                return false;
            }
            switch (def.type)
            {
                case MemoryType.Weapon: Data.equippedWeapon = id; break;
                case MemoryType.Armor: Data.equippedArmor = id; break;
                case MemoryType.Charm:
                    if (Data.equippedCharms.Contains(id)) return true;
                    if (Data.equippedCharms.Count >= CharmSlots) Data.equippedCharms.RemoveAt(0);
                    Data.equippedCharms.Add(id);
                    break;
                case MemoryType.Tool: return false; // tools are used from the hotbar
            }
            ApplyStats(refillHealth: false);
            Changed?.Invoke();
            return true;
        }

        /// <summary>After loading, drop anything the player no longer meets the requirements for.</summary>
        void UnequipWhatIsTooHeavy()
        {
            foreach (var m in new List<MemoryDefinition>(EquippedMemories()))
                if (!CanSummon(m)) Unequip(m.id);
        }

        public IEnumerable<MemoryDefinition> EquippedMemories()
        {
            foreach (var id in EquippedIds())
            {
                var m = Db.GetMemory(id);
                if (m != null) yield return m;
            }
        }

        public void Unequip(string id)
        {
            if (Data.equippedWeapon == id) Data.equippedWeapon = "";
            else if (Data.equippedArmor == id) Data.equippedArmor = "";
            else Data.equippedCharms.Remove(id);
            ApplyStats(refillHealth: false);
            Changed?.Invoke();
        }

        public bool DropMemory(string id)
        {
            if (Data == null || string.IsNullOrEmpty(id) || !Owns(id)) return false;
            Data.memories.Remove(id);
            if (Data.equippedWeapon == id) Data.equippedWeapon = "";
            if (Data.equippedArmor == id) Data.equippedArmor = "";
            Data.equippedCharms.Remove(id);
            if (Data.hotbar != null)
                for (int i = 0; i < Data.hotbar.Length; i++)
                    if (Data.hotbar[i] == id) Data.hotbar[i] = "";

            if (_currentGunId == id) { _gunDrawn = false; _currentGunId = null; }

            var dropped = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dropped.name = "DroppedMemory_" + id;
            Vector3 spot = transform.position + transform.forward * 1.6f + Vector3.up * 1.5f;
            if (Physics.Raycast(spot, Vector3.down, out var floor, 6f, ~0, QueryTriggerInteraction.Ignore))
                spot = floor.point + Vector3.up * 0.3f;
            else spot = transform.position + transform.forward * 1.6f + Vector3.up * 0.3f;
            dropped.transform.position = spot;
            dropped.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            dropped.transform.localScale = Vector3.one * 0.35f;
            var box = dropped.GetComponent<BoxCollider>();
            box.isTrigger = true;
            var r = dropped.GetComponent<Renderer>();
            var gunDef = Resources.Load<GunDefinition>("Guns/" + id);
            if (gunDef != null && r != null)
            {
                // a gun lies on the floor as a gun: the trigger box stays, its cube is hidden, a small gun shape sits on top
                dropped.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                dropped.transform.localScale = new Vector3(0.6f, 0.35f, 1.1f);
                r.enabled = false;
                bool longGun = gunDef.bodyStyle != GunBodyStyle.Pistol && gunDef.bodyStyle != GunBodyStyle.Revolver && gunDef.bodyStyle != GunBodyStyle.MachinePistol && gunDef.bodyStyle != GunBodyStyle.Knife;
                float len = longGun ? 0.85f : 0.32f;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Material Mat(Color c) { var m = new Material(shader); m.color = c; if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.25f); } return m; }
                void Part(Vector3 pos, Vector3 size, Color c)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(dropped.transform, false);
                    // undo the trigger's scale so the parts keep their real size
                    g.transform.localScale = new Vector3(size.x / 0.6f, size.y / 0.35f, size.z / 1.1f);
                    g.transform.localPosition = new Vector3(pos.x / 0.6f, pos.y / 0.35f, pos.z / 1.1f);
                    if (shader != null) g.GetComponent<Renderer>().material = Mat(c);
                }
                Part(new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.11f, len * 0.6f), gunDef.primaryColor);                       // body
                Part(new Vector3(0f, 0.02f, len * 0.42f), new Vector3(0.04f, 0.04f, len * 0.45f), gunDef.metalColor);          // barrel
                Part(new Vector3(0f, -0.1f, -len * 0.12f), new Vector3(0.06f, 0.16f, 0.07f), gunDef.gripColor);                // grip
                if (longGun) Part(new Vector3(0f, -0.01f, -len * 0.42f), new Vector3(0.06f, 0.12f, len * 0.3f), gunDef.gripColor); // stock
                Part(new Vector3(0f, 0.065f, 0.02f), new Vector3(0.02f, 0.02f, 0.05f), gunDef.accentColor);                    // ember sight
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(dropped.transform, false);
                glow.transform.localPosition = new Vector3(0f, 1f, 0f);
                glow.type = LightType.Point; glow.range = 2.5f; glow.intensity = 1.2f; glow.color = gunDef.accentColor;
            }
            else if (r != null) r.material.color = new Color(0.91f, 0.46f, 0.17f);   // other items: ember shard, easy to spot
            var pick = dropped.AddComponent<ItemPickup>();
            pick.Configure("drop_" + Guid.NewGuid().ToString("N"), ItemPickup.Kind.Memory, id, 1);
            pick.WaitForPlayerToLeave();

            ApplyStats(refillHealth: false);
            Changed?.Invoke();
            GameSession.SaveNow();
            return true;
        }

        /// <summary>First empty hotbar slot; if the bar is full, the slot of the gun in hand (its old gun is dropped on the ground).</summary>
        public int FreeHotbarSlotOrCurrent()
        {
            for (int i = 0; i < HotbarSize; i++)
                if (string.IsNullOrEmpty(Data.hotbar[i])) return i;
            int cur = string.IsNullOrEmpty(_currentGunId) ? -1 : HotbarSlotOf(_currentGunId);
            if (cur < 0) cur = 0;
            string old = Data.hotbar[cur];
            if (!string.IsNullOrEmpty(old) && Db.GetMemory(old) != null) DropMemory(old);
            return cur;
        }

        public void AssignHotbar(int slot, string id)
        {
            if (slot < 0 || slot >= HotbarSize) return;
            int existing = HotbarSlotOf(id);
            if (existing >= 0) Data.hotbar[existing] = "";
            Data.hotbar[slot] = id;
            Changed?.Invoke();
        }

        public void ClearHotbar(int slot)
        {
            if (slot < 0 || slot >= HotbarSize) return;
            Data.hotbar[slot] = "";
            Changed?.Invoke();
        }

        /// <summary>Stats + equipped Memory bonuses are combined by PlayerStats.</summary>
        public void ApplyStats(bool refillHealth)
        {
            if (_stats != null) _stats.Recalculate(refillHealth);
        }

        IEnumerable<string> EquippedIds()
        {
            if (!string.IsNullOrEmpty(Data.equippedWeapon)) yield return Data.equippedWeapon;
            if (!string.IsNullOrEmpty(Data.equippedArmor)) yield return Data.equippedArmor;
            foreach (var c in Data.equippedCharms) yield return c;
        }

        // =====================================================================
        // Hotbar use
        // =====================================================================

        public void UseHotbar(int slot)
        {
            if (Time.time < _nextHotbarTime || _combat.IsBusy) return;
            string id = Data.hotbar[slot];
            if (string.IsNullOrEmpty(id)) return;
            _nextHotbarTime = Time.time + hotbarCooldown;

            bool ok = false;
            var consumable = Db.GetConsumable(id);
            if (consumable != null) ok = UseConsumable(consumable);
            else
            {
                var memory = Db.GetMemory(id);
                if (memory != null && memory.type == MemoryType.Tool)
                {
                    if (CanSummon(memory)) ok = UseTool(memory);
                    else Rune("[ Your soul is not strong enough to summon this Memory. ]", 1.5f);
                }
            }
            HotbarUsed?.Invoke(slot, ok);
            Changed?.Invoke();
        }

        bool UseConsumable(ConsumableDefinition def)
        {
            var s = Data.consumables.Find(x => x.id == def.id);
            if (s == null || s.count <= 0) { Rune($"[ You have no {def.displayName} left. ]", 1.5f); return false; }

            switch (def.effect)
            {
                case ConsumableEffect.Heal:
                    if (_health.Current >= _health.Max) { Rune("[ Your body is already whole. ]", 1.5f); return false; }
                    _health.Heal(def.amount);
                    break;
                case ConsumableEffect.RestoreEssence:
                    if (_combat.Essence >= _combat.MaxEssence) return false;
                    _combat.AddEssence(def.amount);
                    break;
            }
            s.count--;
            return true;
        }

        bool UseTool(MemoryDefinition def)
        {
            switch (def.toolEffect)
            {
                case ToolEffect.Lantern:
                    if (_lantern == null)
                    {
                        var go = new GameObject("Memory_LanternLight");
                        go.transform.SetParent(transform, false);
                        go.transform.localPosition = new Vector3(0.4f, 1.6f, 0.3f);
                        _lantern = go.AddComponent<Light>();
                        _lantern.type = LightType.Point;
                        _lantern.color = new Color(0.75f, 0.9f, 1f);
                        _lantern.intensity = 3.5f;
                        _lantern.range = 11f;
                        _lantern.shadows = LightShadows.Soft;
                        _lantern.enabled = false;
                    }
                    _lantern.enabled = !_lantern.enabled;
                    Rune(_lantern.enabled ? $"[ You summon the {def.displayName}. ]" : $"[ The {def.displayName} fades. ]", 1.2f);
                    return true;
                case ToolEffect.Gun:
                    if (_gunDrawn && _currentGunId == def.id)
                    {
                        _gunDrawn = false;
                        _currentGunId = null;
                    }
                    else
                    {
                        _gunDrawn = true;
                        _currentGunId = def.id;
                    }
                    Rune(_gunDrawn ? $"[ You draw the {def.displayName}. ]" : $"[ You holster the {def.displayName}. ]", 1.2f);
                    return true;
                default:
                    Rune($"[ {def.displayName} has no use here. ]", 1.2f);
                    return false;
            }
        }

        void Rune(string message, float seconds = 2.5f)
        {
            if (_hud == null) _hud = FindAnyObjectByType<PlayerHUD>();
            if (_hud != null) _hud.ShowRune(message, seconds);
        }
    }
}
