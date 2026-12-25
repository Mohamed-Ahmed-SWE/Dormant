using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    /// <summary>Act 5 - the smell of blood (the old path, who bleeds). Act 6 - moment of truth (the cave, the knight).</summary>
    public static partial class StoryScript
    {
        // from the alcove, down the far side of the rockfall to the road, then up the spiral to the blood on the rocks
        static readonly Vector3[] PathToBlood =
        {
            new Vector3(-29.0f, 0f, -68.9f), new Vector3(-11.1f, 0f, -67.5f), new Vector3(6.9f, 0f, -66.1f), new Vector3(24.8f, 0f, -64.6f), new Vector3(42.7f, 0f, -62.6f), new Vector3(60.1f, 0f, -58.2f), new Vector3(70.0f, 0f, -44.9f), new Vector3(55.1f, 0f, -36.4f), new Vector3(37.2f, 0f, -34.5f), new Vector3(32.2f, 0f, -34.1f)
        };
        static readonly Vector3[] PathToCave =
        {
            new Vector3(16.3f, 0f, -32.6f), new Vector3(-3.7f, 0f, -31.0f), new Vector3(-23.5f, 0f, -28.3f), new Vector3(-35.2f, 0f, -16.6f), new Vector3(-17.2f, 0f, -11.5f), new Vector3(2.7f, 0f, -14.0f), new Vector3(3.7f, 0f, -14.1f)
        };

        // ------------------------------------------------------------------------------------------- Act 5
        static IEnumerator A5OldPath()
        {
            EnsureStair();
            EnsureParty();
            StoryUI.SetObjective("Follow the old path");
            StoryGuide.Show(PathToBlood);
            if (_pShifty != null && StoryFlags.Has("poison-shifty")) D.StartCoroutine(ShiftyFalls());
            yield return D.WaitNear("BloodRocks", 9f);
            StoryGuide.Hide();
        }

        /// <summary>Poisoned, feverish, lagging: on the steep path down from the ledge he loses his footing.</summary>
        static IEnumerator ShiftyFalls()
        {
            var sh = _pShifty;
            yield return D.WaitNear(PathToBlood[1], 6f);
            if (sh == null || sh.Dead) yield break;
            var f = sh.GetComponent<StoryFollower>(); if (f != null) f.hold = true;
            sh.transform.position = StoryStage.Ground(D.Player.position - D.Player.forward * 2.5f + D.Player.right * 1.5f);
            StoryUI.Bark(N.Shifty, "Wait - my legs - I can't feel my -");
            sh.Act("Hit");
            D.FaceToward(sh.transform.position);
            int pick = 1;
            yield return StoryUI.Choose($"{N.Shifty} is sliding toward the drop", new[] { StoryUI.Opt("Grab his hand!"), StoryUI.Opt("Let him go") }, i => pick = i, 2.5f, 1);
            if (pick == 0)
            {
                yield return StoryUI.Say(N.Shifty, "Ha... ha. Got me. Clever boy. ...Why are my hands so cold?");
                StoryFlags.Set("shifty-dying");
                if (f != null) f.hold = false;
                yield break;
            }
            Vector3 from = sh.transform.position;
            Vector3 down = from - new Vector3(0f, from.y, 110f); down.y = 0f; down.Normalize();
            sh.Die();
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                sh.transform.position = from + down * (t * 7f) - Vector3.up * (t * t * 9f);
                yield return null;
            }
            sh.gameObject.SetActive(false);
            StoryFlags.Clear("shifty-alive"); _pShifty = null;
            yield return StoryUI.Say(Me, "(He didn't even scream. The poison had taken his voice before the mountain took the rest.)");
        }

        static IEnumerator A5Bait()
        {
            EnsureParty();
            HoldParty(true);
            Vector3 blood = StoryPoints.Pos("BloodRocks");
            var gore = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.25f, 0.02f, 0.03f) };
            for (int i = 0; i < 6; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(b.GetComponent<Collider>());
                b.name = "Blood"; b.transform.position = StoryStage.Ground(blood + new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-2.5f, 2.5f))) + Vector3.up * 0.02f;
                b.transform.localScale = new Vector3(Random.Range(0.4f, 1.3f), 0.01f, Random.Range(0.3f, 1f));
                b.GetComponent<Renderer>().sharedMaterial = gore; D.Track(b);
            }
            D.FaceToward(blood);
            if (StoryFlags.Has("shifty-dying") && _pShifty != null)
            {
                _pShifty.Die(); StoryFlags.Clear("shifty-alive");
                yield return StoryUI.Say(Me, $"({N.Shifty} sat down on a rock to rest, and didn't get up. The {N.Bloodbane} finished what the mountain started.)");
                _pShifty = null;
            }
            yield return StoryUI.Say(N.Hero, "Blood. Fresh. Something dragged a body across these rocks... and there's no body.");
            if (_pScholar == null)
            {
                yield return StoryUI.Say(N.Hero, "It's following us. Keep moving. Don't stop until there's stone over our heads.");
                yield break;
            }
            yield return StoryUI.Say(N.Scholar, "It follows us. Either it knows where we go, or it follows the blood. And the boy reeks of blood - those wrists...");
            yield return StoryUI.Say(N.Scholar, "Listen to me. One of us bleeds, and stays. The rest reach the top. The boy is half dead already. It's arithmetic, soldier, not murder.");
            D.FaceToward(_pScholar.transform.position);
            bool lure = StoryFlags.Has("bell") && !StoryFlags.Has("bell-used") && StoryFlags.Has("knows-blind");
            int pick = 0;
            yield return StoryUI.Choose("Who bleeds?", new[]
            {
                StoryUI.Opt("Say nothing"),
                StoryUI.Opt($"Tell {N.Hero} what {N.Scholar} did in the capital", StoryFlags.Has("knows-scholar-secret"), "[You don't know enough about him]"),
                StoryUI.Opt("\"It doesn't hunt by blood. It hunts by sound. I can lead it away.\"", lure, "[You need the bell, and to know what it is]"),
                StoryUI.Opt("Silence him yourself", StoryFlags.Has("sword"), "[You have no blade]"),
            }, i => pick = i);

            if (pick == 0 || pick == 1)
            {
                if (pick == 1)
                {
                    yield return StoryUI.Say(Me, $"\"Ask him about his household, soldier. Ask him where his servants went. And his wife.\"");
                    yield return StoryUI.Say(N.Scholar, "Lies. A slave's lies - you can't -");
                }
                yield return StoryUI.Say(N.Hero, "I know who you are, old man. I knew on the first day. I didn't think it mattered, up here.");
                yield return StoryUI.Say(N.Hero, pick == 1 ? "...It matters now. Thank you, temple boy. I'd have done it either way. Now it's both of us." : "Arithmetic, you said. Then do the sum with your own name in it.");
                // he breaks the scholar's legs and drags him back down the path
                var sc = _pScholar;
                yield return StoryStage.Walk(_pHero, sc.transform.position + (_pHero.transform.position - sc.transform.position).normalized * 1f, 2.2f, sc.transform.position - _pHero.transform.position);
                _pHero.Act("Lunge");
                yield return new WaitForSeconds(0.4f);
                Dormant.World.CameraShake.Shake(0.1f, 0.2f);
                sc.Collapse();
                StoryUI.Bark(N.Scholar, "No - NO - my legs - you animal -");
                D.LockControl(true);
                StoryUI.Flash(Color.black, 3f);
                yield return new WaitForSeconds(1.3f);
                sc.gameObject.SetActive(false);
                _pHero.transform.position = StoryStage.Ground(D.Player.position - D.Player.forward * 2f + D.Player.right * 1.4f);
                D.LockControl(false);
                yield return StoryUI.Say("", "(Far below, the screaming. For a long time. And then it stops.)");
                FateLedger.Add(pick == 1 ? "scholar-exposed" : "scholar-bait-hero");
                StoryFlags.Clear("scholar-alive"); _pScholar = null;
            }
            else if (pick == 2)
            {
                yield return StoryUI.Say(N.Hero, "...By sound. You're certain.");
                yield return StoryUI.Say(Me, "\"I watched it last night. It looked straight at me and saw nothing.\"");
                yield return StoryUI.Say(N.Hero, "Then go. If you're wrong, we'll hear it.");
                yield return BellLure();
                FateLedger.Add("lure-saved-scholar");
                yield return StoryUI.Say(N.Scholar, "...You came back. Nobody comes back. I don't know what to do with that.");
                yield return StoryUI.Say(N.Hero, "Neither do I. ...Walk, both of you.");
            }
            else
            {
                if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Lunge", 0.9f);
                yield return new WaitForSeconds(0.5f);
                _pScholar.Die();
                FateLedger.Add("scholar-killed"); FateLedger.KilledDormantHuman();
                yield return StoryUI.SpellAndWait("You have slain a dormant human of unknown name.");
                yield return StoryUI.Say(N.Hero, "...That was murder. Whatever he was. I'll remember that you did it so easily.");
                StoryFlags.Set("hero-distrust");
                StoryFlags.Clear("scholar-alive"); _pScholar = null;
            }
            if (StoryFlags.Has("scholar-alive")) FateLedger.Add("scholar-survived");
            HoldParty(false);
        }

        /// <summary>Back down the path alone, ring the bell on a far ledge, and get back without a sound.</summary>
        static IEnumerator BellLure()
        {
            HoldParty(true);
            Vector3 ledge = StoryPoints.Pos("BellLedge");
            StoryUI.SetObjective($"Ring the {N.SilverBell} far from the others");
            StoryGuide.Show(ledge);
            var spot = new GameObject("BellSpot"); spot.transform.position = ledge; D.Track(spot);
            bool rung = false;
            StoryInteractable.Add(spot, $"Ring the {N.SilverBell}", 3f, () => rung = true, () => !rung, 2);
            yield return D.WaitUntil(() => rung);
            StoryGuide.Hide();
            StoryFlags.Clear("bell"); StoryFlags.Set("bell-used");
            StoryUI.Bark("", "(ting... ting... ting... - clear and tiny, and it carries for miles)");
            Dormant.World.CameraShake.Shake(0.05f, 0.6f);
            yield return new WaitForSeconds(2f);

            // something huge comes up the road toward the sound
            Vector3 from = StoryPoints.Pos("BellLedge") + (StoryPoints.Pos("BellLedge") - StoryPoints.Pos("BloodRocks")).normalized * 30f;
            var king = StoryKing.Spawn(StoryStage.Ground(from), 0f); D.Track(king.gameObject);
            yield return StoryUI.Say(Me, "(Footsteps that shake the snow off the rocks. Coming up the road. Coming here.)");
            StoryUI.SetObjective("Get back to the others. Quietly - walk, don't run.");
            StoryGuide.Show(StoryPoints.Pos("BloodRocks"));
            D.StartCoroutine(king.WalkTo(StoryStage.Ground(ledge), 5f));
            var watch = D.StartCoroutine(LureWatch(king, ledge));
            yield return D.WaitNear("BloodRocks", 6f);
            D.StopCoroutine(watch);
            StoryGuide.Hide();
            yield return StoryUI.Say(Me, "(Behind me it's sniffing at the empty ledge. Turning, turning. It has no idea where we are.)");
            Object.Destroy(king.gameObject);
            HoldParty(false);
        }

        /// <summary>While Nael walks back: running near it is noise, and noise brings it.</summary>
        static IEnumerator LureWatch(StoryKing king, Vector3 ledge)
        {
            Vector3 last = D.Player.position;
            float noisy = 0f;
            while (king != null)
            {
                Vector3 v = (D.Player.position - last) / Mathf.Max(Time.deltaTime, 0.001f); v.y = 0f; last = D.Player.position;
                float near = (king.transform.position - D.Player.position).magnitude;
                if (v.magnitude > 4.2f && near < 22f) noisy += Time.deltaTime; else noisy = Mathf.Max(0f, noisy - Time.deltaTime * 0.5f);
                if (noisy > 0.6f)
                {
                    noisy = 0f;
                    StoryUI.Bark(Me, "(Too loud - it heard me -)");
                    yield return king.Face(D.Player.position, 360f);
                    king.Play("Alert");
                    yield return king.WalkTo(D.Player.position, 6.5f);
                    if ((king.transform.position - D.Player.position).magnitude < 4f) { yield return king.Swipe(D.Player.position, "Rake_R"); if (D.PlayerHealth.Current > 1) D.PlayerHealth.TakeDamage(2, king.gameObject); }
                    D.StartCoroutine(king.WalkTo(StoryStage.Ground(ledge), 4f));
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------------------------------- Act 6
        static IEnumerator A6Cave()
        {
            EnsureParty();
            HoldParty(false);
            StoryUI.SetObjective("Reach shelter before nightfall");
            StoryGuide.Show(PathToCave);
            yield return D.WaitNear("CaveMouth", 6f);
            StoryGuide.Hide();
            // the cave's own camp fire stays dark tonight (runtime only - the scene is untouched)
            foreach (var cf in Object.FindObjectsByType<Dormant.World.Campfire>(FindObjectsSortMode.None))
                if (cf.name != "StoryBonfire" && (cf.transform.position - StoryPoints.Pos("CaveInside")).magnitude < 14f) cf.gameObject.SetActive(false);
            yield return StoryUI.Say(N.Hero, "In here. No fire tonight - it's too close.");
            yield return StoryUI.Say(N.Hero, "...Strange. In the dark I can't feel you at all. As if you were a shadow sitting there, not a boy.");
        }

        static IEnumerator A6Hero()
        {
            StoryFlags.Clear("hero-gone");
            StoryFlags.Clear("king-wounded");
            EnsureParty();
            HoldParty(true);
            Vector3 inside = StoryPoints.Pos("CaveInside");
            yield return Hike("Meet the knight at the terrace fire", new[] { inside });
            if (_pHero != null) { _pHero.transform.position = StoryStage.Ground(inside + new Vector3(2f, 0f, 1.5f)); }
            if (_pScholar != null) { _pScholar.transform.position = StoryStage.Ground(inside + new Vector3(-2f, 0f, 1f)); _pScholar.Collapse(); }
            D.LockControl(true);
            StoryUI.Flash(Color.black, 3f);
            yield return new WaitForSeconds(1.5f);
            D.LockControl(false);
            D.FaceToward(_pHero.transform.position);
            yield return StoryUI.Say(N.Hero, "You're awake. Good. I'd rather say this to your face.");
            yield return StoryUI.Say(N.Hero, "I meant to do it while you slept. You'd never have known. Of all the ways this mountain offers, that was the kind one.");
            yield return StoryUI.Say(N.Hero, "My life isn't mine to lose. I swore an oath before I ever saw this road, and an oath doesn't care what's fair. I have to reach the top. I have to get down.");
            yield return StoryUI.Say(N.Hero, "And the beast follows something. If it's you... then you're the last thing standing between me and my oath.");

            bool poisoned = StoryFlags.Has("poison-hero");
            if (poisoned)
            {
                _pHero.Act("Hit");
                yield return StoryUI.Say(N.Hero, "...Ghh. What - my blood is - burning -");
                int tone = 0;
                yield return StoryUI.Choose($"{N.Hero} coughs blood onto the stone", new[]
                {
                    StoryUI.Opt($"\"{N.Bloodbane}. In your water, since the shelf.\""),
                    StoryUI.Opt("\"I'm sorry. I didn't know it would be you.\""),
                }, i => tone = i);
                yield return StoryUI.Say(N.Hero, tone == 0 ? "...Ha. Clever. The quiet ones always are." : "Don't. Don't be sorry. You'd only be lying, and you're better at it than that.");
                yield return StoryUI.Say(Me, "(Whatever he is, the poison isn't killing him. It's only slowing him. Run. Now.)");
                if (D.PlayerHealth.Current > 1) D.PlayerHealth.TakeDamage(1, _pHero.gameObject);
            }
            else
            {
                yield return StoryUI.Say(Me, "(His hand is already on the sword. I can reach the lower road before he does.)");
            }

            // out under the moon
            yield return Hike("Escape down the lower road",new[] {
                new Vector3(16,79.8f,-15),StoryPoints.Pos("CaveMouth"),
                new Vector3(-9,77,-12),StoryPoints.Pos("MoonPath")
            });
            _pHero.GetComponent<StoryFollower>().hold = true;
            _pHero.transform.position = StoryStage.Ground(D.Player.position + (StoryPoints.Pos("CaveMouth") - D.Player.position).normalized * 5f);
            D.FaceToward(_pHero.transform.position);
            yield return StoryUI.Say(N.Hero, poisoned ? "Slower than I'd like... but I'm still faster than you, boy." : "Running won't help. Turn around. Let me do it cleanly.");

            bool bell = StoryFlags.Has("bell") && !StoryFlags.Has("bell-used");
            bool bargain = StoryFlags.Has("knows-blind") && (StoryFlags.Has("scholar-alive") || StoryFlags.Has("lure-saved-scholar") || StoryFlags.Has("freed-scholar") || StoryFlags.Has("freed-shifty")) && !StoryFlags.Has("hero-distrust");
            int pick = 1;
            yield return StoryUI.Choose($"{N.Hero} raises his sword", new[]
            {
                StoryUI.Opt($"Ring the {N.SilverBell}, and hold your breath", bell, "[You have no bell]"),
                StoryUI.Opt("Fight him"),
                StoryUI.Opt("\"It's blind. One of us can hold the path, and the other reaches the top.\"", bargain, "[You have nothing he would believe]"),
            }, i => pick = i);

            if (pick == 0) yield return HeroBell();
            else if (pick == 1) yield return HeroDuel(poisoned);
            else
            {
                yield return StoryUI.Say(Me, "\"It can't see. It hunts by sound. I proved it on the ledge, and again on the path. If one of us stands here and makes noise, the other walks to the top.\"");
                yield return StoryUI.Say(N.Hero, "...And you'd want me to be the one who stays.");
                yield return StoryUI.Say(Me, "\"You're the one with a sword. And an oath that needs a story told about it.\"");
                yield return StoryUI.Say(N.Hero, "Ha. ...Go. Before I think about it properly. If I live, I'll find you at the top - and then we'll see.");
                FateLedger.Add("hero-bargain"); StoryFlags.Set("king-wounded"); StoryFlags.Set("hero-gone");
                _pHero.Act("Block");
            }
            if (D.PlayerHealth.IsDead) yield break;
            yield return StoryUI.Say("", "(Behind, on the mountain: a roar that shakes the snow loose from every rock.)");
            yield return Hike("Return to the summit stair",new[] {
                new Vector3(-9,77,-12),StoryPoints.Pos("CaveMouth"),new Vector3(16,79.8f,-15),inside
            });
        }

        static IEnumerator HeroBell()
        {
            yield return StoryUI.Say(N.Hero, "A bell? You'd ring for help? There's no one on this mountain but us, and -");
            StoryUI.Bark("", "(ting... ting... ting...)");
            StoryFlags.Clear("bell"); StoryFlags.Set("bell-used");
            yield return new WaitForSeconds(1.2f);
            StoryUI.SetObjective("Don't move. Don't breathe.");
            Vector3 start = D.Player.position;
            var king = StoryKing.Spawn(StoryStage.Ground(_pHero.transform.position + (_pHero.transform.position - D.Player.position).normalized * 14f), 0f);
            D.Track(king.gameObject);
            D.StartCoroutine(king.WalkTo(StoryStage.Ground(_pHero.transform.position + (_pHero.transform.position - D.Player.position).normalized * 2.5f), 6f));
            bool moved = false;
            for (float t = 0f; t < 4.5f; t += Time.deltaTime)
            {
                StoryUI.Meter("Hold your breath", t / 4.5f);
                Vector3 d = D.Player.position - start; d.y = 0f;
                if (d.magnitude > 0.5f) { moved = true; break; }
                yield return null;
            }
            StoryUI.Meter("", -1f);
            if (moved)
            {
                StoryUI.Bark(Me, "(No -)");
                yield return king.WalkTo(D.Player.position, 9f);
                yield return king.Swipe(D.Player.position, "DoubleRake");
                D.PlayerHealth.TakeDamage(999, king.gameObject);           // the King takes Nael instead; retry from the cave
                yield return new WaitForSeconds(5f);
                yield break;
            }
            yield return king.Face(_pHero.transform.position, 400f);
            yield return king.Swipe(_pHero.transform.position, "Rake_L");
            _pHero.Die();
            yield return StoryUI.Say("", "(It takes him from behind, without a sound. He never even turns around.)");
            yield return king.WalkTo(_pHero.transform.position + Vector3.up * 0f, 3f);
            _pHero.gameObject.SetActive(false);
            Object.Destroy(king.gameObject);
            FateLedger.Add("hero-bell"); FateLedger.KilledAwakenedHuman(N.HeroTrueName);
            yield return StoryUI.SpellAndWait($"You have slain an awakened human, {N.HeroTrueName}.");
            yield return StoryUI.Say(Me, "(His name. I never even asked his name.)");
            _pHero = null; StoryFlags.Set("hero-gone");
        }

        static IEnumerator HeroDuel(bool poisoned)
        {
            if (!StoryFlags.Has("sword")) StoryUI.Bark(Me, "(No sword. Fists and chain-scarred wrists against a knight.)");
            SetPlayerCombat(true);
            var brain = DuelBrain.Make(_pHero, poisoned ? 70 : 140, poisoned);
            D.FaceToward(_pHero.transform.position);
            bool dead = false; brain.onDeath = () => dead = true;
            StoryUI.SetObjective($"Defeat {N.Hero}");
            yield return D.WaitUntil(() => dead);
            FateLedger.Add("hero-duel"); FateLedger.KilledAwakenedHuman(N.HeroTrueName);
            yield return StoryUI.SpellAndWait($"You have slain an awakened human, {N.HeroTrueName}.");
            yield return StoryUI.Say(Me, "(He fought like someone keeping a promise. I fought like someone who didn't want to die. That was the whole difference.)");
            _pHero = null; StoryFlags.Set("hero-gone");
        }
    }
}
