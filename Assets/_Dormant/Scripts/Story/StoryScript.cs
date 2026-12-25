using System.Collections;
using System.Collections.Generic;
using Dormant.World;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    /// <summary>
    /// The First Nightmare, beat by beat (Docs/FirstNightmare_Story_Prompt.md, section 5).
    /// Every beat: an id, its act, the objective shown, whether it is a checkpoint, where the player stands when the
    /// story restarts there, and a coroutine with the beat's content.
    ///
    /// Day 1: the full skeleton. Each beat already sets its objective and records its Fate, but the set pieces are
    /// stand-ins (walk to a point, a choice box) until their days in the plan replace them.
    /// All dialogue is original writing.
    /// </summary>
    public static partial class StoryScript
    {
        static StoryDirector D;
        const string Me = N.Player;

        public static void Build(StoryDirector d, List<StoryDirector.Beat> beats)
        {
            D = d;
            beats.Clear();
            void B(string id, int act, string objective, bool checkpoint, string spawn, System.Func<IEnumerator> run) =>
                beats.Add(new StoryDirector.Beat { id = id, act = act, objective = objective, checkpoint = checkpoint, spawn = spawn, run = run });

            // Four acts with intermediate checkpoints. Keep the existing IDs where saves already reference them.
            B("a1-march", 1, "Follow the caravan through the snow", true, "MarchStart", CaravanMarch);
            B("a2-attack", 2, "Defend the caravan", true, "Platform", CaravanFight);
            B("a2-watch", 2, "Keep watch above the caravan", true, "Alcove", A4Watch);
            B("a2-pass", 2, "Climb the eastern road", true, "Alcove", Pass);
            B("a2-blood", 2, "Follow the trail of blood", true, "SideEast", BloodTrail);
            B("a3-refuge", 3, "Defend the terrace", true, "CaveInside", LastStand);
            B("a3-oath", 3, "Face the knight", true, "CaveInside", A6Hero);
            B("a3-ascent", 3, "Climb the summit stairs", true, "CaveInside", Ascent);
            B("a7-king", 4, "Defeat the Mountain King", true, "HallCentre", Finale);
        }



        static StoryStage.PlatformInfo Shelter()
        {
            var pf = StoryStage.Platform(null);
            Physics.SyncTransforms();
            StoryStage.Bonfire(pf.fire, "Platform", "Caravan's Fire");
            StoryFlags.Set("unchained");
            SetPlayerCombat(true);
            return pf;
        }



        static IEnumerator Refuge()
        {
            var at = StoryStage.Ground(new Vector3(24,80,-10));
            var start = D.Player.position;
            D.FaceToward(at);
            var vet = StoryActor.Spawn(N.Veteran, ActorLook.Veteran, at, Quaternion.LookRotation(start-at).eulerAngles.y);
            D.Track(vet.gameObject);
            vet.Collapse();
            StoryUI.SetObjective("Choose a reward before entering the temple");
            int pick = 0;
            yield return StoryUI.Choose("The wounded veteran offers his silver bell. The King hunts by sound.",new[]{
                StoryUI.Opt("Tend his wounds and take the bell to stun the King"),
                StoryUI.Opt("Leave the bell and take two healing draughts")
            }, i => pick = i);
            StoryFlags.Clear("bell-used");
            if (pick == 0)
            {
                StoryFlags.Set("bell");
                FateLedger.Add("veteran-mercy");
                StoryUI.Bark(N.Veteran,"Ring it, then run. He'll charge the sound.");
            }
            else
            {
                StoryFlags.Clear("bell");
                D.Player.GetComponent<Dormant.Player.PlayerInventory>().AddConsumable("healing_draught",2);
                StoryUI.Bark(Me,"(Two draughts. Enough to reach the altar.)");
            }
            D.PlayerHealth.Heal(D.PlayerHealth.Max);
            yield return new WaitForSeconds(2);
        }

        static IEnumerator Finale()
        {
            yield return A7King();
            yield return A8Appraisal();
        }
        static MarchLine _march;
        public static MarchLine March => _march;

        static IEnumerator A1March()
        {
            _march = MarchLine.Build(D);
            var m = _march;
            m.ChainPlayer(true);
            D.Teleport(m.At(m.PlayerS), Mathf.Atan2(m.TangentAt(m.PlayerS).x, m.TangentAt(m.PlayerS).z) * Mathf.Rad2Deg);
            StoryFlags.SetInt("berries", 0);

            m.At(5f, () => D.StartCoroutine(SpellIntro()));
            m.At(24f, () => D.StartCoroutine(Whipped(m)));
            m.At(56f, () => D.StartCoroutine(Chasm(m)));
            m.At(66f, () => D.StartCoroutine(BloodbaneAppears(m)));
            m.At(118f, () => D.StartCoroutine(HeroLooksUp(m)));
            m.At(160f, () => StoryUI.Bark(Me, "(The road widens ahead. A shelf of stone over the dark... I know that shelf.)"));

            yield return StoryUI.Say(Me, "(Chains. Snow. A road climbing into the dark... I have seen this road before. In a dream of bones.)");
            while (!m.Arrived)
            {
                if (StoryFlags.Has("bloodbane-seen")) StoryUI.SetEye(m.PlayerWatched(out _) ? 2 : 1);
                yield return null;
            }
            StoryUI.SetEye(0);
            m.moving = false;
        }

        static IEnumerator SpellIntro()
        {
            yield return StoryUI.SpellAndWait("First Trial. Aspirant, the Spell is watching.");
            yield return StoryUI.SpellAndWait($"Aspect: {N.TempleSlave}.  Rank: Dormant.",
                "A slave bound to the temple of a god no one prays to anymore.");
            yield return StoryUI.SpellAndWait($"[{N.AttrFated}]  Unlikely things gather around you.",
                $"[{N.AttrDivinity}]  Something divine once touched your soul. It has not let go.",
                $"[{N.AttrShadows}]  The dark knows you. You see within it.");
            yield return StoryUI.Say(Me, "(A slave. Of course. ...But I can see in the dark as if it were dusk.)");
        }

        static IEnumerator Whipped(MarchLine m)
        {
            // the cold takes Nael's legs for a moment: he goes down and drags the chain
            var v = PlayerSlaveVisual.Instance;
            m.moving = false;                       // the whole line halts while he is down: he stays where he fell, then walks on from there
            if (v != null) v.Act("Hit");
            D.LockControl(true);
            StoryUI.Bark(N.BroadShoulders, "Hey! Get up, you're pulling my arms out!");
            yield return new WaitForSeconds(0.7f);
            if (m.Veteran != null)
            {
                m.Release(m.Veteran);
                yield return StoryStage.Walk(m.Veteran, D.Player.position - m.OutwardAt(m.PlayerS) * 1.4f - m.TangentAt(m.PlayerS) * 0.6f, 3.2f, D.Player.position - m.Veteran.transform.position);
                m.Veteran.Act("Throw");
                yield return new WaitForSeconds(0.55f);
            }
            Dormant.World.CameraShake.Shake(0.25f, 0.25f);
            StoryUI.Flash(new Color(0.6f, 0.05f, 0.05f, 0.5f), 0.6f);
            if (D.PlayerHealth.Current > 1) D.PlayerHealth.TakeDamage(1, m.Veteran != null ? m.Veteran.gameObject : null);
            if (v != null) v.Act("Hit");
            yield return new WaitForSeconds(1.2f);   // let him get up before the line moves again
            D.LockControl(false);
            m.moving = true;
            yield return StoryUI.Say(N.Veteran, "Up! Crawl if you have to, temple rat, but you keep walking.");
            if (m.Veteran != null) m.Unrelease(m.Veteran);
            yield return StoryUI.Say(N.BroadShoulders, "Ha. He won't see sunrise anyway. The mountain will take him for free.");
        }

        /// <summary>The mountain takes a man: a boulder comes down the slope, across the road and over the edge, and he goes with it. The line never stops.</summary>
        static IEnumerator Chasm(MarchLine m)
        {
            int i = m.PlayerIndex - 4;
            var victim = i >= 0 && i < m.line.Count ? m.line[i] : null;
            if (victim == null) yield break;
            Vector3 o = m.OutwardAt(m.PlayerS);
            StoryUI.Bark("", "(stones rattle down from the dark above the road)");
            for (int k = 0; k < 3; k++)
            {
                D.StartCoroutine(StoryRocks.Roll(D.Player.position + m.TangentAt(m.PlayerS) * (3f + 2.5f * k), o, 9f, Random.Range(0.25f, 0.45f), 8f, true, null));
                Dormant.World.CameraShake.Shake(0.03f + 0.02f * k, 0.25f);
                yield return new WaitForSeconds(0.35f);
            }
            StoryUI.Bark(N.Soldier, "Rocks! Heads down!");
            // where he will be when the boulder crosses the road: the line keeps walking
            Vector3 hit = victim.transform.position + m.TangentAt(m.PlayerS) * (m.pace * 1.5f);
            D.FaceToward(hit - o * 2f + Vector3.up);
            bool struck = false;
            D.StartCoroutine(StoryRocks.Roll(StoryStage.Ground(hit), o, 13f, 2.3f, 11f, true, p =>
            {
                struck = true;
                m.Release(victim);
                victim.transform.position = StoryStage.Ground(new Vector3(p.x, victim.transform.position.y, p.z)) + o * 0.9f;
                StoryRagdoll.Make(victim, o * 9.5f + Vector3.up * 2.6f);
                Dormant.World.CameraShake.Shake(0.35f, 0.4f);
                Dormant.Audio.GameAudio.PlayAt("Flesh_1", p, 1f, 50f); Dormant.Audio.GameAudio.PlayAt("Gasp_0", p, 1f, 50f);
            }));
            for (float t = 0f; t < 4f && !struck; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(1.1f);
            StoryUI.Bark("", "(a scream, falling away into the dark)");
            yield return new WaitForSeconds(1.4f);
            StoryUI.Bark(N.Soldier, "Keep moving! Don't look down!");
            yield return new WaitForSeconds(1.8f);
            yield return StoryUI.Say(Me, "(Nobody even turned their head.)");
            if (victim != null) victim.gameObject.SetActive(false);
        }

        static IEnumerator BloodbaneAppears(MarchLine m)
        {
            var bushes = StoryStage.Bloodbane(m, m.PlayerS + 3f, m.PlayerS + 95f, 7);
            StoryFlags.Set("bloodbane-seen");
            foreach (var bush in bushes)
            {
                var b = bush;
                StoryInteractable.Add(b, $"Palm the {N.Bloodbane} berries", 2.1f, () => D.StartCoroutine(PalmBerries(m, b)),
                    () => StoryFlags.Get("berries") < 6 && D.CurrentBeat == "a1-march", 1);
            }
            yield return new WaitForSeconds(1.5f);
            if (m.Shifty != null) m.Shifty.Act("Lunge");
            yield return StoryUI.Talk(N.Shifty, "Berries! Red as rubies, right there in the snow-",
                N.Scholar, $"Don't. That is {N.Bloodbane}. It grows where blood soaks the ground. A few of those and your heart stops.",
                N.Shifty, "...Curse this mountain. Curse all of it.");
            UpdateBerryObjective();
        }

        static void UpdateBerryObjective()
        {
            int n = StoryFlags.Get("berries");
            StoryUI.SetObjective($"Keep pace with the line\n<size=19><color=#8C78AA>Optional: palm {N.Bloodbane} berries without being seen  ({n}/6)</color></size>");
        }

        static IEnumerator PalmBerries(MarchLine m, GameObject bush)
        {
            if (bush == null) yield break;
            if (m.PlayerWatched(out var by))
            {
                // caught
                if (by != null) by.Act("Throw");
                Dormant.World.CameraShake.Shake(0.2f, 0.2f);
                StoryUI.Flash(new Color(0.6f, 0.05f, 0.05f, 0.45f), 0.5f);
                if (D.PlayerHealth.Current > 1) D.PlayerHealth.TakeDamage(1, by != null ? by.gameObject : null);
                StoryFlags.SetInt("berries", 0);
                UpdateBerryObjective();
                yield return StoryUI.Say(by != null ? by.displayName : N.Soldier, "Drop them! Poison yourself on your own time, rat. You're property until the pass.");
                yield break;
            }
            int got = Mathf.Min(6, StoryFlags.Get("berries") + 2);
            StoryFlags.SetInt("berries", got);
            foreach (Transform t in bush.transform) if (t.name == "Berry") t.gameObject.SetActive(false);
            var it = bush.GetComponent<StoryInteractable>(); if (it != null) Object.Destroy(it);
            Dormant.Audio.SceneAudioDirector.PlayUi();
            UpdateBerryObjective();
            StoryUI.Bark(Me, got >= 6 ? "(Enough. Hidden in the rags at my wrist.)" : "(Nobody saw. Into my sleeve.)");
        }

        static IEnumerator HeroLooksUp(MarchLine m)
        {
            var h = m.Hero; if (h == null) yield break;
            m.Release(h);
            Vector3 peak = new Vector3(0f, h.transform.position.y, 110f);
            float t = 0f;
            while (t < 5.5f)
            {
                t += Time.deltaTime;
                Vector3 f = peak - h.transform.position; f.y = 0f;
                h.transform.rotation = Quaternion.RotateTowards(h.transform.rotation, Quaternion.LookRotation(f), 120f * Time.deltaTime);
                if (Mathf.Abs(t - 1.5f) < Time.deltaTime) StoryUI.Bark(N.Soldier, "Sir? Something up there?");
                if (Mathf.Abs(t - 4f) < Time.deltaTime) StoryUI.Bark(N.Hero, "...No. Keep them moving. I want them off this road before full dark.");
                yield return null;
            }
            m.Unrelease(h);
        }

        static IEnumerator A1Camp()
        {
            var m = _march;
            PlaceCamp(m, false);
            yield return new WaitForSeconds(4f);
            yield return StoryUI.Say(N.Soldier, "Water and bread. Make it last. It's all you get till the pass.");
            int pick = 0;
            yield return StoryUI.Choose("Your ration: a sip of icy water, a heel of mouldy bread", new[]
            {
                StoryUI.Opt("Eat it"),
                StoryUI.Opt($"Give it to {N.Shifty}"),
                StoryUI.Opt($"Give it to {N.BroadShoulders}"),
            }, i => pick = i);
            if (pick == 0) StoryUI.Bark(Me, "(It tastes of nothing. It's still the best thing all day.)");
            if (pick == 1) { StoryFlags.Set("shifty-trust"); StoryUI.Bark(N.Shifty, "...Huh. I'll remember that, boy. Maybe."); }
            if (pick == 2) StoryUI.Bark(N.BroadShoulders, "Ha! Smart rat. Keep feeding me and I'll let you live till morning.");
            yield return new WaitForSeconds(2.5f);

            // déjà vu: the bones from the vision, over the real snow
            yield return VisionFlash(m);
            yield return StoryUI.Say(Me, "(The bones in my dream lay right here. Tonight, everyone in this circle dies.)");
            yield return StoryUI.Choose("Say something?", new[]
            {
                StoryUI.Opt($"Warn {N.Scholar}: stay near the rock wall tonight"),
                StoryUI.Opt("Keep it to yourself"),
            }, i => pick = i);
            if (pick == 0)
            {
                yield return StoryUI.Say(N.Scholar, "...You say it as if you've already seen it. Very well. The rock it is.");
                FateLedger.Add("warned");
                StoryFlags.Set("warned");
            }
            yield return new WaitForSeconds(1.5f);
            yield return StoryUI.Say(Me, "(Thunder? No. Something above us, coming down the mountain.)");
        }

        static Quaternion WagonFix(MarchLine m)
        {
            var src = GameObject.Find("Level_WinterMountain/Camp_Caravan/CoveredWagon");
            var box = src != null ? src.GetComponent<BoxCollider>() : null;
            return box != null && box.size.x > box.size.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
        }

        static IEnumerator MoveWagon(Transform w, Vector3 to, Quaternion rot, float seconds)
        {
            Vector3 a = w.position; Quaternion ra = w.rotation;
            to = StoryStage.Ground(to);
            for (float t = 0f; t < 1f && w != null; t += Time.deltaTime / seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                w.position = Vector3.Lerp(a, to, k); w.rotation = Quaternion.Slerp(ra, rot, k);
                yield return null;
            }
        }

        static IEnumerator VisionFlash(MarchLine m)
        {
            StoryUI.Flash(new Color(0.85f, 0.88f, 1f, 0.75f), 1.6f);
            var bones = new GameObject("VisionBones");
            D.Track(bones);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.86f, 0.84f, 0.8f) };
            Vector3 c = D.Player.position;
            for (int i = 0; i < 26; i++)
            {
                var b = GameObject.CreatePrimitive(i % 4 == 0 ? PrimitiveType.Sphere : PrimitiveType.Capsule);
                Object.Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(bones.transform, false);
                Vector3 p = c + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f));
                b.transform.position = StoryStage.Ground(p) + Vector3.up * 0.05f;
                b.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                b.transform.localScale = i % 4 == 0 ? Vector3.one * 0.22f : new Vector3(0.06f, Random.Range(0.18f, 0.4f), 0.06f);
                b.GetComponent<Renderer>().sharedMaterial = mat;
            }
            yield return new WaitForSeconds(1.4f);
            Object.Destroy(bones);
        }

        // =====================================================================================================
        // The camp (end of Act 1, all of Act 2): where everyone stands around the fire on the stone platform
        // =====================================================================================================
        static Dormant.World.Campfire _bonfire;

        /// <summary>Restarting at an Act 2 checkpoint: rebuild the caravan already settled in camp.</summary>
        static void EnsureCamp()
        {
            if (_march != null) return;
            _march = MarchLine.Build(D);
            _march.ChainPlayer(true);
            _march.SetHead(_march.Length - 4.5f);
            PlaceCamp(_march, true);
            if (D.CurrentBeat != "a2-attack") Aftermath(_march);
            if (D.CurrentBeat.StartsWith("a3"))            // after the gambit: the wagon is at the bottom of the chasm
            {
                if (_march.Wagon != null) _march.Wagon.gameObject.SetActive(false);
                StoryFlags.Set("unchained");
            }
        }

        static void PlaceCamp(MarchLine m, bool instant)
        {
            var pf = StoryStage.Platform(m);
            Physics.SyncTransforms();          // the shelf's colliders must exist for the ground probes below, this very frame
            if (_bonfire == null) _bonfire = StoryStage.Bonfire(pf.fire, "Platform", "Caravan's Fire");
            if (m == null) return;
            m.ReleaseAll();
            Quaternion wagonRot = Quaternion.LookRotation(pf.along) * Quaternion.Euler(0f, 90f, 0f) * WagonFix(m);
            if (m.Wagon != null)
            {
                if (instant) { m.Wagon.position = StoryStage.Ground(pf.wagonSpot); m.Wagon.rotation = wagonRot; }
                else D.StartCoroutine(MoveWagon(m.Wagon, pf.wagonSpot, wagonRot, 4f));
            }
            for (int i = 0; i < m.Oxen.Count; i++) m.Oxen[i].position = StoryStage.Ground(pf.centre + pf.along * (12f + i * 1.6f) - pf.outward * 1.6f);
            int n = 0;
            foreach (var a in m.line)
            {
                if (a == null || a.Dead || !a.gameObject.activeSelf) continue;
                float ang = (n * 47f) * Mathf.Deg2Rad; float r = n % 2 == 0 ? 2.6f : 3.8f;
                Vector3 to = pf.fire + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                Place(a, to, pf.fire - to, instant, 1.2f);
                n++;
            }
            Vector3 cold = StoryStage.Ground(pf.fire - pf.along * 4.9f - pf.outward * 1.2f);
            m.anchor = cold;
            int k = 0;
            foreach (var sld in m.soldiers)
            {
                Vector3 post = pf.fire + Quaternion.Euler(0f, k * 72f + 20f, 0f) * pf.along * 7.5f;
                Place(sld, post, pf.fire - post, instant, 1.4f);
                k++;
            }
            Place(m.Veteran, pf.fire + pf.outward * 1.8f + pf.along * 1.5f, -pf.outward, instant, 1.4f);
            Place(m.Hero, pf.centre + pf.along * 4f - pf.outward * 1.5f, -pf.outward, instant, 1.4f);
            if (instant) D.Teleport(cold, Mathf.Atan2(pf.along.x, pf.along.z) * Mathf.Rad2Deg);
        }

        static void Place(StoryActor a, Vector3 to, Vector3 face, bool instant, float speed)
        {
            if (a == null) return;
            if (instant)
            {
                a.transform.position = StoryStage.Ground(to);
                face.y = 0f; if (face.sqrMagnitude > 0.01f) a.transform.rotation = Quaternion.LookRotation(face);
            }
            else D.StartCoroutine(StoryStage.Walk(a, to, speed, face));
        }

        // =====================================================================================================
        // Act 2 - the fall of the caravan
        // =====================================================================================================
        static StoryKing _king;
        static LarvaBrain _firstLarva;
        static readonly List<LarvaBrain> _larvae = new List<LarvaBrain>();

        static Vector3 KingSpot(StoryStage.PlatformInfo pf) => StoryStage.Ground(pf.centre + pf.outward * 6.2f + pf.along * 3.5f);

        static IEnumerator A2Attack()
        {
            EnsureCamp();
            var m = _march; var pf = StoryStage.Platform(m);
            _larvae.Clear();
            _corpses.Clear();
            m.SetCombat(false);
            m.talkOpen = false;

            // ice and rock come down the mountain
            D.StartCoroutine(Rockfall(m, pf, 6.5f));
            StoryUI.Bark(N.Veteran, "Rockfall! Get them against the wall, move!");
            yield return new WaitForSeconds(3.2f);

            // the tyrant lands between the caravan and the cliff wall
            Vector3 land = StoryStage.Ground(pf.centre - pf.outward * 0.5f + pf.along * 3f);
            _king = StoryKing.Spawn(land + Vector3.up * 30f, Mathf.Atan2(pf.outward.x, pf.outward.z) * Mathf.Rad2Deg);
            D.Track(_king.gameObject);
            D.FaceToward(land);
            yield return _king.Land(land);
            foreach (var a in Nameless(m)) D.StartCoroutine(Cower(a, pf));
            if (m.Veteran != null) D.StartCoroutine(Cower(m.Veteran, pf));
            StoryUI.Bark("", "(silence, for a heartbeat)");
            yield return new WaitForSeconds(1.2f);
            _king.Listen(pf.fire);
            yield return StoryUI.Say(Me, "(Five milky eyes. Four arms. That isn't a beast... that is a tyrant. In a First Nightmare?)");

            // it tears into the soldiers first
            foreach (var sld in m.soldiers)
            {
                if (sld == null || sld.Dead) continue;
                yield return _king.Swipe(sld.transform.position, Random.value < 0.5f ? "Rake_L" : "Rake_R");
                sld.Die(); _corpses.Add(sld);
                if (_corpses.Count >= 2) break;
            }

            // then into the line, where Nael is chained
            var bs = m.BroadShoulders;
            Vector3 pp = D.Player.position;
            D.StartCoroutine(_king.WalkTo(pp + (pf.fire - pp).normalized * -2.8f, 3.2f));
            yield return new WaitForSeconds(0.9f);
            Time.timeScale = 0.35f;
            int pick = 1;
            yield return StoryUI.Choose("The claws come down on the line", new[]
            {
                StoryUI.Opt($"Pull {N.BroadShoulders} in front of you"),
                StoryUI.Opt("Throw yourself down"),
            }, i => pick = i, 3f * 0.35f, 1);
            Time.timeScale = 1f;
            Debug.Log($"[Story] claws choice={pick} bs={(bs != null)} hp={D.PlayerHealth.Current}");
            D.StartCoroutine(_king.Swipe(pp, "Rake_R"));
            yield return new WaitForSeconds(0.55f);
            if (bs != null && pick == 0)
            {
                bs.transform.position = StoryStage.Ground(pp + (_king.transform.position - pp).normalized * 0.8f);
                FateLedger.Add("shield");
            }
            else if (D.PlayerHealth.Current > 2) D.PlayerHealth.TakeDamage(2, _king.gameObject);
            if (bs != null) bs.Die();
            StoryUI.Flash(new Color(0.5f, 0.02f, 0.02f, 0.55f), 0.8f);
            D.StartCoroutine(_king.WalkTo(StoryStage.Ground(pf.centre + pf.along * 6f), 2.4f));

            // the corpse chained to him starts to move
            yield return new WaitForSeconds(1.6f);
            yield return StoryUI.Say(Me, $"({N.BroadShoulders} is dead. And he is... moving. Bones coming out through his back -)");
            Vector3 lp = bs != null ? bs.transform.position : pp + D.Player.forward * 1.5f;
            if (bs != null) bs.gameObject.SetActive(false);
            _firstLarva = SpawnLarva(lp, 40);
            _firstLarva.speed = 2.2f; _firstLarva.windup = 0.85f; _firstLarva.cooldown = 2.2f;
            m.SetCombat(true);
            StoryUI.SetObjective("Kill the larva - when it is hurt, strangle it with your chain (E)");
            StoryInteractable.Add(_firstLarva.gameObject, "Strangle it with the chain", 2.4f, () => D.StartCoroutine(Strangle(_firstLarva)),
                () => _firstLarva != null && _firstLarva.CanBeStrangled, 2).offset = Vector3.up;
            D.StartCoroutine(Slaughter(m));
            while (_firstLarva != null && !_firstLarva.Dead) yield return null;
            if (StoryFlags.Has("strangled")) FateLedger.Add("first-larva");
            yield return new WaitForSeconds(1f);
        }

        static readonly List<StoryActor> _corpses = new List<StoryActor>();

        /// <summary>The nameless slaves in the line (not Nael's three neighbours).</summary>
        static IEnumerable<StoryActor> Nameless(MarchLine m)
        {
            foreach (var a in m.line)
                if (a != null && a != m.BroadShoulders && a != m.Shifty && a != m.Scholar) yield return a;
        }

        /// <summary>The slaves who aren't fighting press themselves against the cliff and cover their heads.</summary>
        static IEnumerator Cower(StoryActor a, StoryStage.PlatformInfo pf)
        {
            if (a == null || a.Dead) yield break;
            Vector3 p = a.transform.position;
            Vector3 wall = StoryStage.Ground(new Vector3(p.x, 0f, p.z) - pf.outward * Random.Range(2.5f, 4f) + pf.along * Random.Range(-2f, 2f));
            yield return StoryStage.Walk(a, wall, Random.Range(2.6f, 3.6f), pf.outward);
            while (a != null && !a.Dead) { a.Act("Block"); yield return new WaitForSeconds(Random.Range(1.6f, 3.2f)); }
        }

        /// <summary>What the platform looks like once the tyrant has been through it (resuming after the attack).</summary>
        static void Aftermath(MarchLine m)
        {
            foreach (var sld in m.soldiers) if (sld != null && !sld.Dead) { sld.Die(); if (!_corpses.Contains(sld)) _corpses.Add(sld); }
            foreach (var a in Nameless(m)) if (!a.Dead) { a.Die(); if (!_corpses.Contains(a)) _corpses.Add(a); }
            if (m.BroadShoulders != null) m.BroadShoulders.gameObject.SetActive(false);
            if (!StoryFlags.Has("shifty-alive") && StoryFlags.Has("unchained") && m.Shifty != null && !m.Shifty.Dead) m.Shifty.Die();
            if (!StoryFlags.Has("scholar-alive") && StoryFlags.Has("unchained") && m.Scholar != null && !m.Scholar.Dead) m.Scholar.Die();
            foreach (var a in new[] { m.Shifty, m.Scholar })
                if (a != null && a.Hands != null && StoryFlags.Has(a == m.Shifty ? "shifty-alive" : "scholar-alive")) a.Hands.chained = false;
        }

        /// <summary>While Nael fights for his life the tyrant works through the cowering line, one by one.</summary>
        static IEnumerator Slaughter(MarchLine m)
        {
            string[] screams = { "No - please -", "Run! RUN!", "Gods, gods, gods...", "It's coming back!" };
            int n = 0;
            while (_king != null)
            {
                StoryActor victim = null;
                foreach (var a in Nameless(m)) if (!a.Dead) { victim = a; if (Random.value < 0.4f) break; }
                if (victim == null) yield break;
                yield return _king.WalkTo(victim.transform.position + (_king.transform.position - victim.transform.position).normalized * 2.4f, 2.6f);
                if (victim == null || victim.Dead) continue;
                yield return _king.Swipe(victim.transform.position, Random.value < 0.5f ? "Rake_L" : "Rake_R");
                if (victim == null) continue;
                victim.Die(); _corpses.Add(victim);
                StoryUI.Bark("Slave", screams[n++ % screams.Length]);
                yield return new WaitForSeconds(Random.Range(2.5f, 4.5f));
            }
        }

        static LarvaBrain SpawnLarva(Vector3 at, int hp)
        {
            var body = StoryActor.Spawn(N.Larva, ActorLook.Slave, StoryStage.Ground(at), Random.Range(0f, 360f));
            D.Track(body.gameObject);
            var l = LarvaBrain.Make(body, hp);
            _larvae.Add(l);
            return l;
        }

        static IEnumerator Strangle(LarvaBrain l)
        {
            if (l == null || l.Dead) yield break;
            l.Held = true;
            D.LockControl(true);
            StoryUI.Bark(N.Scholar, "The chain - pull, pull with him!");
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                StoryUI.Meter("Strangle", t / 2.2f);
                if (l != null) l.transform.position = Vector3.Lerp(l.transform.position, D.Player.position + D.Player.forward * 0.6f, Time.deltaTime * 6f);
                Dormant.World.CameraShake.Shake(0.02f, 0.1f);
                yield return null;
            }
            StoryUI.Meter("", -1f);
            StoryFlags.Set("strangled");
            if (l != null && !l.Dead) l.Health.TakeDamage(9999, D.Player.gameObject);
            D.LockControl(false);
        }

        static IEnumerator Rockfall(MarchLine m, StoryStage.PlatformInfo pf, float seconds)
        {
            var rock = StoryStage.RockMaterial();
            var dark = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.02f, 0.02f, 0.03f) };
            // a warning first: the mountain groans, dust and small stones trickle down the slope, then the rocks come off the cliff above the road
            StoryUI.Bark("", "(a groan from the mountain above... small stones are rattling down)");
            for (float w = 0f; w < 2.4f; w += Time.deltaTime) { Dormant.World.CameraShake.Shake(0.015f + w * 0.01f, 0.1f); yield return null; }
            float end = Time.time + seconds;
            int killed = 0; _rockHitPlayer = false;
            while (Time.time < end)
            {
                Vector3 at = StoryStage.Ground(pf.fire + pf.along * Random.Range(-10f, 10f) + pf.outward * Random.Range(-2f, 4f)); float size = Random.Range(0.6f, 1.7f);
                D.StartCoroutine(StoryRocks.Roll(at, pf.outward, 14f, size, Random.Range(8f, 11f), Random.value < 0.6f, p =>
                {
                    if (!_rockHitPlayer && D.Player != null && (D.Player.position - p).magnitude < size + 0.7f && D.PlayerHealth.Current > 1) { _rockHitPlayer = true; D.PlayerHealth.TakeDamage(1, D.gameObject); }
                    if (m == null || killed >= 2) return;
                    foreach (var a in m.line)
                        if (a != null && !a.Dead && a.gameObject.activeSelf && a != m.BroadShoulders && a != m.Shifty && a != m.Scholar && (a.transform.position - p).magnitude < size + 0.8f)
                        { StoryRagdoll.Make(a, pf.outward * 6f + Vector3.up * 2f); _corpses.Add(a); killed++; break; }
                }));
                yield return new WaitForSeconds(Random.Range(0.3f, 0.6f));
            }
        }

        static bool _rockHitPlayer;

        static IEnumerator A2Free()
        {
            EnsureCamp();
            var m = _march; var pf = StoryStage.Platform(m);
            m.talkOpen = false;
            if (_king == null)
            {
                _king = StoryKing.Spawn(StoryStage.Ground(pf.centre + pf.along * 6f), 0f);
                D.Track(_king.gameObject);
            }
            m.SetCombat(true);
            // more of the dead get up
            var risen = new List<LarvaBrain>();
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = pf.fire + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                StoryActor body = null;
                foreach (var c in _corpses) if (c != null && c.gameObject.activeSelf && c != m.Veteran && !m.soldiers.Contains(c)) { body = c; break; }
                if (body != null) { at = body.transform.position; body.gameObject.SetActive(false); }
                var l = SpawnLarva(at, 30); l.Held = true; risen.Add(l);
            }
            StoryUI.Bark(Me, "(The dead are getting up. All of them.)");
            yield return new WaitForSeconds(1.2f);

            // the young soldier cuts one down and holds the others
            var hero = m.Hero;
            if (hero != null)
            {
                yield return StoryStage.Walk(hero, risen[0].transform.position + (pf.fire - risen[0].transform.position).normalized * 1.2f, 4.5f, risen[0].transform.position - hero.transform.position);
                hero.Act("Lunge");
                yield return new WaitForSeconds(0.4f);
                risen[0].Health.TakeDamage(9999, hero.gameObject);
                // the key, thrown in an arc
                yield return StoryUI.Say(N.Hero, "You! Boy! Catch - and save yourself!");
                hero.Act("Throw");
                yield return ThrowKey(hero.transform.position + Vector3.up * 1.5f, D.Player.position + D.Player.forward * 1.2f);
                D.StartCoroutine(HeroHolds(hero, risen[1], risen[2]));
            }
            else yield return ThrowKey(D.Player.position + Vector3.up * 3f, D.Player.position + D.Player.forward * 1.2f);

            StoryUI.SetObjective("Free yourself");
            yield return D.WaitUntil(() => StoryFlags.Has("unchained"));

            // Shifty and Scholar are still chained
            StoryUI.SetObjective($"Free {N.Shifty} and {N.Scholar}?");
            if (m.Shifty != null) StoryInteractable.Add(m.Shifty.gameObject, $"Unlock {N.Shifty}'s chains", 2.2f, () => Free(m.Shifty, "shifty"), () => !StoryFlags.Has("shifty-alive")).offset = Vector3.up;
            if (m.Scholar != null) StoryInteractable.Add(m.Scholar.gameObject, $"Unlock {N.Scholar}'s chains", 2.2f, () => Free(m.Scholar, "scholar"), () => !StoryFlags.Has("scholar-alive")).offset = Vector3.up;
            yield return StoryUI.Say(N.Shifty, "The key! Boy, the key, get these off me!");
            // one of the larvae breaks away from the soldier and comes for Nael
            if (risen.Count > 2 && risen[2] != null && !risen[2].Dead) risen[2].Held = false;
            float limit = Time.time + 25f;
            while (Time.time < limit && !(StoryFlags.Has("shifty-alive") && StoryFlags.Has("scholar-alive"))) yield return null;
            if (!StoryFlags.Has("shifty-alive") && m.Shifty != null) { m.Shifty.Die(); StoryUI.Bark(N.Shifty, "No - no, no -"); }
            if (!StoryFlags.Has("scholar-alive") && m.Scholar != null) m.Scholar.Die();
            if (StoryFlags.Has("shifty-alive")) FateLedger.Add("freed-shifty");
            if (StoryFlags.Has("scholar-alive")) FateLedger.Add("freed-scholar");

            StoryUI.SetObjective("");
            // decide
            bool both = StoryFlags.Has("shifty-alive") && StoryFlags.Has("scholar-alive");
            if (StoryFlags.Has("shifty-alive")) yield return StoryUI.Say(N.Shifty, "Run! Down the road, now, while it's eating!");
            if (StoryFlags.Has("scholar-alive")) yield return StoryUI.Say(N.Scholar, "Down the road we freeze before dawn. The fire is the only thing keeping us alive.");
            int pick = 0;
            while (true)
            {
                yield return StoryUI.Choose("What now?", new[]
                {
                    StoryUI.Opt("Run down the road"),
                    StoryUI.Opt("Hide by the fire"),
                    StoryUI.Opt("Fight it"),
                }, i => pick = i);
                if (pick == 0)
                {
                    StoryUI.Bark(Me, "(Run where? It heard the chains. It hears everything.)");
                    yield return _king.Face(D.Player.position);
                    _king.Play("Alert");
                    yield return StoryUI.Say(Me, "(The road down is the road the dead took. Not that way.)");
                    continue;
                }
                if (pick == 1)
                {
                    yield return StoryUI.Say(Me, "(Hide... and wait for it to finish the others, and then come for the fire. No.)");
                    continue;
                }
                break;
            }
            yield return StoryUI.Say(Me, "(It can't be killed with a sword. But it can fall. Everything can fall.)");
            Aftermath(m);
        }

        static void Free(StoryActor who, string id)
        {
            StoryFlags.Set(id + "-alive");
            if (who != null && who.Hands != null) who.Hands.chained = false;
            Dormant.Audio.SceneAudioDirector.PlayUi();
            StoryUI.Bark(who != null ? who.displayName : "", id == "shifty" ? "Ha! Free! ...Well, freer." : "...Thank you. I won't forget it.");
        }

        static IEnumerator ThrowKey(Vector3 from, Vector3 to)
        {
            to = StoryStage.Ground(to);
            var key = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(key.GetComponent<Collider>());
            key.name = "IronKey"; key.transform.localScale = new Vector3(0.06f, 0.02f, 0.18f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.45f, 0.48f) };
            mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(0.25f, 0.25f, 0.3f));
            key.GetComponent<Renderer>().sharedMaterial = mat;
            D.Track(key);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
            {
                key.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 2f + 0.05f);
                key.transform.Rotate(0f, 720f * Time.deltaTime, 0f);
                yield return null;
            }
            key.transform.position = to + Vector3.up * 0.05f;
            StoryInteractable.Add(key, "Pick up the key and unlock your shackles", 2.3f, () =>
            {
                StoryFlags.Set("unchained");
                if (_march != null) { _march.anchor = null; _march.ChainPlayer(false); _march.SetCombat(true); }
                Object.Destroy(key);
                StoryUI.Bark(Me, "(Off. My wrists are raw, but they are mine.)");
            });
        }

        static IEnumerator HeroHolds(StoryActor hero, LarvaBrain a, LarvaBrain b)
        {
            while (hero != null && !hero.Dead)
            {
                LarvaBrain t = a != null && !a.Dead && a.Held ? a : b != null && !b.Dead && b.Held ? b : null;
                if (t == null) yield break;
                Vector3 to = t.transform.position - hero.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) hero.transform.rotation = Quaternion.LookRotation(to);
                hero.Act(Random.value < 0.5f ? "Lunge" : "Block");
                yield return new WaitForSeconds(Random.Range(1.2f, 2f));
            }
        }

        // ------------------------------------------------------------------ the wagon gambit
        static IEnumerator A2Gambit()
        {
            EnsureCamp();
            var m = _march; var pf = StoryStage.Platform(m);
            m.talkOpen = false;
            StoryFlags.Set("unchained"); m.anchor = null; m.ChainPlayer(false);      // free on every route by now
            m.SetCombat(true);
            if (_king == null) { _king = StoryKing.Spawn(StoryStage.Ground(pf.centre + pf.along * 6f), 0f); D.Track(_king.gameObject); }
            foreach (var l in _larvae) if (l != null && !l.Dead) l.Held = true;
            var hero = m.Hero;
            bool helpers = StoryFlags.Has("shifty-alive") || StoryFlags.Has("scholar-alive");

            // the wagon's chain runs from its back axle to a dead slave's cuffs
            Vector3 wagonBack = m.Wagon != null ? m.Wagon.position - pf.outward * 2.4f + Vector3.up * 0.6f : pf.wagonSpot;
            Vector3 chainEnd = StoryStage.Ground(pf.wagonSpot - pf.along * 4.5f - pf.outward * 3.2f);
            var chainGo = new GameObject("WagonChain"); D.Track(chainGo);
            var chain = chainGo.AddComponent<LineRenderer>();
            chain.sharedMaterial = MarchLine.ChainMaterial(); chain.widthMultiplier = 0.06f; chain.textureMode = LineTextureMode.Tile;
            Vector3 loose = chainEnd;
            System.Func<Vector3> chainTip = () => loose;
            D.StartCoroutine(DrawChain(chain, () => m.Wagon != null ? m.Wagon.position - pf.outward * 2.4f + Vector3.up * 0.6f : wagonBack, () => chainTip()));
            var corpse = StoryActor.Spawn("Slave", ActorLook.Slave, chainEnd, 0f); D.Track(corpse.gameObject); corpse.Die();

            // 1 - the noose
            StoryUI.SetObjective("Follow the wagon's chain to its torn end");
            bool noose = false;
            StoryInteractable.Add(corpse.gameObject, "Relock the dead man's shackles round the chain - make a noose", 2.4f, () => D.StartCoroutine(MakeNoose(() => noose = true)), () => !noose, 2);
            yield return D.WaitUntil(() => noose);
            chainTip = () => D.Player.position + Vector3.up * 1f + D.Player.right * 0.3f;

            // 2 - the wedges
            Vector3 wedgeA = StoryStage.Ground(pf.wagonSpot - pf.along * 1.4f - pf.outward * 0.4f), wedgeB = StoryStage.Ground(pf.wagonSpot + pf.along * 1.4f - pf.outward * 0.4f);
            if (helpers)
            {
                StoryUI.SetObjective($"Send {N.Shifty} and {N.Scholar} to the wheel wedges");
                yield return StoryUI.Say(Me, "(Two wooden wedges hold the wagon on the edge. Pull them, and push, and it goes over.)");
                bool told = false;
                var who = StoryFlags.Has("scholar-alive") ? m.Scholar : m.Shifty;
                StoryInteractable.Add(who.gameObject, "\"The wedges. When I shout, pull them and push.\"", 3f, () => told = true, () => !told, 2).offset = Vector3.up;
                yield return D.WaitUntil(() => told);
                if (StoryFlags.Has("scholar-alive")) D.StartCoroutine(StoryStage.Walk(m.Scholar, wedgeA - pf.outward * 0.8f, 2.2f, pf.outward));
                if (StoryFlags.Has("shifty-alive")) D.StartCoroutine(StoryStage.Walk(m.Shifty, wedgeB - pf.outward * 0.8f, 2.2f, pf.outward));
                yield return StoryUI.Say(StoryFlags.Has("scholar-alive") ? N.Scholar : N.Shifty, "You're mad. ...On your shout, then.");
            }
            else yield return StoryUI.Say(Me, "(Nobody left to pull the wedges. I'll have to do all of it myself.)");

            // 3 - the young soldier draws its attention; the King fights him near the edge
            Vector3 zone = KingSpot(pf);
            var ring = Ring(zone, 2.2f, new Color(0.7f, 0.15f, 0.12f)); D.Track(ring);
            int attempt = 0;
            while (true)
            {
                attempt++;
                StoryUI.SetObjective("Wait for the King to step into the ring, then throw the noose (E)");
                if (hero != null)
                {
                    yield return StoryUI.Say(N.Hero, attempt == 1 ? "Over here, you blind abomination! Here!" : "Again! Look at me, beast!");
                    hero.Act("Throw");
                    D.StartCoroutine(Firebrand(hero.transform.position + Vector3.up * 1.5f, _king.transform.position + Vector3.up * 2.5f));
                }
                var duel = D.StartCoroutine(Duel(_king, hero, zone, pf));
                // 4 - the throw
                bool thrown = false, hit = false;
                var throwIt = StoryInteractable.Add(D.Player.gameObject, "Throw the noose", 12f, () =>
                {
                    thrown = true;
                    bool inZone = (_king.transform.position - zone).magnitude < 2.6f;
                    hit = inZone || Random.value < 0.5f;            // [Fated]: improbable things happen around him
                    if (!inZone && hit) StoryFlags.Set("fated-noose");
                }, () => !thrown && (_king.transform.position - D.Player.position).magnitude < 12f, 3);
                yield return D.WaitUntil(() => thrown);
                Object.Destroy(throwIt);
                Vector3 neck = _king.Head != null ? _king.Head.position : _king.transform.position + Vector3.up * 3f;
                yield return NooseFlight(chainTip(), hit ? neck : zone + pf.along * 2.5f, v => chainTip = () => v);
                if (!hit)
                {
                    yield return StoryUI.Say(Me, "(Missed! Pull it back, again -)");
                    chainTip = () => D.Player.position + Vector3.up * 1f;
                    D.StopCoroutine(duel);
                    continue;
                }
                if (StoryFlags.Has("fated-noose")) StoryUI.Bark(Me, "(It flinched - straight into the loop. Luck. Or something worse than luck.)");
                chainTip = () => _king.Head != null ? _king.Head.position : _king.transform.position + Vector3.up * 3f;
                D.StopCoroutine(duel);
                _king.Play("Stagger");

                // 5 - Now! the wedges and the push
                yield return StoryUI.Say(Me, "NOW!");
                if (helpers)
                {
                    if (m.Scholar != null && StoryFlags.Has("scholar-alive")) m.Scholar.Act("Throw");
                    if (m.Shifty != null && StoryFlags.Has("shifty-alive")) m.Shifty.Act("Throw");
                }
                else
                {
                    StoryUI.SetObjective("Kick out both wedges");
                    int pulled = 0;
                    var wa = new GameObject("WedgeA"); wa.transform.position = wedgeA; D.Track(wa);
                    var wb = new GameObject("WedgeB"); wb.transform.position = wedgeB; D.Track(wb);
                    StoryInteractable.Add(wa, "Kick out the wedge", 2f, () => { pulled++; Object.Destroy(wa); }, null, 2);
                    StoryInteractable.Add(wb, "Kick out the wedge", 2f, () => { pulled++; Object.Destroy(wb); }, null, 2);
                    float t0 = Time.time;
                    yield return D.WaitUntil(() => pulled >= 2 || Time.time - t0 > 15f);
                }
                StoryUI.SetObjective("Push the wagon over the edge! (mash E)");
                if (m.Wagon != null)          // shoulder to the wagon's back
                    D.Teleport(StoryStage.Ground(m.Wagon.position - pf.outward * 3.0f - pf.along * 1.5f), Mathf.Atan2(pf.outward.x, pf.outward.z) * Mathf.Rad2Deg);
                bool won = false;
                yield return Push(m, pf, hero, ok => won = ok);
                if (won) break;
                yield return StoryUI.Say(Me, "(The chain - it tore free! Again. Before it kills him.)");
                chainTip = () => D.Player.position + Vector3.up * 1f;
            }
            Object.Destroy(ring);

            // over the edge
            D.FaceToward(pf.edge);
            yield return WagonFalls(m, pf, () => chainTip());
            Object.Destroy(chainGo);
            FateLedger.Add("wagon-gambit");
            FateLedger.Add("survived-platform");
            foreach (var l in _larvae) if (l != null && !l.Dead) l.Health.TakeDamage(9999, null);
            yield return new WaitForSeconds(1.5f);
            StoryUI.SetObjective("");
            if (hero != null)
            {
                yield return StoryStage.Walk(hero, D.Player.position + D.Player.forward * 1.3f, 2f, D.Player.position - hero.transform.position);
                int pick = 0;
                yield return StoryUI.Choose($"{N.Hero} offers you his hand", new[] { StoryUI.Opt("Take it"), StoryUI.Opt("Get up on your own") }, i => pick = i);
                if (pick == 1) StoryFlags.Set("refused-hand");
                yield return StoryUI.Say(N.Hero, "Get to the fire before you freeze. All of you.");
                yield return StoryUI.Say(N.Hero, "At first light we go back down the mountain. Together. I'll answer for you until we're off it.");
            }
            yield return StoryUI.Say(Me, "(The Spell didn't say a word. When you kill something, it tells you. It said nothing at all.)");
            yield return StoryUI.Say(Me, "We can't go down. It isn't dead.");
        }

        static IEnumerator MakeNoose(System.Action done)
        {
            D.LockControl(true);
            for (float t = 0f; t < 2f; t += Time.deltaTime) { StoryUI.Meter("Making a noose", t / 2f); yield return null; }
            StoryUI.Meter("", -1f);
            D.LockControl(false);
            StoryUI.Bark(Me, "(A loop of chain, locked with a dead man's cuffs. A noose for a mountain.)");
            done();
        }

        static IEnumerator DrawChain(LineRenderer lr, System.Func<Vector3> a, System.Func<Vector3> b)
        {
            var pts = new List<Vector3>();
            while (lr != null)
            {
                pts.Clear();
                Vector3 pa = a(), pb = b();
                float d = (pb - pa).magnitude, len = 16f;
                float sag = d < len ? 0.5f * Mathf.Sqrt(len * len - d * d) * 0.3f : 0f;
                for (int i = 0; i <= 24; i++)
                {
                    float t = i / 24f;
                    Vector3 p = Vector3.Lerp(pa, pb, t) - Vector3.up * (sag * 4f * t * (1f - t));
                    float g = StoryStage.Ground(p).y + 0.04f;
                    if (p.y < g) p.y = g;
                    pts.Add(p);
                }
                lr.positionCount = pts.Count; lr.SetPositions(pts.ToArray());
                yield return null;
            }
        }

        static IEnumerator NooseFlight(Vector3 from, Vector3 to, System.Action<Vector3> setTip)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                setTip(Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2.5f);
                yield return null;
            }
            setTip(to);
        }

        static IEnumerator Duel(StoryKing king, StoryActor hero, Vector3 zone, StoryStage.PlatformInfo pf)
        {
            Vector3 beside = zone + pf.along * 3.2f - pf.outward * 1.2f;
            while (true)
            {
                // the King lurches into the ring and out of it while it fights
                yield return king.WalkTo(zone, 2.6f);
                if (hero != null) { yield return StoryStage.Walk(hero, zone - pf.outward * 2.8f, 3.5f, zone - hero.transform.position); hero.Act(Random.value < 0.5f ? "Lunge" : "Block"); }
                yield return king.Swipe(hero != null ? hero.transform.position : D.Player.position, Random.value < 0.5f ? "Rake_L" : "Rake_R");
                yield return new WaitForSeconds(Random.Range(0.8f, 1.6f));
                yield return king.WalkTo(beside, 2.2f);
                yield return king.Swipe(hero != null ? hero.transform.position : D.Player.position, "DoubleRake");
                // too close to it is deadly
                if (D.Player != null && (D.Player.position - king.transform.position).magnitude < 3f && D.PlayerHealth.Current > 1)
                    D.PlayerHealth.TakeDamage(2, king.gameObject);
                yield return new WaitForSeconds(Random.Range(0.6f, 1.2f));
            }
        }

        static IEnumerator Firebrand(Vector3 from, Vector3 to)
        {
            var f = new GameObject("Firebrand"); D.Track(f);
            var l = f.AddComponent<Light>(); l.type = LightType.Point; l.range = 7f; l.intensity = 3f; l.color = new Color(1f, 0.5f, 0.2f);
            f.AddComponent<Dormant.World.FireEmbers>();
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                f.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.5f;
                yield return null;
            }
            Dormant.World.CameraShake.Shake(0.1f, 0.2f);
            Object.Destroy(f, 0.4f);
        }

        static IEnumerator Push(MarchLine m, StoryStage.PlatformInfo pf, StoryActor hero, System.Action<bool> result)
        {
            float progress = 0f, t0 = Time.time; bool heroHit = false;
            Vector3 w0 = m.Wagon != null ? m.Wagon.position : pf.wagonSpot;
            while (Time.time - t0 < 14f)
            {
                var k = UnityEngine.InputSystem.Keyboard.current; var g = UnityEngine.InputSystem.Gamepad.current;
                bool press = (k != null && k.eKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame);
                if (press || (StoryAutoPilot.Active && Random.value < 0.25f)) { progress += 0.07f; Dormant.World.CameraShake.Shake(0.03f, 0.08f); }
                float drag = progress > 0.45f && !heroHit ? 0.16f : 0.07f;           // the King hauls back on the chain
                progress = Mathf.Clamp01(progress - drag * Time.deltaTime);
                if (!heroHit && progress > 0.55f)
                {
                    heroHit = true;
                    if (hero != null) { hero.Act("Lunge"); StoryUI.Bark(N.Hero, "Its leg - I have it - PUSH!"); }
                    _king.Play("Stagger");
                }
                if (m.Wagon != null) m.Wagon.position = w0 + pf.outward * (progress * 1.6f);
                StoryUI.Meter("Push!", progress);
                if (progress >= 1f) { StoryUI.Meter("", -1f); result(true); yield break; }
                yield return null;
            }
            StoryUI.Meter("", -1f);
            if (m.Wagon != null) m.Wagon.position = w0;
            result(false);
        }

        static IEnumerator WagonFalls(MarchLine m, StoryStage.PlatformInfo pf, System.Func<Vector3> tip)
        {
            Vector3 w0 = m.Wagon != null ? m.Wagon.position : pf.wagonSpot;
            Quaternion r0 = m.Wagon != null ? m.Wagon.rotation : Quaternion.identity;
            Vector3 k0 = _king.transform.position;
            StoryUI.SetObjective("");
            D.LockControl(true);
            bool caught = false;
            for (float t = 0f; t < 2.6f; t += Time.deltaTime)
            {
                float k = t / 2.6f;
                // the chain is still wrapped round Nael's arm: it drags him toward the drop until someone catches him
                if (D.Tpc != null)
                {
                    if (t > 0.3f && t < 1.15f) D.Tpc.ForcedHorizontalVelocity = pf.outward * (6.5f * (1f - (t - 0.3f) / 0.85f));
                    else D.Tpc.ForcedHorizontalVelocity = Vector3.zero;
                }
                if (!caught && t > 0.95f)
                {
                    caught = true;
                    var h = m.Hero;
                    if (h != null && !h.Dead)
                    {
                        h.transform.position = StoryStage.Ground(D.Player.position - pf.outward * 0.9f + pf.along * 0.6f);
                        h.transform.rotation = Quaternion.LookRotation(pf.outward);
                        h.Act("Block");
                        StoryUI.Bark(N.Hero, "Let go of it! LET GO!");
                    }
                    else StoryUI.Bark(Me, "(The chain - it's pulling me -)");
                }
                if (m.Wagon != null)
                {
                    m.Wagon.position = w0 + pf.outward * (2f + k * 16f) - Vector3.up * (k * k * 34f);
                    m.Wagon.rotation = Quaternion.AngleAxis(k * 160f, Vector3.Cross(Vector3.up, pf.outward)) * r0;
                }
                if (t > 0.45f)
                {
                    float kk = (t - 0.45f) / 2.15f;
                    _king.transform.position = Vector3.Lerp(k0, (m.Wagon != null ? m.Wagon.position : w0) + Vector3.up * 1.5f, Mathf.Clamp01(kk * 1.4f));
                    _king.transform.Rotate(Vector3.right, 90f * Time.deltaTime, Space.World);
                    if (Mathf.Abs(t - 0.5f) < Time.deltaTime) { _king.Play("Stagger"); Dormant.World.CameraShake.Shake(0.4f, 0.6f); }
                }
                yield return null;
            }
            if (m.Wagon != null) m.Wagon.gameObject.SetActive(false);
            _king.gameObject.SetActive(false);
            if (D.Tpc != null) D.Tpc.ForcedHorizontalVelocity = Vector3.zero;
            D.LockControl(false);
            StoryUI.Bark("", "(a long, long fall - and then nothing)");
        }

        static GameObject Ring(Vector3 at, float r, Color c)
        {
            var go = new GameObject("TargetRing");
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true; lr.positionCount = 40; lr.widthMultiplier = 0.08f;
            lr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = c };
            for (int i = 0; i < 40; i++) { float a = i / 40f * Mathf.PI * 2f; lr.SetPosition(i, StoryStage.Ground(at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)) + Vector3.up * 0.06f); }
            return go;
        }

        // =====================================================================================================
        // Act 3
        // =====================================================================================================
        /// <summary>The optional side areas (Fragment pack, Pale Warden) wake up once the caravan's night is over.</summary>
        public static void OpenSideAreas()
        {
            if (StoryFlags.Has("side-open") && GameObject.Find("FragmentPacks") != null) return;
            StoryFlags.Set("side-open");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            FragmentSpawns.SpawnDefaults(scene);
            PaleWardenSpawns.SpawnDefaults(scene);
        }

        // =====================================================================================================
        // Act 7
        // =====================================================================================================
        // =====================================================================================================
        // Act 8
        // =====================================================================================================
        static IEnumerator A8Appraisal()
        {
            StoryUI.SetObjective("");
            var data = Dormant.Core.GameSession.Current;
            if (data != null) { data.chapter1Completed = true; data.chapter2Unlocked = true; }
            NightmareTracker.TryBeginAppraisal();
            yield break;
        }
    }
}
