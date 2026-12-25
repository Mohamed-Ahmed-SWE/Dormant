using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    /// <summary>Act 3 - the night of flagons: the dead soldiers' water, Bloodbane, the veteran, the fire.</summary>
    public static partial class StoryScript
    {
        static bool _busy;                                   // the survivors' chores loop while this is on
        static readonly HashSet<StoryActor> _paused = new HashSet<StoryActor>();   // a chore waits while its actor talks
        static GameObject _brokenSword;

        static void SetPlayerCombat(bool on)
        {
            var combat = D != null && D.Player != null ? D.Player.GetComponent<Dormant.Player.PlayerCombat>() : null;
            if (combat != null) combat.enabled = on;
        }

        static void FlagonObjective()
        {
            if (D.CurrentBeat != "a3-flagons") return;
            int n = StoryFlags.Get("flagons"), p = StoryFlags.Get("poisoned");
            string extra = p > 0 ? $"\n<size=19><color=#8C78AA>{p} of them taste of {N.Bloodbane}</color></size>" : "";
            if (!StoryFlags.Has("veteran-done") && StoryFlags.Has("veteran-seen"))
                extra += "\n<size=19><color=#8C78AA>Optional: the veteran is still breathing</color></size>";
            StoryUI.SetObjective($"Gather the soldiers' flagons  ({n}/6)" + extra);
        }

        static Material _leather;
        static GameObject MakeFlagon(Vector3 at)
        {
            if (_leather == null) _leather = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.22f, 0.12f) };
            var root = new GameObject("Flagon");
            root.transform.position = at;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.16f, 0.13f, 0.16f); body.transform.localPosition = Vector3.up * 0.13f;
            body.transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
            body.GetComponent<Renderer>().sharedMaterial = _leather;
            var glint = new GameObject("Glint").AddComponent<Light>();          // a faint glint so they can be found in the dark
            glint.transform.SetParent(root.transform, false); glint.transform.localPosition = Vector3.up * 0.5f;
            glint.type = LightType.Point; glint.range = 1.6f; glint.intensity = 0.6f; glint.color = new Color(0.65f, 0.55f, 0.9f);
            D.Track(root);
            return root;
        }

        // ----------------------------------------------------------------------------------------------------
        // Snap camp props and seats to the walkable shelf, leaving a player-sized approach.
        static Vector3 CampSpot(Vector3 wanted, List<Vector3> reserved = null)
        {
            var pf = StoryStage.Platform(_march);
            Vector3 delta = wanted - pf.centre;
            float x = Mathf.Clamp(Vector3.Dot(delta,pf.along), -11.8f, 11.8f);
            float z = Mathf.Clamp(Vector3.Dot(delta,pf.outward), .2f, 9.6f);
            Vector3 start = pf.centre + pf.along*x + pf.outward*z;
            for (int ring = 0; ring <= 12; ring++)
            {
                int count = Mathf.Max(1,ring*6);
                for (int i=0; i<count; i++)
                {
                    var p = start + Quaternion.Euler(0,360f*i/count,0)*pf.outward*(ring*.5f);
                    var v = p-pf.centre;
                    float edge = Vector3.Dot(v,pf.outward);
                    if (edge < .15f || edge > 10 || Mathf.Abs(Vector3.Dot(v,pf.along)) > 12) continue;
                    if ((p-pf.fire).sqrMagnitude < 1.44f) continue;
                    if (reserved != null && reserved.Exists(q => (p-q).sqrMagnitude < 1.44f)) continue;
                    p.y = pf.top;
                    var floor = StoryStage.Ground(p);
                    if (Mathf.Abs(floor.y-pf.top) > .28f) continue;
                    bool blocked = false;
                    foreach (var c in Physics.OverlapCapsule(floor+Vector3.up*.52f,floor+Vector3.up*1.55f,.42f,~0,QueryTriggerInteraction.Ignore))
                    {
                        if (c is CharacterController || c.GetComponentInParent<StoryActor>()) continue;
                        blocked = true;
                        break;
                    }
                    if (blocked) continue;
                    reserved?.Add(floor);
                    return floor;
                }
            }
            Debug.LogWarning("[Citadel] No clear camp spot near "+wanted);
            return pf.fire + pf.outward*2;
        }

        static IEnumerator A3Flagons()
        {
            EnsureCamp();
            var m = _march; var pf = StoryStage.Platform(m);
            m.talkOpen = false;
            StoryFlags.Set("unchained"); m.anchor = null; m.ChainPlayer(false);
            Aftermath(m);
            SetPlayerCombat(StoryFlags.Has("sword"));
            StoryFlags.SetInt("flagons", 0); StoryFlags.SetInt("poisoned", 0);
            foreach (var l in _larvae) if (l != null && !l.Dead) l.Health.TakeDamage(9999, null);

            // the veteran, half under a dead soldier, reaching for a broken sword
            var vet = m.Veteran;
            Vector3 vetAt = CampSpot(pf.centre - pf.outward * 2.0f - pf.along * 8.5f);
            if (vet != null)
            {
                vet.transform.position = vetAt;
                vet.transform.rotation = Quaternion.LookRotation(pf.along);
                vet.Collapse();
                _brokenSword = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(_brokenSword.GetComponent<Collider>());
                _brokenSword.name = "BrokenSword";
                _brokenSword.transform.localScale = new Vector3(0.05f, 0.02f, 0.62f);
                _brokenSword.transform.position = vetAt + pf.along * 1.9f + Vector3.up * 0.04f;
                _brokenSword.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
                _brokenSword.GetComponent<Renderer>().material.color = new Color(0.5f, 0.5f, 0.55f);
                D.Track(_brokenSword);
                D.StartCoroutine(Crawl(vet, _brokenSword.transform.position - pf.along * 1.1f, 40f));
                StoryInteractable.Add(vet.gameObject, "The veteran is still breathing", 2.6f, () => D.StartCoroutine(VeteranScene(m, pf)),
                    () => !StoryFlags.Has("veteran-done") && !StoryUI.ChoiceOpen, 1).offset = Vector3.up * 0.4f;
            }

            // the survivors' chores
            _busy = true;
            var hero = m.Hero;
            if (hero != null && m.Oxen.Count > 0)
            {
                var ox = m.Oxen[0];
                ox.rotation = Quaternion.Euler(0f, ox.eulerAngles.y, 90f);                              // the ox is dead too
                ox.position = StoryStage.Ground(ox.position) + Vector3.up * 0.4f;
                D.StartCoroutine(Chore(hero, new[] { ox.position - pf.outward * 1.4f }, "Lunge", 1.6f, ox.position));
            }
            if (StoryFlags.Has("scholar-alive") && m.Scholar != null)
                D.StartCoroutine(Chore(m.Scholar, new[]
                {
                    pf.centre - pf.outward * 2.2f + pf.along * 6f, pf.centre - pf.outward * 2.4f - pf.along * 3f,
                    pf.centre - pf.outward * 1.6f - pf.along * 9f, pf.fire - pf.along * 1.2f,
                }, "IdleLook", 2.5f, null));
            if (StoryFlags.Has("shifty-alive") && m.Shifty != null)
            {
                var spots = new List<Vector3>();
                foreach (var c in _corpses) if (c != null && c.gameObject.activeSelf && c != vet) spots.Add(c.transform.position + pf.outward * 0.7f);
                if (spots.Count == 0) spots.Add(pf.centre);
                D.StartCoroutine(Chore(m.Shifty, spots.ToArray(), "IdleLook", 3f, null));
                StoryInteractable.Add(m.Shifty.gameObject, $"{N.Shifty} is pulling rings off the dead", 2.6f, () => D.StartCoroutine(Rings(m)),
                    () => !StoryFlags.Has("rings-done") && !StoryUI.ChoiceOpen).offset = Vector3.up;
            }

            yield return StoryUI.Say(N.Hero, "The water went over the edge with the wagon. Every soldier carried a flagon. Find them.");
            if (StoryFlags.Has("scholar-alive")) yield return StoryUI.Say(N.Hero, $"{N.Scholar}, wood. Anything that burns. {N.Shifty}, cloaks off the dead - we'll need them before dawn.");
            yield return StoryUI.Say(Me, StoryFlags.Get("berries") == 0 ? "(Water. Six flagons, six dead men.)" : "(Water. Six flagons, six dead men. And in my sleeve, a handful of red berries.)");

            // six flagons: five on the soldiers, one on a dead slave near the fire
            var bodies = new List<StoryActor>();
            foreach (var s in m.soldiers) if (s != null) bodies.Add(s);
            foreach (var c in _corpses) if (bodies.Count < 6 && c != null && c.gameObject.activeSelf && !bodies.Contains(c) && c != vet) bodies.Add(c);
            var occupied = new List<Vector3> { vetAt };
            int made = 0;
            foreach (var b in bodies)
            {
                if (made >= 6) break;
                Vector3 at = CampSpot(b.transform.position + b.transform.right * 0.5f, occupied);
                var f = MakeFlagon(at);
                bool taken = false;
                StoryInteractable.Add(f, "Take the flagon", 2f, () => { if (taken) return; taken = true; D.StartCoroutine(TakeFlagon(m, f)); },
                    () => !taken && !StoryUI.ChoiceOpen);
                made++;
            }
            for (; made < 6; made++)      // never short: spare flagons by the fire
            {
                var f = MakeFlagon(CampSpot(pf.fire + Quaternion.Euler(0f, made * 60f, 0f) * pf.along * 2.2f, occupied));
                bool taken = false;
                StoryInteractable.Add(f, "Take the flagon", 2f, () => { if (taken) return; taken = true; D.StartCoroutine(TakeFlagon(m, f)); }, () => !taken && !StoryUI.ChoiceOpen);
            }
            FlagonObjective();
            yield return D.WaitUntil(() => StoryFlags.Get("flagons") >= 6);
            yield return D.WaitUntil(() => !StoryUI.ChoiceOpen);
            StoryUI.Bark(N.Hero, "Six. Good. Bring them to the fire.");
        }

        static IEnumerator Crawl(StoryActor a, Vector3 to, float seconds)
        {
            Vector3 from = a.transform.position;
            for (float t = 0f; t < 1f && a != null && !a.Dead && !StoryFlags.Has("veteran-done"); t += Time.deltaTime / seconds)
            {
                a.transform.position = StoryStage.Ground(Vector3.Lerp(from, to, t));
                yield return null;
            }
        }

        /// <summary>A survivor works through a list of spots, playing a state at each (butchering, gathering, searching).</summary>
        static IEnumerator Chore(StoryActor a, Vector3[] spots, string state, float pause, Vector3? faceAt)
        {
            int i = 0;
            while (_busy && a != null && !a.Dead)
            {
                Vector3 to = CampSpot(spots[i % spots.Length]);
                Vector3 face = faceAt.HasValue ? faceAt.Value - to : (spots[(i + 1) % spots.Length] - to);
                while (_paused.Contains(a)) yield return null;
                var walk = StoryStage.Walk(a, to, 1.4f, face);
                while (_busy && walk.MoveNext()) yield return walk.Current;
                if (!_busy) yield break;
                while (_paused.Contains(a)) yield return null;
                a.Act(state);
                yield return new WaitForSeconds(pause + Random.value);
                i++;
            }
        }

        static IEnumerator TakeFlagon(MarchLine m, GameObject f)
        {
            Object.Destroy(f);
            int n = StoryFlags.Add("flagons", 1);
            int berries = StoryFlags.Get("berries"), poisoned = StoryFlags.Get("poisoned");
            if (berries > 0 && poisoned < 5)        // Nael's own flagon always stays clean
            {
                int pick = 0;
                yield return StoryUI.Choose("A dead soldier's flagon", new[]
                {
                    StoryUI.Opt("Take it"),
                    StoryUI.Opt($"Crush {N.Bloodbane} into it   ({berries} left)"),
                }, i => pick = i);
                if (pick == 1)
                {
                    StoryFlags.Add("berries", -1);
                    StoryFlags.Add("poisoned", 1);
                    if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("IdleLook", 0.8f);
                    string[] thoughts =
                    {
                        "(Red juice, a little foam. Shake it. Gone.)",
                        "(Nobody is looking. Nobody ever looks at a slave.)",
                        "(It is only water. What a man does with it is his business.)",
                        "(My hands are steady. That should frighten me more than it does.)",
                        "(Which one is this? ...It doesn't matter. I'll remember.)",
                    };
                    StoryUI.Bark(Me, thoughts[Mathf.Clamp(StoryFlags.Get("poisoned") - 1, 0, thoughts.Length - 1)]);
                    yield return ScholarNotices(m);
                }
            }
            if (n == 1 && berries == 0) StoryUI.Bark(Me, "(Half full, and it smells of a dead man's breath. Still water.)");
            FlagonObjective();
        }

        /// <summary>The scholar knows Bloodbane. If he's near enough to see the red on Nael's fingers, he says so.</summary>
        static IEnumerator ScholarNotices(MarchLine m)
        {
            var sc = m.Scholar;
            if (!StoryFlags.Has("scholar-alive") || sc == null || sc.Dead || StoryFlags.Has("scholar-saw")) yield break;
            if ((sc.transform.position - D.Player.position).magnitude > 7.5f) yield break;
            StoryFlags.Set("scholar-saw");
            _paused.Add(sc);
            yield return new WaitForSeconds(0.2f);
            Vector3 face = D.Player.position - sc.transform.position; face.y = 0f;
            sc.transform.rotation = Quaternion.LookRotation(face);
            D.FaceToward(sc.transform.position);
            yield return StoryUI.Say(N.Scholar, "That colour on your fingers. I named it for you myself, on the road. Did you think I'd forget?");
            int pick = 0;
            yield return StoryUI.Choose($"{N.Scholar} saw", new[]
            {
                StoryUI.Opt("\"It's my blood. The shackles took the skin off.\""),
                StoryUI.Opt("\"Say one word to the soldier and you drink first.\""),
                StoryUI.Opt("\"Yours will be clean. You have my word.\""),
            }, i => pick = i);
            if (pick == 0)
            {
                bool believed = Random.value < 0.5f;
                if (believed) { yield return StoryUI.Say(N.Scholar, "...Of course. Forgive an old man. The dark makes everything look like poison."); }
                else { StoryFlags.Set("scholar-suspects"); yield return StoryUI.Say(N.Scholar, "Blood is darker than that, boy. ...But I have said nothing. Remember that I said nothing."); }
            }
            else if (pick == 1) { StoryFlags.Set("scholar-fears"); yield return StoryUI.Say(N.Scholar, "...I see. Then we understand each other. A pity. I had begun to like you."); }
            else { StoryFlags.Set("scholar-deal"); yield return StoryUI.Say(N.Scholar, "Your word. From a temple slave. ...It will have to do. Make sure the soldier's is not."); }
            _paused.Remove(sc);
        }

        static IEnumerator Rings(MarchLine m)
        {
            var sh = m.Shifty;
            if (StoryFlags.Has("rings-done")) yield break;
            StoryFlags.Set("rings-done");
            StoryInteractor.Blocked = true;
            _paused.Add(sh);
            D.FaceToward(sh.transform.position);
            Vector3 f = D.Player.position - sh.transform.position; f.y = 0f; sh.transform.rotation = Quaternion.LookRotation(f);
            yield return StoryUI.Say(N.Shifty, "What? They don't need them. Gold doesn't freeze, and the dead don't haggle.");
            int pick = 0;
            yield return StoryUI.Choose($"{N.Shifty}'s rings", new[]
            {
                StoryUI.Opt("\"Keep them. I didn't see anything.\""),
                StoryUI.Opt($"Call {N.Hero} over"),
            }, i => pick = i);
            if (pick == 0)
            {
                StoryFlags.Set("shifty-trust");
                yield return StoryUI.Say(N.Shifty, "Ha! A clever one. When we're down, I'll buy you a meal. A real one. With meat that wasn't pulling a wagon yesterday.");
            }
            else
            {
                StoryFlags.Set("told-rings");
                yield return StoryUI.Say(N.Hero, $"Give them here, {N.Shifty}. All of them. The dead are owed that much.");
                yield return StoryUI.Say(N.Shifty, "...You'll keep, boy. You'll keep.");
            }
            _paused.Remove(sh);
            StoryInteractor.Blocked = false;
        }

        // ----------------------------------------------------------------------------------------------------
        static IEnumerator VeteranScene(MarchLine m, StoryStage.PlatformInfo pf)
        {
            var vet = m.Veteran;
            if (vet == null || StoryFlags.Has("veteran-done")) yield break;
            StoryInteractor.Blocked = true;
            D.LockControl(true);
            D.FaceToward(vet.transform.position);
            yield return StoryUI.Say(N.Veteran, "Heh. The temple rat. Come to watch an old dog die?");
            yield return StoryUI.Say(N.Veteran, "Go on. Look. Thirty years I carried the Empire's whip. Didn't think it'd end with my legs gone and a slave for company.");
            yield return StoryUI.Say(Me, "(He's reaching for that broken sword. Not to fight. Just so he doesn't die with empty hands.)");
            bool water = StoryFlags.Get("flagons") > 0;
            int pick = 0;
            yield return StoryUI.Choose("The man who whipped you", new[]
            {
                StoryUI.Opt("Finish him with his own sword"),
                StoryUI.Opt("Give him water", water, "[You have no water yet]"),
                StoryUI.Opt("Leave him to the cold"),
            }, i => pick = i);

            if (pick == 0)
            {
                yield return StoryUI.Say(N.Veteran, "...Ha. Good. You learn fast, rat.");
                if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Lunge", 0.9f);
                yield return new WaitForSeconds(0.55f);
                Dormant.World.CameraShake.Shake(0.06f, 0.15f);
                vet.Die();
                if (_brokenSword != null) _brokenSword.SetActive(false);
                FateLedger.Add("veteran-killed"); FateLedger.KilledDormantHuman();
                yield return StoryUI.SpellAndWait("You have slain a dormant human of unknown name.");
                StoryFlags.Set("bell-on-body");
                yield return StoryUI.Say(Me, "(I don't feel anything. I thought I would.)");
            }
            else if (pick == 1)
            {
                yield return StoryUI.Say(N.Veteran, "...Water. From you.");
                yield return StoryUI.Say(N.Veteran, "There's a valley under the snow line, past the second river. My girl used to ring a bell from the door when supper was on. You could hear it in the far field.");
                yield return StoryUI.Say(N.Veteran, "Take it. It's no use to me where I'm going. Ring it loud enough and the whole mountain will know you're here. Ha.");
                StoryFlags.Set("bell");
                FateLedger.Add("veteran-mercy");
                yield return StoryUI.SpellAndWait($"You have received a Memory: {N.SilverBell}.");
                yield return new WaitForSeconds(1.2f);
                vet.Die();
                yield return StoryUI.Say(Me, "(He went quietly. Quieter than he lived.)");
            }
            else
            {
                yield return StoryUI.Say(Me, "(Let the mountain have you. It has everyone else.)");
                yield return StoryUI.Say(N.Veteran, "...Rat.");
                yield return new WaitForSeconds(1.5f);
                vet.Die();
            }
            StoryFlags.Set("veteran-done");
            D.LockControl(false);
            StoryInteractor.Blocked = false;

            // the dead man's things
            StoryInteractable.Add(vet.gameObject, "Take his sword, his cloak and his boots", 2.6f, () =>
            {
                StoryFlags.Set("veteran-looted");
                StoryFlags.Set("sword"); StoryFlags.Set("cloak"); StoryFlags.Set("boots");
                if (_brokenSword != null) _brokenSword.SetActive(false);
                SetPlayerCombat(true);
                if (StoryFlags.Has("bell-on-body"))
                {
                    StoryFlags.Set("bell");
                    StoryUI.Spell($"You have received a Memory: {N.SilverBell}.");
                    StoryUI.Bark(Me, "(A little silver bell, sewn inside his collar. Who carries a bell up a mountain?)");
                }
                else StoryUI.Bark(Me, $"(A {N.BrokenSword}, a fur cloak still warm, boots with iron studs. Better than anything I've owned.)");
                FlagonObjective();
            }, () => StoryFlags.Has("veteran-done") && !StoryFlags.Has("veteran-looted"), 1).offset = Vector3.up * 0.4f;
            FlagonObjective();
        }

        static IEnumerator A3Veteran()
        {
            var m = _march;
            if (m == null) { EnsureCamp(); m = _march; }
            StoryFlags.Set("veteran-seen");
            if (!StoryFlags.Has("veteran-done"))
            {
                StoryUI.SetObjective("One of the dead is still breathing");
                yield return StoryUI.Say(N.Hero, "The whip-man is still alive over there. I can't save him. ...He's yours, if you want him.");
                yield return D.WaitUntil(() => StoryFlags.Has("veteran-done"));
            }
            if (!StoryFlags.Has("veteran-looted"))
            {
                StoryUI.SetObjective("Take what the veteran no longer needs");
                yield return D.WaitUntil(() => StoryFlags.Has("veteran-looted"));
            }
        }

        // ----------------------------------------------------------------------------------------------------
        static IEnumerator A3Night()
        {
            EnsureCamp();
            var m = _march; var pf = StoryStage.Platform(m);
            _busy = false;
            _talking = false;
            yield return null;
            OpenSideAreas();
            // everyone to the fire
            var circle = new List<StoryActor> { m.Hero };
            if (StoryFlags.Has("scholar-alive")) circle.Add(m.Scholar);
            if (StoryFlags.Has("shifty-alive")) circle.Add(m.Shifty);
            var seats = new List<Vector3>();
            for (int i = 0; i < circle.Count; i++)
            {
                if (circle[i] == null) continue;
                Vector3 seat = CampSpot(pf.fire + Quaternion.Euler(0f, 40f + i * 95f, 0f) * pf.along * 2.4f, seats);
                D.StartCoroutine(StoryStage.Walk(circle[i], seat, 1.4f, pf.fire - seat));
            }
            StoryUI.SetObjective("Bring the flagons to the fire");
            yield return D.WaitNear(pf.fire, 3.6f);
            D.FaceToward(pf.fire);

            // hand them out
            int poisoned = StoryFlags.Get("poisoned");
            for (int i = 0; i < circle.Count; i++)
            {
                var who = circle[i]; if (who == null) continue;
                string key = who == m.Hero ? "hero" : who == m.Scholar ? "scholar" : "shifty";
                bool give = false;
                if (poisoned > 0 && !(key == "scholar" && StoryFlags.Has("scholar-deal")))
                {
                    int pick = 0;
                    yield return StoryUI.Choose($"Hand {who.displayName} a flagon", new[]
                    {
                        StoryUI.Opt("A clean one"),
                        StoryUI.Opt($"One with {N.Bloodbane} in it"),
                    }, k => pick = k);
                    give = pick == 1;
                }
                if (give)
                {
                    poisoned--;
                    StoryFlags.Set("poison-" + key);
                    FateLedger.Add("poison-" + key);
                }
                who.Act("Throw");
                string thanks = key == "hero" ? "Thank you. Drink slowly - it has to last." :
                                key == "scholar" ? (StoryFlags.Has("scholar-deal") ? "...Clean. Thank you." : "My thanks. Truly.") :
                                StoryFlags.Has("shifty-trust") ? "To clever boys and dead men's gold." : "Hmph.";
                yield return StoryUI.Say(who.displayName, thanks);
            }
            StoryFlags.SetInt("poisoned", poisoned);
            if (poisoned > 0) yield return StoryUI.Say(Me, "(The rest go in the rucksack. Only I know which are which.)");
            if (StoryFlags.Has("scholar-saw") && StoryFlags.Has("poison-hero") && !StoryFlags.Has("scholar-deal"))
                yield return StoryUI.Say(Me, $"({N.Scholar} watched {N.Hero} drink. He said nothing. Of course he said nothing.)");

            // talk by the fire, then sleep
            StoryUI.SetObjective("Sit by the fire - talk, or sleep");
            var talked = new HashSet<string>();
            StoryInteractable.Add(m.Hero.gameObject, $"Sit with {N.Hero}", 2.8f, () => D.StartCoroutine(FireTalk("hero", m, talked)),
                () => D.CurrentBeat == "a3-night" && !talked.Contains("hero") && !StoryUI.ChoiceOpen).offset = Vector3.up;
            if (StoryFlags.Has("scholar-alive"))
                StoryInteractable.Add(m.Scholar.gameObject, $"Sit with {N.Scholar}", 2.8f, () => D.StartCoroutine(FireTalk("scholar", m, talked)),
                    () => D.CurrentBeat == "a3-night" && !talked.Contains("scholar") && !StoryUI.ChoiceOpen).offset = Vector3.up;
            if (StoryFlags.Has("shifty-alive"))
                StoryInteractable.Add(m.Shifty.gameObject, $"Sit with {N.Shifty}", 2.8f, () => D.StartCoroutine(FireTalk("shifty", m, talked)),
                    () => D.CurrentBeat == "a3-night" && !talked.Contains("shifty") && !StoryUI.ChoiceOpen).offset = Vector3.up;
            bool sleep = false;
            var bed = new GameObject("SleepSpot"); bed.transform.position = CampSpot(pf.fire - pf.along * 1.8f, seats); D.Track(bed);
            StoryInteractable.Add(bed, "Lie down and sleep", 2.2f, () => sleep = true, () => !sleep && !_talking && !StoryUI.ChoiceOpen, -1);
            yield return D.WaitUntil(() => sleep);

            StoryUI.SetObjective("");
            D.LockControl(true);
            StoryUI.Flash(Color.black, 5f);
            yield return StoryUI.Say("", "(The scrape of a whetstone on steel. On and on, all night long.)");
            yield return new WaitForSeconds(1.5f);
            yield return StoryUI.Say(N.Hero, "Up. It's light. Pack what we can carry.");
            D.LockControl(false);
            yield return StoryUI.Say(Me, "(This shelf was where the caravan was meant to die. All of it. And we are still breathing.)");

            // leaving: the survivors become the party; the dead stay on the shelf
            BuildPartyFrom(m);
        }

        static bool _talking;

        static IEnumerator FireTalk(string who, MarchLine m, HashSet<string> talked)
        {
            if (_talking) yield break;
            _talking = true;
            talked.Add(who);
            StoryInteractor.Blocked = true;
            if (who == "hero")
            {
                yield return StoryUI.Say(N.Hero, "You fought like someone with somewhere to be. Where would a temple slave go, if he got off this mountain?");
                int pick = 0;
                yield return StoryUI.Choose(N.Hero, new[] { StoryUI.Opt("\"Anywhere you aren't.\""), StoryUI.Opt("\"Home. If I still have one.\"") }, i => pick = i);
                if (pick == 0) yield return StoryUI.Say(N.Hero, "Ha. Honest. I'd say the same, in your place.");
                else yield return StoryUI.Say(N.Hero, "Home. ...I had one. Then I made a promise, and a promise doesn't let you go home until it's kept.");
                yield return StoryUI.Say(N.Hero, "Sleep. I'll take the watch. I don't sleep much anymore.");
            }
            else if (who == "scholar")
            {
                yield return StoryUI.Say(N.Scholar, "The road we came up is new - the Empire's. Long before it, pilgrims climbed to the summit by their own path. Cut into the black rock.");
                yield return StoryUI.Say(N.Scholar, "There was a temple at the top, they say. To a god nobody prays to anymore. Gods die too, you know. Even the ones that listen.");
                StoryFlags.Set("heard-old-path");
            }
            else
            {
                if (StoryFlags.Has("scholar-alive"))
                {
                    yield return StoryUI.Say(N.Shifty, $"Want to know a secret? Our {N.Scholar} wasn't always in chains. He was someone, in the capital. Robes, servants, a seal ring.");
                    yield return StoryUI.Say(N.Shifty, "They say his household started disappearing. Servants first. Then his wife. He's not chained for debts, boy. Sleep with your back to a rock.");
                    StoryFlags.Set("knows-scholar-secret");
                }
                else yield return StoryUI.Say(N.Shifty, "Three of us out of forty. Lucky. Or cursed. Same thing on a mountain like this.");
            }
            StoryInteractor.Blocked = false;
            _talking = false;
        }
    }
}
