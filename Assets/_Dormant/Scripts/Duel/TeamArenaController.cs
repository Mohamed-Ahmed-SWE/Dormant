using System.Collections;
using System.Collections.Generic;
using Dormant.Player;
using Dormant.World;
using UnityEngine;

namespace Dormant.Duel
{
    /// <summary>
    /// Runs a Team Battle arena scene. Who fights is decided by <see cref="LanSession"/>:
    ///  - opened directly (editor): the bots the scene was built with;
    ///  - Solo: you plus bots, team sizes from the lobby;
    ///  - LAN: one fighter per human in the room (the other humans appear as puppets driven by the network).
    /// You do NOT start with a full armoury: only the Ashen Pistol (plus the duel sword and shield through DuelLoadout).
    /// Everything else is looted from the crates around the map. The rules live in <see cref="DuelMatch"/>.
    /// </summary>
    public sealed class TeamArenaController : MonoBehaviour
    {
        public Transform gem;

        IEnumerator Start()
        {
            yield return null;      // let every other Start() (GameplayManager places the player at the scene spawn) run first
            var body = FindAnyObjectByType<PlayerCombat>();
            var puppets = new Dictionary<int, TeamActor>();
            if (LanSession.Mode != PlayMode.None) SetupFighters(body != null ? body.transform : null, puppets);
            if (LanSession.Mode == PlayMode.Lan)
            {
                var lm = gameObject.AddComponent<LanMatch>();
                lm.Init(puppets, body != null ? body.transform : null);
            }
            if (FindAnyObjectByType<DuelMatch>() == null) gameObject.AddComponent<DuelMatch>();

            var inv = FindAnyObjectByType<PlayerInventory>();
            while (inv != null && (inv.Data == null || !inv.Data.inventoryInitialized)) yield return null;
            if (inv == null) yield break;

            for (int i = 0; i < PlayerInventory.HotbarSize; i++) inv.ClearHotbar(i);      // bare hands: weapons, sword and shield are found in the arena
            if (FindAnyObjectByType<DuelLoadout>() == null) gameObject.AddComponent<DuelLoadout>();
        }

        /// <summary>Replaces the scene's default bots with the fighters of the room: team sizes, spawn slots, bots or puppets.</summary>
        void SetupFighters(Transform player, Dictionary<int, TeamActor> puppets)
        {
            var existing = FindObjectsByType<TeamActor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existing.Length == 0) return;
            var template = existing[0];
            var root = new GameObject("Fighters").transform;

            TeamActor Spawn(TeamSide side, int slot, int count, string label)
            {
                var clone = Instantiate(template.gameObject, root);
                clone.SetActive(false);
                var a = clone.GetComponent<TeamActor>();
                a.side = side;
                a.name = label.Replace(" ", "_");
                a.displayName = label;
                a.target = null;
                a.peerId = -1;
                a.animOffset = Random.value * 2f;
                Vector3 pos = ArenaMaps.SpawnPoint(side, slot, count);
                clone.transform.SetPositionAndRotation(pos, ArenaMaps.SpawnRotation(side));
                return a;
            }

            // the roster of the room (solo: you, plus bots up to the chosen team sizes)
            var white = new List<LanSession.Player>();
            var black = new List<LanSession.Player>();
            int meId = LanSession.Mode == PlayMode.Lan ? LanSession.MyId : 0;
            foreach (var p in LanSession.Roster) (p.team == TeamSide.White ? white : black).Add(p);
            if (LanSession.Mode == PlayMode.Solo)
            {
                int botsW = Mathf.Max(0, LanSession.WhiteSize - white.Count), botsB = Mathf.Max(0, LanSession.BlackSize - black.Count);
                for (int i = 0; i < botsW; i++) white.Add(new LanSession.Player { id = -100 - i, name = "White Bot " + (i + 1), team = TeamSide.White });
                for (int i = 0; i < botsB; i++) black.Add(new LanSession.Player { id = -200 - i, name = "Black Bot " + (i + 1), team = TeamSide.Black });
            }

            foreach (var side in new[] { TeamSide.White, TeamSide.Black })
            {
                var list = side == TeamSide.White ? white : black;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    Vector3 pos = ArenaMaps.SpawnPoint(side, i, list.Count);
                    if (p.id == meId && LanSession.Mode != PlayMode.None && p.id >= 0)
                    {
                        if (player != null)
                        {
                            Vector3 pp = pos + Vector3.up * 0.15f;
                            if (GameplayManager.Instance != null) GameplayManager.Instance.DuelReset(pp, ArenaMaps.SpawnRotation(side));
                            else player.SetPositionAndRotation(pp, ArenaMaps.SpawnRotation(side));
                        }
                        continue;
                    }
                    var actor = Spawn(side, i, list.Count, p.name);
                    if (p.id >= 0 && LanSession.Mode == PlayMode.Lan)
                    {
                        actor.peerId = p.id;
                        puppets[p.id] = actor;
                    }
                    actor.gameObject.SetActive(true);
                }
            }

            foreach (var old in existing) old.gameObject.SetActive(false);      // the scene's default bots step aside
        }

        void Update()
        {
            if (gem != null)
            {
                gem.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
                gem.position = new Vector3(gem.position.x, 2.2f + Mathf.Sin(Time.time * 1.6f) * 0.15f, gem.position.z);
            }
        }
    }
}
