using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    /// <summary>
    /// Act 7 - the Black Temple. Down from the cave and up the pilgrims' road around the mesa, hunted by sound; past the
    /// invisible guardians on the steps; the Mountain King in the hall; the altar.
    /// </summary>
    public static partial class StoryScript
    {
        static readonly Vector3[] CaveToRoad =
        {
            new Vector3(24f, 0f, 10f), new Vector3(24f, 0f, 45f), new Vector3(14f, 0f, 62f), new Vector3(2f, 0f, 78f), new Vector3(-9f, 0f, 93f), new Vector3(-17.2f, 0f, 103.6f),
        };
        static List<Vector3> _waystones;
        static List<Vector3> Waystones()
        {
            if (_waystones != null) return _waystones;
            _waystones = new List<Vector3>();
            var road = GameObject.Find("Level_WinterMountain/TempleRoad");
            if (road != null) foreach (Transform c in road.transform) _waystones.Add(c.position);
            if (_waystones.Count == 0) _waystones.AddRange(new[] { new Vector3(24f, 88f, 10f), new Vector3(-17.2f, 139.9f, 103.6f) });
            return _waystones;
        }

        // ------------------------------------------------------------------------------------------- the pilgrims' causeway
        // Between some waystones the mesa's flank is steeper than anyone can walk. The pilgrims built over those stretches:
        // slabs of stone at a walkable pitch, propped on pillars where the ground falls away.
        static float TerrainY(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            return t != null ? t.SampleHeight(p) + t.transform.position.y : StoryPoints.Ground(p).y;
        }

        static float MaxSlope(Vector3 a, Vector3 b)
        {
            float max = 0f; Vector3 prev = a; float py = TerrainY(a);
            for (int k = 1; k <= 25; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / 25f); float y = TerrainY(p);
                float h = new Vector2(p.x - prev.x, p.z - prev.z).magnitude;
                max = Mathf.Max(max, Mathf.Atan2(Mathf.Abs(y - py), h) * Mathf.Rad2Deg);
                prev = p; py = y;
            }
            return max;
        }

        static void Causeway(Vector3 a, Vector3 b, Transform root)
        {
            Vector3 flat = b - a; flat.y = 0f;
            int n = Mathf.Max(2, Mathf.CeilToInt(flat.magnitude / 2.1f));
            float seg = flat.magnitude / n, maxRise = seg * Mathf.Tan(40f * Mathf.Deg2Rad);
            var pts = new List<Vector3>();
            for (int i = 0; i <= n; i++) { Vector3 p = a + flat * (i / (float)n); p.y = TerrainY(p) + 0.05f; pts.Add(p); }
            for (int pass = 0; pass < 3; pass++)          // only ever raise: bridge the dips, spread the climbs
            {
                for (int i = 1; i < pts.Count; i++) { var q = pts[i]; q.y = Mathf.Max(q.y, pts[i - 1].y - maxRise); pts[i] = q; }
                for (int i = pts.Count - 2; i >= 0; i--) { var q = pts[i]; q.y = Mathf.Max(q.y, pts[i + 1].y - maxRise); pts[i] = q; }
            }
            // where an end was lifted off the ground, ramp down to it at an easy pitch so there's no wall to climb
            Vector3 along = flat.normalized; float easy = seg * Mathf.Tan(28f * Mathf.Deg2Rad);
            for (int guard = 0; guard < 12 && pts[0].y - TerrainY(pts[0]) > 0.2f; guard++)
            { Vector3 q = pts[0] - along * seg; q.y = Mathf.Max(TerrainY(q) + 0.05f, pts[0].y - easy); pts.Insert(0, q); }
            for (int guard = 0; guard < 12 && pts[pts.Count - 1].y - TerrainY(pts[pts.Count - 1]) > 0.2f; guard++)
            { Vector3 q = pts[pts.Count - 1] + along * seg; q.y = Mathf.Max(TerrainY(q) + 0.05f, pts[pts.Count - 1].y - easy); pts.Add(q); }
            var mat = StoryStage.RockMaterial();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 p0 = pts[i], p1 = pts[i + 1], dir = p1 - p0;
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = "CausewaySlab"; slab.transform.SetParent(root, true);
                var rot = Quaternion.LookRotation(dir);
                slab.transform.rotation = rot;
                slab.transform.localScale = new Vector3(2.4f, 0.35f, dir.magnitude + 0.25f);
                slab.transform.position = (p0 + p1) * 0.5f - rot * Vector3.up * 0.175f;
                slab.GetComponent<Renderer>().sharedMaterial = mat;
                float drop = p1.y - TerrainY(p1);
                if (drop > 0.8f)
                {
                    var pil = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(pil.GetComponent<Collider>());
                    pil.name = "CausewayPillar"; pil.transform.SetParent(root, true);
                    pil.transform.localScale = new Vector3(1.1f, drop + 0.6f, 1.1f);
                    pil.transform.position = new Vector3(p1.x, p1.y - (drop + 0.6f) * 0.5f, p1.z);
                    pil.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }
        }

        static void BuildCauseways()
        {
            if (GameObject.Find("PilgrimCauseway") != null) return;
            var root = new GameObject("PilgrimCauseway"); D.Track(root);
            var ws = Waystones();
            for (int i = 0; i < ws.Count - 1; i++)
                if (MaxSlope(ws[i], ws[i + 1]) > 40f) Causeway(ws[i], ws[i + 1], root.transform);
            Physics.SyncTransforms();
        }

        static int _stones;
        static StoryKing _hunter;

        // ------------------------------------------------------------------------------------------- the road
        static IEnumerator A7Path()
        {
            EnsureParty();
            HoldParty(true);
            SetPlayerCombat(StoryFlags.Has("sword") || StoryFlags.Has("hero-duel"));
            if (_pHero != null && StoryFlags.Has("hero-gone")) _pHero.gameObject.SetActive(false);      // he stayed on the path below
            if (_pScholar != null) { var f = _pScholar.GetComponent<StoryFollower>(); if (f != null) { f.hold = false; f.lag = 1.7f; } }    // slow, but still with you
            var pn = D.Player.GetComponent<PlayerNoise>() ?? D.Player.gameObject.AddComponent<PlayerNoise>();
            pn.enabled = true;
            _stones = 0;

            StoryUI.SetObjective("Reach the summit");
            yield return StoryUI.Say(Me, "(Something pulls at me - north-east, toward the black hill across the valley. As if it knows my name.)");
            var route = new List<Vector3>(CaveToRoad); route.AddRange(Waystones());
            StoryGuide.Show(route.ToArray());
            yield return D.WaitNear(CaveToRoad[CaveToRoad.Length - 1], 8f);
            yield return StoryUI.Say(Me, "(Stones standing by the road, carved with signs I almost understand. The pilgrims' way.)");

            // stone piles for lures along the road; stone causeways where the flank is too steep to walk
            BuildCauseways();
            var ws = Waystones();
            for (int i = 2; i < ws.Count - 1; i += 3) StonePile(StoryStage.Ground(ws[i] + new Vector3(1.8f, 0f, 1.2f)));
            D.StartCoroutine(ThrowInput());

            // the hunt starts a third of the way round the mesa
            int start = Mathf.Min(4, ws.Count - 1);
            yield return D.WaitNear(ws[start], 9f);
            Dormant.World.CameraShake.Shake(0.3f, 1.2f);
            StoryUI.Bark("", "(a roar, close, from the valley behind)");
            yield return StoryUI.Say(Me, "(It followed us. Of course it did. ...Walk. Don't run. Don't make a sound.)");
            Vector3 behind = ws[Mathf.Max(0, start - 2)];
            _hunter = StoryKing.Spawn(StoryStage.Ground(behind), 0f);
            D.Track(_hunter.gameObject);
            if (StoryFlags.Has("king-wounded")) StoryUI.Bark(Me, "(It's limping. Whatever the knight did to it, it bled for it.)");
            KingBrain.Attach(_hunter, false, 0);
            ObjectiveWithStones("Reach the summit - walk, don't run");

            var lost = D.StartCoroutine(LostOnTheMesa());
            yield return D.WaitNear("TempleSteps", 10f);
            D.StopCoroutine(lost);
            StoryGuide.Hide();

            // the guardians on the steps
            yield return Guardians();
        }

        /// <summary>
        /// A safety net for the mesa's flank: if Nael makes no headway toward the temple for a long while (stuck on the
        /// slope, lost in the dark), the Mark's pull offers to carry him the rest of the way.
        /// </summary>
        static IEnumerator LostOnTheMesa()
        {
            Vector3 goal = StoryPoints.Pos("TempleSteps");
            float best = D.FlatDistance(goal), since = Time.time;
            while (true)
            {
                float now = D.FlatDistance(goal);
                if (now < best - 4f) { best = now; since = Time.time; }
                if (Time.time - since > 50f && !StoryUI.ChoiceOpen)
                {
                    int pick = 1;
                    yield return StoryUI.Choose("The pull in your chest grows unbearable", new[]
                    {
                        StoryUI.Opt("Close your eyes and follow it"),
                        StoryUI.Opt("Keep looking for the way yourself"),
                    }, i => pick = i);
                    if (pick == 0)
                    {
                        D.LockControl(true);
                        StoryUI.Flash(Color.black, 3f);
                        yield return new WaitForSeconds(1.4f);
                        var ws = Waystones();
                        Vector3 last = ws[ws.Count - 1];
                        D.Teleport(StoryStage.Ground(last + (goal - last).normalized * 3f), Mathf.Atan2(goal.x - last.x, goal.z - last.z) * Mathf.Rad2Deg);
                        if (_hunter != null) _hunter.transform.position = StoryStage.Ground(ws[Mathf.Max(0, ws.Count - 4)]);
                        D.LockControl(false);
                        StoryUI.Bark(Me, "(I don't remember the climb. Only the cold, and something walking beside me that wasn't there.)");
                        yield break;
                    }
                    since = Time.time;
                }
                yield return new WaitForSeconds(1f);
            }
        }

        static void ObjectiveWithStones(string main)
        {
            string tip = _stones > 0 ? $"\n<size=19><color=#8C78AA>Q / LB - throw a stone to draw it away ({_stones})</color></size>" : "";
            StoryUI.SetObjective(main + tip);
        }

        static void StonePile(Vector3 at)
        {
            var root = new GameObject("StonePile"); root.transform.position = at; D.Track(root);
            for (int i = 0; i < 5; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root.transform, false);
                s.transform.localScale = Vector3.one * Random.Range(0.18f, 0.3f);
                s.transform.localPosition = new Vector3(Random.Range(-0.3f, 0.3f), 0.08f, Random.Range(-0.3f, 0.3f));
                s.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial();
            }
            bool taken = false;
            StoryInteractable.Add(root, "Pick up a few stones", 2f, () =>
            {
                taken = true; _stones += 3;
                Object.Destroy(root);
                ObjectiveWithStones(D.CurrentBeat == "a7-path" ? "Reach the summit - walk, don't run" : "Survive");
            }, () => !taken);
        }

        static IEnumerator ThrowInput()
        {
            while (true)
            {
                var k = UnityEngine.InputSystem.Keyboard.current; var g = UnityEngine.InputSystem.Gamepad.current;
                bool press = (k != null && k.qKey.wasPressedThisFrame) || (g != null && g.leftShoulder.wasPressedThisFrame);
                if (press && _stones > 0 && !StoryUI.ChoiceOpen && !D.ControlHeld)
                {
                    _stones--;
                    var cam = Camera.main;
                    Vector3 fwd = cam != null ? cam.transform.forward : D.Player.forward; fwd.y = 0f; fwd.Normalize();
                    D.StartCoroutine(ThrowStone(D.Player.position + Vector3.up * 1.4f, StoryStage.Ground(D.Player.position + fwd * 15f)));
                    ObjectiveWithStones(D.CurrentBeat == "a7-path" ? "Reach the summit - walk, don't run" : "Survive");
                }
                yield return null;
            }
        }

        static IEnumerator ThrowStone(Vector3 from, Vector3 to)
        {
            if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("Throw", 0.6f);
            var st = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(st.GetComponent<Collider>());
            st.transform.localScale = Vector3.one * 0.18f; st.GetComponent<Renderer>().sharedMaterial = StoryStage.RockMaterial();
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.75f)
            {
                st.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 3f;
                yield return null;
            }
            NoiseSystem.Emit(to, 26f, false);         // loud, far from you
            Object.Destroy(st, 3f);
        }

        /// <summary>Shimmering things on the steps. Not for men - for something marked. A larva shows what happens to the rest.</summary>
        static IEnumerator Guardians()
        {
            Vector3 steps = StoryPoints.Pos("TempleSteps");
            var glass = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.75f, 0.7f, 1f, 0.12f) };
            glass.SetFloat("_Surface", 1f); glass.SetFloat("_Blend", 0f);
            glass.SetOverrideTag("RenderType", "Transparent"); glass.renderQueue = 3000;
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); glass.SetInt("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            var guards = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(g.GetComponent<Collider>());
                g.name = "Guardian"; D.Track(g);
                g.transform.position = StoryStage.Ground(steps + new Vector3(-4.5f + i * 3f, 0f, 2f)) + Vector3.up * 1.6f;
                g.transform.localScale = new Vector3(1.1f, 1.7f, 1.1f);
                g.GetComponent<Renderer>().sharedMaterial = glass;
                g.AddComponent<Shimmer>();
                guards.Add(g);
            }
            yield return StoryUI.Say(Me, "(The air on the steps is wrong. It bends, like heat over a fire - but it's cold. Bitterly cold.)");
            // something follows Nael up from the road: the guardians take it apart
            var body = StoryActor.Spawn(N.Larva, ActorLook.Slave, StoryStage.Ground(steps - new Vector3(-6f, 0f, 10f)), 0f);
            D.Track(body.gameObject);
            var larva = LarvaBrain.Make(body, 30);
            larva.speed = 3.4f;
            StoryUI.Bark(Me, "(A larva - it came up the road behind me -)");
            float until = Time.time + 8f;
            while (larva != null && !larva.Dead && Time.time < until)
            {
                foreach (var g in guards)
                    if ((g.transform.position - body.transform.position).magnitude < 3.2f)
                    {
                        StoryUI.Flash(new Color(0.85f, 0.85f, 1f, 0.3f), 0.25f);
                        Dormant.World.CameraShake.Shake(0.1f, 0.2f);
                        larva.Health.TakeDamage(9999, null);
                        break;
                    }
                yield return null;
            }
            if (larva != null && !larva.Dead) larva.Health.TakeDamage(9999, null);
            yield return StoryUI.Say(Me, "(Cut to pieces. By nothing. ...And they let me through. Something on me, in me, they recognise.)");
            StoryUI.Spell($"Your attribute [{N.AttrDivinity}] stirs.");
        }

        sealed class Shimmer : MonoBehaviour
        {
            Vector3 _s; float _seed;
            void Start() { _s = transform.localScale; _seed = Random.value * 10f; }
            void Update() { transform.localScale = _s + new Vector3(Mathf.Sin(Time.time * 7f + _seed), Mathf.Sin(Time.time * 5f + _seed) * 0.6f, Mathf.Cos(Time.time * 6f + _seed)) * 0.05f; }
        }

        // ------------------------------------------------------------------------------------------- the hall
        internal static void KingDeath() { StoryFlags.Add("king-deaths", 1); FateLedger.Penalty(2); }

        static IEnumerator A7King()
        {
            var pn = D.Player.GetComponent<PlayerNoise>() ?? D.Player.gameObject.AddComponent<PlayerNoise>();
            pn.enabled = true;
            SetPlayerCombat(true);
            Vector3 door = StoryPoints.Pos("TempleDoor"), centre = StoryPoints.Pos("HallCentre"), altarAt = StoryPoints.Pos("Altar");
            var altar = BuildAltar(altarAt);
            var king = StoryKing.Spawn(D.FlatDistance(door)<10f ? centre : StoryStage.Ground(door),0f);
            D.Track(king.gameObject);
            D.FaceToward(king.transform.position);
            yield return king.Face(D.Player.position,360f);
            StoryUI.Bark(Me,"(The Mountain King. Only the altar can finish it.)");

            int deaths = StoryFlags.Get("king-deaths");
            int hp = Mathf.RoundToInt(1400f * Mathf.Max(0.75f, 1f - 0.05f * deaths) * (StoryFlags.Has("king-wounded") ? 0.85f : 1f));
            var brain = KingBrain.Attach(king, true, hp);
            BossEncounterHook(king.gameObject);           // the appraisal times the fight and counts the hits taken in it
            brain.arenaCentre = centre;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if ((t.name == "Rubble" || t.name == "FallenSlab") && (t.position - centre).magnitude < 16f) brain.larvaSpots.Add(t.position);
            if (brain.larvaSpots.Count == 0)
            {
                brain.larvaSpots.Add(centre + Vector3.right*8);
                brain.larvaSpots.Add(centre - Vector3.right*8);
            }
            bool broken = false; brain.onBroken = () => broken = true;
            // the boss's death costs: the Spell is merciful, not free
            D.PlayerHealth.Died += KingDeath;

            bool bell = StoryFlags.Has("bell") && !StoryFlags.Has("bell-used");
            if (bell)
                StoryInteractable.Add(D.Player.gameObject, $"Ring the {N.SilverBell} - and get away from it", 30f, () => D.StartCoroutine(BossBell(brain)),
                    () => brain && StoryFlags.Has("bell") && !StoryFlags.Has("bell-used") && !broken, -2);
            NoiseSystem.Emit(D.Player.position,60f,true);
            StoryUI.SetObjective("Defeat the King   /   Left click to strike   /   Tap Shift to dodge" +
                (bell ? "   /   E to ring the bell" : ""));
            while (!broken)
            {
                StoryUI.BossBar(N.MountainKing, brain.Health != null ? brain.Health.Current / (float)brain.Health.Max : 0f);
                yield return null;
            }
            D.PlayerHealth.Died -= KingDeath;
            StoryUI.BossBar("", -1f);

            // beaten, not dead: the altar finishes it
            yield return StoryUI.Say(Me, "(It's down. On its knees. And still breathing - five dead eyes, and still breathing.)");
            StoryUI.SetObjective("Approach the purple altar and press E");
            D.FaceToward(altarAt);
            StoryGuide.Show(altarAt);
            D.StartCoroutine(CrawlAfter(king, altarAt));
            yield return D.WaitNear(altarAt, 2.6f);
            bool bled = false;
            StoryInteractable.Add(altar, "Lay your bleeding hands on the altar", 2.8f, () => bled = true, () => !bled, 3);
            yield return D.WaitUntil(() => bled);
            StoryGuide.Hide();
            D.LockControl(true);
            StoryUI.SetObjective("");
            if (PlayerSlaveVisual.Instance != null) PlayerSlaveVisual.Instance.Act("IdleLook", 2f);
            yield return StoryUI.Say(Me, "(The stone is warm. It drinks. My blood runs into it like water into sand.)");
            yield return StoryUI.SpellAndWait("The gods are dead. Yet one of them is still listening.", $"{N.ShadowGod} sends a blessing from beyond the grave.");
            yield return ShadowsTake(king, centre);
            FateLedger.Add("king-slain"); FateLedger.Add("blessing"); FateLedger.KilledTyrant();
            yield return StoryUI.SpellAndWait($"You have slain an awakened tyrant, {N.MountainKing}.");
            D.LockControl(false);
            var noise = D.Player.GetComponent<PlayerNoise>(); if (noise != null) noise.enabled = false;
        }

        static void BossEncounterHook(GameObject boss) => Dormant.World.BossEncounter.NotifyBossSpawned(boss);

        static GameObject BuildAltar(Vector3 at)
        {
            var root = new GameObject("BlackAltar"); root.transform.position = at; D.Track(root);
            var obs = StoryStage.SceneMaterial("FC_CarvedStone") ?? StoryStage.RockMaterial();
            var rune = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.1f, 0.04f, 0.2f) }; rune.EnableKeyword("_EMISSION"); rune.SetColor("_EmissionColor", new Color(0.45f, 0.16f, 1.1f));
            void Part(Vector3 at2, Vector3 size, Material mat, float turn = 0f, float tilt = 0f)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube); c.transform.SetParent(root.transform, false); c.transform.localPosition = at2; c.transform.localScale = size;
                c.transform.localRotation = Quaternion.Euler(tilt, turn, 0f); c.GetComponent<Renderer>().sharedMaterial = mat; if (mat == rune || tilt != 0f) Object.Destroy(c.GetComponent<Collider>());
            }
            // a slab over a narrower foot, channels cut in the top for the blood, four broken standing stones round it
            Part(new Vector3(0f, 1.12f, 0f), new Vector3(2.7f, 0.2f, 1.7f), obs); Part(new Vector3(0f, 0.34f, 0f), new Vector3(2.5f, 0.22f, 1.55f), obs);
            Part(new Vector3(0f, 1.225f, 0f), new Vector3(1.9f, 0.015f, 0.05f), rune); Part(new Vector3(-0.5f, 1.225f, 0f), new Vector3(0.05f, 0.015f, 1.1f), rune); Part(new Vector3(0.5f, 1.225f, 0f), new Vector3(0.05f, 0.015f, 1.1f), rune);
            foreach (float side in new[] { -1f, 1f }) Part(new Vector3(0f, 0.72f, 0.655f * side), new Vector3(1.1f, 0.05f, 0.02f), rune);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f, tall = 1.9f + 0.45f * i;
                Part(new Vector3(2.5f * sx, tall * 0.45f, 1.9f * sz), new Vector3(0.55f, tall, 0.42f), obs, 25f * sx * sz, 5f * sz);
            }
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.SetParent(root.transform, false);
            block.transform.localScale = new Vector3(2.0f, 1.04f, 1.25f); block.transform.localPosition = Vector3.up * 0.52f;
            block.GetComponent<Renderer>().sharedMaterial = obs;
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.SetParent(root.transform, false);
            step.transform.localScale = new Vector3(3.2f, 0.25f, 2.3f); step.transform.localPosition = Vector3.up * 0.12f;
            step.GetComponent<Renderer>().sharedMaterial = obs;
            var l = new GameObject("AltarGlow").AddComponent<Light>(); l.transform.SetParent(root.transform, false);
            l.transform.localPosition = Vector3.up * 1.6f; l.type = LightType.Point; l.range = 6f; l.intensity = 1.6f; l.color = new Color(0.45f, 0.25f, 0.85f);
            return root;
        }

        static IEnumerator CrawlAfter(StoryKing king, Vector3 altar)
        {
            king.Play("Locomotion");
            while (king != null)
            {
                Vector3 target = Vector3.Lerp(king.transform.position, D.Player.position, 0.5f);
                if ((D.Player.position - king.transform.position).magnitude > 5f) yield return king.WalkTo(target, 1.1f);
                else yield return null;
            }
        }

        static IEnumerator BossBell(KingBrain brain)
        {
            StoryFlags.Clear("bell"); StoryFlags.Set("bell-used");
            Vector3 at = D.Player.position;
            var spot = new GameObject("BellOnTheFloor"); spot.transform.position = at; D.Track(spot);
            StoryUI.Bark(Me, "(Ring it, drop it, run -)");
            NoiseSystem.Emit(at, 60f, false);
            for (int i = 0; i < 6; i++) { yield return new WaitForSeconds(0.45f); NoiseRing.Spawn(at, 12f); }
            // it hurls itself at the sound, and crashes into the floor where the bell lies
            yield return new WaitForSeconds(0.6f);
            if (!brain || brain.Broken) yield break;
            Vector3 d = brain.transform.position - at; d.y = 0f;
            if (d.magnitude < 5f) { brain.Stagger(4.5f); StoryUI.Bark(Me, "(It slammed into the stone - now, NOW -)"); }
            else
            {
                NoiseSystem.Emit(at, 60f, false);
                yield return new WaitForSeconds(1.5f);
                if (!brain || brain.Broken) yield break;
                brain.Stagger(4.5f);
                StoryUI.Bark(Me, "(It's tearing at the floor where the bell is - now -)");
            }
        }

        /// <summary>The blessing: every shadow in the hall stands up and takes hold of the tyrant.</summary>
        static IEnumerator ShadowsTake(StoryKing king, Vector3 centre)
        {
            var dark = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.01f, 0f, 0.02f) };
            var columns = new List<Vector3>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Shaft" && (t.position - centre).magnitude < 20f && t.position.y < 64f) columns.Add(new Vector3(t.position.x, centre.y, t.position.z));
            if (columns.Count == 0) for (int i = 0; i < 8; i++) columns.Add(centre + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 9f);
            var tendrils = new List<Transform>();
            foreach (var c in columns)
            {
                var t = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(t.GetComponent<Collider>());
                t.name = "ShadowTendril"; t.GetComponent<Renderer>().sharedMaterial = dark; D.Track(t);
                tendrils.Add(t.transform);
                t.transform.position = c;
                t.transform.localScale = new Vector3(0.35f, 0.1f, 0.35f);
            }
            Dormant.World.CameraShake.Shake(0.3f, 3f);
            StoryUI.Flash(new Color(0.02f, 0f, 0.05f, 0.6f), 1.5f);
            Vector3 kp = king != null ? king.transform.position + Vector3.up * 2f : centre;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
            {
                for (int i = 0; i < tendrils.Count; i++)
                {
                    Vector3 from = columns[i];
                    Vector3 to = Vector3.Lerp(from, kp, t);
                    Vector3 mid = (from + to) * 0.5f + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2f;
                    float len = (to - from).magnitude;
                    tendrils[i].position = mid;
                    tendrils[i].rotation = Quaternion.FromToRotation(Vector3.up, (to - from).normalized + Vector3.up * 0.0001f);
                    tendrils[i].localScale = new Vector3(0.35f, Mathf.Max(0.1f, len * 0.5f), 0.35f);
                }
                yield return null;
            }
            if (king != null)
            {
                king.Play("Death", 0.2f);
                StoryUI.Bark("", "(no roar. Not even a sound. The dark simply closes, and the tyrant is inside it.)");
                Vector3 k0 = king.transform.position;
                for (float t = 0f; t < 1f; t += Time.deltaTime / 2.5f)
                {
                    king.transform.position = k0 - Vector3.up * (t * t * 4.5f);
                    yield return null;
                }
                king.gameObject.SetActive(false);
            }
            foreach (var t in tendrils) if (t != null) Object.Destroy(t.gameObject, 1f);
            yield return new WaitForSeconds(1f);
        }
    }
}
