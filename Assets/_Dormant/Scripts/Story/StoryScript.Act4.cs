using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    /// <summary>Act 4 - the climb: the rockfall, the slope to the alcove, the night watch that shows the King is blind.</summary>
    public static partial class StoryScript
    {
        // ------------------------------------------------------------------------------------------- the party
        static StoryActor _pHero, _pScholar, _pShifty;

        /// <summary>The survivors leave the shelf: the caravan's actors are reused, given to the follow AI.</summary>
        static void BuildPartyFrom(MarchLine m)
        {
            _pHero = m.Hero;
            _pScholar = StoryFlags.Has("scholar-alive") ? m.Scholar : null;
            _pShifty = StoryFlags.Has("shifty-alive") ? m.Shifty : null;
            int slot = 0;
            foreach (var a in new[] { _pHero, _pScholar, _pShifty })
            {
                if (a == null) continue;
                a.Rise();
                if (a.Hands != null) a.Hands.chained = false;
                StoryFollower.Follow(a, D.Player, slot++);
            }
        }

        /// <summary>Whoever should be walking with Nael and isn't there (a checkpoint restart): spawn them next to him.</summary>
        static void EnsureParty()
        {
            Vector3 p = D.Player.position;
            float yaw = D.Player.eulerAngles.y;
            int slot = 0;
            if (_pHero == null && !StoryFlags.Has("hero-gone"))
            {
                _pHero = StoryActor.Spawn(N.Hero, ActorLook.Hero, StoryStage.Ground(p - D.Player.forward * 2f + D.Player.right), yaw);
                D.Track(_pHero.gameObject);
            }
            if (_pScholar == null && StoryFlags.Has("scholar-alive"))
            {
                _pScholar = StoryActor.Spawn(N.Scholar, ActorLook.Slave, StoryStage.Ground(p - D.Player.forward * 3.5f - D.Player.right), yaw);
                _pScholar.Hands.chained = false; D.Track(_pScholar.gameObject);
            }
            if (_pShifty == null && StoryFlags.Has("shifty-alive"))
            {
                _pShifty = StoryActor.Spawn(N.Shifty, ActorLook.Slave, StoryStage.Ground(p - D.Player.forward * 5f), yaw);
                _pShifty.Hands.chained = false; D.Track(_pShifty.gameObject);
            }
            foreach (var a in new[] { _pHero, _pScholar, _pShifty })
                if (a != null && a.GetComponent<StoryFollower>() == null) StoryFollower.Follow(a, D.Player, slot++); else if (a != null) slot++;
            SetPlayerCombat(StoryFlags.Has("sword"));
            if (StoryFlags.Has("poison-shifty") && _pShifty != null) _pShifty.GetComponent<StoryFollower>().lag = 1.6f;
        }

        static void HoldParty(bool hold)
        {
            foreach (var a in new[] { _pHero, _pScholar, _pShifty })
                if (a != null) { var f = a.GetComponent<StoryFollower>(); if (f != null) f.hold = hold; }
        }

        // ------------------------------------------------------------------------------------------- props
        static GameObject Rock(Vector3 at, float size, bool solid)
        {
            var r = GameObject.CreatePrimitive(Random.value < 0.6f ? PrimitiveType.Cube : PrimitiveType.Sphere);
            r.name = "FallenRock";
            r.transform.position = at + Vector3.up * size * 0.35f;
            r.transform.localScale = new Vector3(size * Random.Range(0.8f, 1.3f), size * Random.Range(0.6f, 1f), size * Random.Range(0.8f, 1.3f));
            r.transform.rotation = Random.rotation;
            r.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial();
            if (!solid) Object.Destroy(r.GetComponent<Collider>());
            D.Track(r);
            return r;
        }

        /// <summary>A pilgrim cairn: stacked stones with a faint violet glow - the trail markers up the slope.</summary>
        static GameObject Cairn(Vector3 at)
        {
            var root = new GameObject("Cairn"); root.transform.position = at; D.Track(root);
            float y = 0f;
            for (int i = 0; i < 4; i++)
            {
                float s = 0.55f - i * 0.11f;
                var st = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(st.GetComponent<Collider>());
                st.transform.SetParent(root.transform, false);
                st.transform.localScale = new Vector3(s, s * 0.6f, s);
                st.transform.localPosition = new Vector3(Random.Range(-0.04f, 0.04f), y + s * 0.3f, Random.Range(-0.04f, 0.04f));
                st.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial();
                y += s * 0.55f;
            }
            var l = new GameObject("Glow").AddComponent<Light>(); l.transform.SetParent(root.transform, false);
            l.transform.localPosition = Vector3.up * (y + 0.4f); l.type = LightType.Point; l.range = 4.5f; l.intensity = 1.4f; l.color = new Color(0.55f, 0.4f, 0.95f);
            return root;
        }

        static Material _ice;
        static GameObject IcePatch(Vector3 at, float size)
        {
            if (_ice == null)
            {
                _ice = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _ice.color = new Color(0.72f, 0.86f, 1f); _ice.SetFloat("_Smoothness", 0.95f); _ice.SetFloat("_Metallic", 0.1f);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(go.GetComponent<Collider>());
            go.name = "IcePatch";
            go.transform.position = at + Vector3.up * 0.04f;
            go.transform.localScale = new Vector3(size, 0.02f, size * 0.7f);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f);
            go.GetComponent<Renderer>().sharedMaterial = _ice;
            D.Track(go);
            return go;
        }

        // ------------------------------------------------------------------------------------------- the pilgrim stair
        // The slope between the buried road and the alcove has a cliff band too steep to walk (~57 degrees). The old
        // pilgrims cut a stair up it: a causeway of stone slabs at an even ~30 degrees, propped on rough pillars where the
        // ground falls away beneath it.
        static readonly Vector3 StairFoot = new Vector3(-39.4f, 0f, -97.1f), StairTop = new Vector3(-36f, 0f, -69.5f);
        static readonly List<Vector3> _stair = new List<Vector3>();
        public static IReadOnlyList<Vector3> Stair => _stair;

        static void BuildStair()
        {
            _stair.Clear();
            float hs = StoryPoints.Ground(StairFoot).y, he = StoryPoints.Ground(StairTop).y;
            Vector3 flat = StairTop - StairFoot; flat.y = 0f;
            int n = Mathf.CeilToInt(flat.magnitude / 2.1f);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = StairFoot + flat * t;
                float terrain = StoryPoints.Ground(p).y;
                p.y = Mathf.Max(Mathf.Lerp(hs, he, t), terrain + 0.05f);
                _stair.Add(p);
            }
            // no step steeper than ~40 degrees (the controller climbs 45): where the ground forced a jump, raise the
            // steps below it so the climb into it is spread out
            float maxRise = Vector3.Distance(new Vector3(_stair[0].x, 0f, _stair[0].z), new Vector3(_stair[1].x, 0f, _stair[1].z)) * Mathf.Tan(40f * Mathf.Deg2Rad);
            for (int i = _stair.Count - 2; i >= 0; i--)
            {
                var q = _stair[i];
                q.y = Mathf.Max(q.y, _stair[i + 1].y - maxRise);
                _stair[i] = q;
            }
            var root = new GameObject("PilgrimStair"); D.Track(root);
            var mat = StoryStage.RockMaterial();
            for (int i = 0; i < _stair.Count - 1; i++)
            {
                Vector3 a = _stair[i], b = _stair[i + 1];
                Vector3 dir = b - a; float len = dir.magnitude;
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = "StairSlab"; slab.transform.SetParent(root.transform, true);
                var rot = Quaternion.LookRotation(dir);
                slab.transform.rotation = rot;
                slab.transform.localScale = new Vector3(2.3f + Random.Range(-0.15f, 0.15f), 0.35f, len + 0.25f);
                slab.transform.position = (a + b) * 0.5f - rot * Vector3.up * 0.175f;
                slab.GetComponent<Renderer>().sharedMaterial = mat;
                // a pillar under the joint wherever the ground has fallen away
                float drop = b.y - StoryPoints.Ground(b).y;
                if (drop > 0.6f)
                {
                    var pil = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(pil.GetComponent<Collider>());
                    pil.name = "StairPillar"; pil.transform.SetParent(root.transform, true);
                    pil.transform.localScale = new Vector3(1.1f, drop + 0.6f, 1.1f);
                    pil.transform.position = new Vector3(b.x, b.y - (drop + 0.6f) * 0.5f, b.z);
                    pil.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 90f), 0f);
                    pil.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }
            // the ledge at the top: a flat landing, sheltered on the mountain side by fallen boulders
            Vector3 top = _stair[_stair.Count - 1];
            Vector3 fwd = StairTop - StairFoot; fwd.y = 0f; fwd.Normalize();
            Vector3 land = top + fwd * 2.4f;
            var ledge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ledge.name = "AlcoveLedge"; ledge.transform.SetParent(root.transform, true);
            ledge.transform.localScale = new Vector3(6.5f, 1.2f, 6f);
            ledge.transform.rotation = Quaternion.LookRotation(fwd);
            ledge.transform.position = land - Vector3.up * 0.6f;
            ledge.GetComponent<Renderer>().sharedMaterial = mat;
            Vector3 uphill = new Vector3(-1f, 0f, -0.15f).normalized;          // the mountain's centre is west of here
            for (int i = 0; i < 5; i++)
            {
                Vector3 at = land + uphill * 3.6f + Quaternion.Euler(0f, -60f + i * 30f, 0f) * uphill * 0.8f + Vector3.Cross(Vector3.up, uphill) * (i - 2) * 1.5f;
                var b = Rock(new Vector3(at.x, land.y - 0.5f, at.z), Random.Range(2.2f, 3.2f), true);
                b.transform.SetParent(root.transform, true);
            }
            Physics.SyncTransforms();
        }

        static void EnsureStair() { if (GameObject.Find("PilgrimStair") == null) BuildStair(); }

        static Vector3 StairAt(float t) => _stair.Count == 0 ? StairFoot : _stair[Mathf.Clamp(Mathf.RoundToInt(t * (_stair.Count - 1)), 0, _stair.Count - 1)];

        // ------------------------------------------------------------------------------------------- Act 4

        static IEnumerator A4Climb()
        {
            EnsureParty();
            // the road beyond the shelf is buried
            Vector3 fall = StoryPoints.Pos("Rockfall");
            for (int i = 0, tries = 0; i < 14 && tries < 80; tries++)
            {
                Vector3 at = fall + new Vector3(1.5f, 0f, 2f) + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                Vector3 fromFoot = at - StairFoot; fromFoot.y = 0f;
                if (fromFoot.magnitude < 3.5f) continue;                 // keep the foot of the old stair clear
                Rock(StoryStage.Ground(at), Random.Range(1.2f, 3.4f), true);
                i++;
            }
            StoryUI.SetObjective("Follow the road");
            yield return D.WaitNear("Rockfall", 9f);
            HoldParty(true);
            D.FaceToward(fall);
            if (_pShifty != null)
            {
                yield return StoryUI.Say(N.Shifty, "That's it, then. The road's gone. The mountain wants us dead, and it's not going to stop asking.");
                yield return StoryUI.Say(N.Shifty, "Maybe it only wants him. The cursed boy. Leave him, and it lets the rest of us go - that's how it works in the stories.");
                yield return StoryUI.Say(N.Hero, "Nobody is left behind. Not while I'm standing.");
            }
            else yield return StoryUI.Say(N.Hero, "The whole slope came down. ...There has to be another way.");
            if (_pScholar != null || StoryFlags.Has("heard-old-path"))
                yield return StoryUI.Say(_pScholar != null ? N.Scholar : Me, _pScholar != null
                    ? "The pilgrims' path. The Empire built its road over most of it, but the old way went higher - straight up the mountain's side. There. Do you see the stones?"
                    : "(The scholar said there was an older path. Higher. Those stones up there - someone piled them.)");
            else yield return StoryUI.Say(N.Hero, "Someone stacked those stones up the slope. A trail. We climb.");
            HoldParty(false);

            // the slope: an old stair with cairns, ice that throws you back without boots, a sword that weighs on you
            BuildStair();
            Vector3 side = Vector3.Cross(Vector3.up, (StairTop - StairFoot).normalized) * 1.6f;
            foreach (float t in new[] { 0f, 0.33f, 0.66f, 1f }) Cairn(StairAt(t) + side);
            var ice = new List<GameObject>
            {
                IcePatch(StairAt(0.25f), 2.0f),
                IcePatch(StairAt(0.5f), 2.2f),
                IcePatch(StairAt(0.78f), 2.0f),
            };
            D.StartCoroutine(IceSlips(ice));
            StoryUI.SetObjective("Climb toward the old pilgrim path");
            if (StoryFlags.Has("sword"))
            {
                yield return D.WaitNear(StairAt(0.4f), 4f);
                yield return StoryUI.Say(Me, "(The sword drags at the strap with every step. Broken anyway. Leave it, and climb faster?)");
                int pick = 0;
                yield return StoryUI.Choose(N.BrokenSword, new[] { StoryUI.Opt("Keep it"), StoryUI.Opt("Leave it in the snow") }, i => pick = i);
                if (pick == 1) { StoryFlags.Clear("sword"); StoryFlags.Set("sword-dropped"); SetPlayerCombat(false); StoryUI.Bark(Me, "(Lighter. And emptier.)"); }
                else StoryUI.Bark(Me, "(Broken or not, it's the only claw I have.)");
            }
            yield return D.WaitNear("Alcove", 6f);
            _iceDone = true;

            // the alcove: a hollow behind a ledge, out of the wind
            var fire = StoryStage.Bonfire(StoryPoints.Pos("Alcove") + Vector3.forward * 1.5f, "Alcove", "Hidden Alcove");
            StoryUI.SetObjective("");
            yield return StoryUI.Say(N.Hero, "Here. Out of the wind. A small fire - the rock will hide it.");
            if (_pShifty != null && StoryFlags.Has("poison-shifty"))
            {
                yield return StoryUI.Say(N.Shifty, "Cold... why is it so cold in my belly? Give me - give me the water -");
                yield return StoryUI.Say(Me, $"(He drank the whole flagon. Every drop of the {N.Bloodbane}.)");
            }
            if (_pScholar != null) yield return StoryUI.Say(N.Scholar, "Dawn will show us the path. If the mountain lets us see one more dawn.");
        }

        static bool _iceDone;
        static IEnumerator IceSlips(List<GameObject> ice)
        {
            _iceDone = false;
            var slipped = new HashSet<GameObject>();
            while (!_iceDone)
            {
                foreach (var p in ice)
                {
                    if (p == null || slipped.Contains(p)) continue;
                    Vector3 d = D.Player.position - p.transform.position; d.y = 0f;
                    if (d.magnitude > p.transform.localScale.x * 0.5f) continue;
                    if (StoryFlags.Has("boots")) { slipped.Add(p); StoryUI.Bark(Me, "(The studs bite into the ice. The dead man's boots, keeping me alive.)"); continue; }
                    slipped.Add(p);
                    yield return Slip();
                }
                yield return null;
            }
        }

        static IEnumerator Slip()
        {
            StoryUI.Bark(Me, "(Ice -!)");
            D.LockControl(true);
            Vector3 down = StairFoot - StairTop; down.y = 0f; down.Normalize();                                            // back down the stair
            if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Hit", 0.6f);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                if (D.Tpc != null) D.Tpc.ForcedHorizontalVelocity = down * Mathf.Lerp(7f, 0f, t / 0.7f);
                yield return null;
            }
            if (D.Tpc != null) D.Tpc.ForcedHorizontalVelocity = Vector3.zero;
            D.LockControl(false);
            if (D.PlayerHealth.Current > 1) D.PlayerHealth.TakeDamage(1, null);
        }

        // ------------------------------------------------------------------------------------------- the watch
        static IEnumerator A4Watch()
        {
            StoryFlags.Clear("hero-gone");
            EnsureParty();
            if (GameObject.Find("StoryBonfire") == null) StoryStage.Bonfire(StoryPoints.Pos("Alcove") + Vector3.forward * 1.5f, "Alcove", "Hidden Alcove");
            HoldParty(true);
            Vector3 alcove = StoryPoints.Pos("Alcove");
            int k = 0;
            foreach (var a in new[] { _pHero, _pScholar, _pShifty })
            {
                if (a == null) continue;
                a.transform.position = StoryStage.Ground(alcove + new Vector3(-1.8f, 0f, -1.6f + 1.6f * k++));
                Vector3 f = alcove - a.transform.position; f.y = 0f; if (f.sqrMagnitude > 0.01f) a.transform.rotation = Quaternion.LookRotation(f);
            }
            yield return StoryUI.Say(N.Hero, "I'll take the first watch. Sleep.");
            foreach (var a in new[] { _pScholar, _pShifty }) if (a != null) a.Collapse();          // asleep
            D.LockControl(true);
            StoryUI.Flash(Color.black, 3.5f);
            yield return new WaitForSeconds(1.8f);
            D.LockControl(false);
            yield return StoryUI.Say(N.Hero, "...Your watch. Wake me if anything moves down there. Anything.");
            if (_pHero != null) _pHero.Collapse();

            // shifty's night (not poisoned, but betrayed): he tries for your boots
            if (_pShifty != null && !StoryFlags.Has("poison-shifty") && StoryFlags.Has("told-rings")) yield return ShiftyTheft();

            // below, on the shelf: the King has come back for the dead
            Vector3 shelf = StoryPoints.Pos("Platform");
            var king = StoryKing.Spawn(StoryStage.Ground(shelf + new Vector3(-1f, 0f, 2f)), 200f);
            D.Track(king.gameObject);
            var feed = D.StartCoroutine(Feed(king, shelf));
            yield return Hike("Take watch at the overlook", new[] { StoryPoints.Pos("WatchPoint") });
            D.FaceToward(king.transform.position);
            yield return StoryUI.Say(Me, "(There. On the shelf, by the dead fire. It came back. It's... eating.)");

            int pick = 0;
            yield return StoryUI.Choose("Far below, the tyrant feeds", new[]
            {
                StoryUI.Opt("Knock a loose stone down the slope"),
                StoryUI.Opt("Keep still and wait for dawn"),
            }, i => pick = i);
            if (pick == 0)
            {
                D.LockControl(true);
                if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Throw", 0.8f);
                Vector3 land = StoryStage.Ground(shelf + (D.Player.position - shelf).normalized * 9f + Vector3.Cross(Vector3.up, (D.Player.position - shelf).normalized) * 4f);
                yield return StoneFall(D.Player.position + D.Player.forward * 1.2f + Vector3.up * 0.5f, land);
                D.StopCoroutine(feed);
                yield return king.Face(land, 400f);
                king.Play("Alert");
                yield return new WaitForSeconds(1.2f);
                yield return StoryUI.Say(Me, "(It heard that. Across all that dark, it heard one pebble.)");
                yield return king.Face(D.Player.position, 90f);
                yield return StoryUI.Say(Me, "(Now it's looking at me. Straight at me. Don't breathe.)");
                int hold = 0;
                yield return StoryUI.Choose("Five white eyes, turned up the slope", new[]
                {
                    StoryUI.Opt("Don't move. Don't breathe."),
                    StoryUI.Opt("Scramble back into the alcove"),
                }, i => hold = i, 4f, 0);
                if (hold == 0)
                {
                    yield return new WaitForSeconds(2f);
                    yield return king.Face(land + Vector3.right * 6f, 70f);
                    yield return StoryUI.Say(Me, "(...It looked away. It was staring right at me, and it looked away.)");
                    yield return StoryUI.Say(Me, "(It isn't looking at all. It never was. It can't see. Everything it ever found, it heard.)");
                    FateLedger.Add("learned-blind"); StoryFlags.Set("knows-blind");
                    yield return StoryUI.Say(Me, "(A blind god-beast. Then the quiet ones live, and the loud ones are eaten.)");
                }
                else
                {
                    Dormant.World.CameraShake.Shake(0.15f, 0.4f);
                    king.Play("Alert");
                    yield return StoryUI.Say(Me, "(Gravel skitters away under my feet - its head snaps up, it takes a step toward the slope -)");
                    yield return new WaitForSeconds(1.2f);
                    yield return StoryUI.Say(Me, "(...and stops. Turns back to the dead. As if it only wanted to know where I was.)");
                    StoryFlags.Set("king-alerted");
                }
                D.LockControl(false);
            }
            else
            {
                yield return StoryUI.Say(Me, "(I don't move until the sky goes grey. When I look again, the shelf is empty.)");
                StoryFlags.Set("slept-watch");
            }
            D.StopCoroutine(feed);
            if (king != null) Object.Destroy(king.gameObject);
            StoryUI.SetObjective("");
            StoryUI.Flash(Color.black, 3f);
            yield return new WaitForSeconds(1.5f);
            foreach (var a in new[] { _pHero, _pScholar, _pShifty }) if (a != null) a.Rise();
            HoldParty(false);
            yield return StoryUI.Say(N.Hero, "Dawn. Up. We climb while there's light.");
        }

        static IEnumerator Feed(StoryKing king, Vector3 shelf)
        {
            while (king != null)
            {
                Vector3 at = shelf + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
                yield return king.Swipe(at, Random.value < 0.5f ? "Rake_L" : "Rake_R");
                yield return new WaitForSeconds(Random.Range(1.5f, 3f));
            }
        }

        static IEnumerator StoneFall(Vector3 from, Vector3 to)
        {
            var st = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(st.GetComponent<Collider>());
            st.transform.localScale = Vector3.one * 0.3f; st.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial(); D.Track(st);
            float dur = 2.2f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y = Mathf.Lerp(from.y, to.y, t * t) + Mathf.Abs(Mathf.Sin(t * 18f)) * 0.6f * (1f - t);    // bouncing down the slope
                st.transform.position = p;
                st.transform.Rotate(400f * Time.deltaTime, 0f, 120f * Time.deltaTime);
                yield return null;
            }
            st.transform.position = to;
        }

        static IEnumerator ShiftyTheft()
        {
            var sh = _pShifty;
            D.LockControl(true);
            yield return StoryUI.Say(Me, "(Something tugging at my feet. Cold fingers on the laces.)");
            Vector3 f = D.Player.position - sh.transform.position; f.y = 0f; if (f.sqrMagnitude > 0.01f) sh.transform.rotation = Quaternion.LookRotation(f);
            sh.transform.position = StoryStage.Ground(D.Player.position - D.Player.forward * 1.2f);
            yield return StoryUI.Say(N.Shifty, "Shh. Shh. You owe me, boy. You owe me a fortune in gold. I'll settle for boots.");
            int pick = 0;
            yield return StoryUI.Choose(N.Shifty, new[] { StoryUI.Opt("Let him take them"), StoryUI.Opt("Fight him for them") }, i => pick = i);
            if (pick == 0)
            {
                StoryFlags.Clear("boots");
                yield return StoryUI.Say(Me, "(He's gone down the slope in the dark, my boots in his arms. Toward the shelf. Toward it.)");
                sh.gameObject.SetActive(false);
            }
            else
            {
                if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Lunge", 0.8f);
                yield return new WaitForSeconds(0.5f);
                sh.Die();
                FateLedger.KilledDormantHuman();
                yield return StoryUI.SpellAndWait("You have slain a dormant human, a thief.");
                yield return StoryUI.Say(N.Hero, "...What did you do? - No. I saw. He came for you.");
            }
            StoryFlags.Clear("shifty-alive");
            _pShifty = null;
            D.LockControl(false);
        }
    }
}
