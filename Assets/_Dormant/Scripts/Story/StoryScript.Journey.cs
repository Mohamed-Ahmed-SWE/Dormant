using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using N = Dormant.Story.StoryNames;

namespace Dormant.Story
{
    public static partial class StoryScript
    {
        // Centreline samples from FrozenCitadel/Data/layout_state.json, converted to Unity axes.
        static readonly Vector3[] WestBend = {
            new Vector3(-24.422f,27.318f,-98.345f),
            new Vector3(-32.396f,28.438f,-97.709f),
            new Vector3(-40.361f,29.558f,-96.962f),
            new Vector3(-48.31f,30.678f,-96.057f),
            new Vector3(-56.21f,31.798f,-94.813f),
            new Vector3(-63.723f,32.918f,-92.13f),
            new Vector3(-70.068f,34.038f,-87.381f),
            new Vector3(-71.513f,35.157f,-79.918f),
            new Vector3(-66.395f,36.276f,-73.963f),
            new Vector3(-58.922f,37.396f,-71.232f),
            new Vector3(-50.979f,38.516f,-70.325f),
            new Vector3(-42.991f,39.636f,-69.895f),
            new Vector3(-38.997f,40.196f,-69.668f)
        };
        static readonly Vector3[] EastPass = {
            new Vector3(-29.026f,41.596f,-68.915f),
            new Vector3(-21.052f,42.716f,-68.267f),
            new Vector3(-13.076f,43.836f,-67.658f),
            new Vector3(-5.098f,44.956f,-67.058f),
            new Vector3(2.879f,46.076f,-66.452f),
            new Vector3(10.854f,47.196f,-65.828f),
            new Vector3(18.827f,48.316f,-65.171f),
            new Vector3(26.796f,49.436f,-64.459f),
            new Vector3(34.754f,50.556f,-63.647f),
            new Vector3(42.687f,51.676f,-62.614f),
            new Vector3(43.675f,51.816f,-62.463f)
        };
        static readonly Vector3[] HighRoad = {
            new Vector3(54.45f,53.356f,-60.279f),
            new Vector3(61.838f,54.476f,-57.264f),
            new Vector3(68.097f,55.596f,-52.387f),
            new Vector3(69.972f,56.715f,-44.916f),
            new Vector3(64.621f,57.835f,-39.276f),
            new Vector3(57.041f,58.955f,-36.784f),
            new Vector3(49.136f,60.075f,-35.57f),
            new Vector3(41.175f,61.195f,-34.787f),
            new Vector3(33.201f,62.315f,-34.14f),
            new Vector3(31.208f,62.595f,-33.982f)
        };
        static readonly Vector3[] OutpostRoad = {
            new Vector3(21.245f,63.995f,-33.125f),
            new Vector3(13.28f,65.115f,-32.377f),
            new Vector3(5.306f,66.235f,-31.728f),
            new Vector3(-2.667f,67.355f,-31.078f),
            new Vector3(-10.631f,68.475f,-30.322f),
            new Vector3(-18.56f,69.595f,-29.264f),
            new Vector3(-26.356f,70.715f,-27.486f),
            new Vector3(-33.678f,71.834f,-24.343f),
            new Vector3(-35.653f,72.952f,-17.519f),
            new Vector3(-30.05f,74.072f,-12.023f),
            new Vector3(-22.155f,75.192f,-11.18f),
            new Vector3(-14.182f,76.312f,-11.817f),
            new Vector3(-6.224f,77.432f,-12.624f),
            new Vector3(1.688f,78.552f,-13.807f),
            new Vector3(9.5f,79.658f,-15f),
            new Vector3(17,79.8f,-15), new Vector3(24,79.8f,-15)
        };
        static readonly Vector3[] SummitStairs = {
            new Vector3(24,80,-3), new Vector3(24,88,12.65f), new Vector3(24,96.6f,30),
            new Vector3(24,105.2f,48.7f), new Vector3(12.81f,113.8f,63.62f),
            new Vector3(2.37f,122.4f,77.54f), new Vector3(-8.07f,131,91.46f),
            new Vector3(-17.16f,140,103.58f), new Vector3(-21,140,109)
        };

        static IEnumerator CaravanMarch()
        {
            yield return A1March();
            StoryUI.SetObjective("Rest by the fire");
            yield return A1Camp();
            if (StoryFlags.Get("berries") >= 4)
            {
                StoryFlags.Set("bloodbane-blade");
                StoryUI.Bark(Me,"(Bloodbane on the edge. It should weaken the beasts.)");
            }
            else StoryFlags.Clear("bloodbane-blade");
            _march.ChainPlayer(false);
            StoryUI.Bark(N.Hero,"Cut them loose! Hold the road while we get the wounded out!");
        }

        static void OnFoot()
        {
            StoryFlags.Set("unchained");
            SetPlayerCombat(true);
            D.LockControl(false);
        }

        /// <summary>True once the player has climbed past the end of a stretch of road, whichever way he went up.</summary>
        static bool Above(Vector3 end) => D.Player.position.y > end.y + 2.5f;

        static IEnumerator Hike(string objective, Vector3[] path, params int[] ambushes)
        {
            OnFoot();
            D.FaceToward(path[0]);
            StoryUI.SetObjective(objective + "   /   Follow the violet light");
            Vector3 end = path[path.Length-1];
            for (int i = 0; i < path.Length; i++)
            {
                var point = path[i];
                if (System.Array.IndexOf(ambushes,i) >= 0) Ambush(path[Mathf.Min(i+1,path.Length-1)]);
                StoryGuide.Show(point);
                if (Application.isEditor && StoryAutoPilot.Active) StoryAutoPilot.Path.Add(point);
                // Accept the width of the trail and skip a missed marker when already farther up the road.
                while (D.FlatDistance(point) > (i == path.Length-1 ? 3f : 4.2f))
                {
                    if (Above(end)) { i = path.Length; break; }
                    bool ahead = false;
                    for (int j = i+1; j < path.Length; j++)
                        if (D.FlatDistance(path[j]) < 4f && Mathf.Abs(D.Player.position.y-path[j].y)<3f)
                        {
                            for (int q = i+1; q < j; q++) if (System.Array.IndexOf(ambushes,q) >= 0) Ambush(path[Mathf.Min(j+1,path.Length-1)]);
                            i = j-1; ahead = true; break;
                        }
                    if (ahead) break;
                    yield return null;
                }
            }
            if (Application.isEditor && StoryAutoPilot.Active) StoryAutoPilot.Path.Clear();
            StoryGuide.Hide();
        }

        // ------------------------------------------------------------------ the beasts of the mountain
        static int _packs;

        /// <summary>One beast: a larva that crawls at you, or a wolf of the King's pack.</summary>
        static Dormant.Combat.Health Beast(Vector3 at, bool wolf, int hp)
        {
            at = StoryStage.Ground(at);
            if (!wolf)
            {
                var l = SpawnLarva(at, StoryFlags.Has("bloodbane-blade") ? hp - 15 : hp);
                l.canStrangle = false; l.speed = 4.1f; l.windup = 0.6f; l.cooldown = 1.35f;
                return l.Health;
            }
            Vector3 to = D.Player.position - at;
            var w = Dormant.Enemies.CreatureVisuals.CreateEnemy(Dormant.Enemies.EnemyType.BellHound, Dormant.Enemies.EnemyRank.Normal, at + Vector3.up * 0.05f, Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg, 0f, null);
            w.name = "Mountain Wolf"; D.Track(w);
            w.GetComponent<Dormant.Enemies.EnemyBrain>().Provoke(D.Player.gameObject); w.GetComponent<Dormant.Enemies.EnemyBrain>().SetHealth(Mathf.RoundToInt(hp*0.75f));
            return w.GetComponent<Dormant.Combat.Health>();
        }

        /// <summary>A place a beast can really come from: open ground near the player, at his height, with nothing solid in between.</summary>
        static bool OpenGround(float near, float far, Vector3 prefer, out Vector3 at)
        {
            Vector3 me = D.Player.position; prefer.y = 0f; float yaw = prefer.sqrMagnitude > 0.01f ? Mathf.Atan2(prefer.x,prefer.z)*Mathf.Rad2Deg : 0f;
            for (int k = 0; k < 24; k++)
            {
                float a = yaw + (k%2 == 0 ? 1f : -1f) * k * 7.5f + Random.Range(-6f,6f), d = Random.Range(near,far);
                at = StoryStage.Ground(me + Quaternion.Euler(0f,a,0f) * Vector3.forward * d);
                if (Mathf.Abs(at.y - me.y) > 3.2f) continue;
                Vector3 eye = me + Vector3.up*1.1f, there = at + Vector3.up*1.1f; bool clear = true;
                foreach (var h in Physics.RaycastAll(eye,(there-eye).normalized,(there-eye).magnitude,~0,QueryTriggerInteraction.Ignore))
                    if (!(h.collider is CharacterController) && !h.collider.GetComponentInParent<Dormant.Combat.Health>() && !h.collider.GetComponentInParent<StoryActor>()) { clear = false; break; }
                if (clear) return true;
            }
            at = me; return false;
        }

        /// <summary>A pack on the road ahead. It hunts the player but the way on stays open: fight or run.</summary>
        static void Ambush(Vector3 ahead)
        {
            _packs++;
            int n = 2 + _packs%2;
            for (int i = 0; i < n; i++)
                if (OpenGround(9f,14f,ahead - D.Player.position,out var at)) Beast(at, (i + _packs)%2 == 0, 70);
            Dormant.Audio.GameAudio.PlayAt("Howl", ahead, 0.8f, 90f);
            StoryUI.Bark(Me, _packs%2 == 0 ? "(On the road ahead. Eyes.)" : "(They've caught my scent.)");
        }

        /// <summary>
        /// A stand against a number of beasts, not a clock. They come to wherever the player is, a few at a time, and it ends when the last one falls.
        /// Leaving the place does not freeze the story: get far enough up the road and it simply goes on.
        /// </summary>
        static IEnumerator Defence(string label, Vector3 centre, Vector3 axis, int count, int together, int hp)
        {
            OnFoot();
            D.PlayerHealth.Heal(2);
            var live = new List<Dormant.Combat.Health>();
            int sent = 0, fallen = 0, shown = -1; float waveAt = 0f;
            while (fallen < count)
            {
                int down = live.RemoveAll(h => !h || h.IsDead);
                if (down > 0) { if ((fallen + down)/3 > fallen/3) D.PlayerHealth.Heal(1); fallen += down; }
                if (D.FlatDistance(centre) > 42f || Above(centre + Vector3.up*3f)) { StoryUI.Bark(Me,"(No time to finish them. Up. Keep going up.)"); yield break; }
                if (sent < count && live.Count < together && Time.time >= waveAt && !D.PlayerHealth.IsDead)
                {
                    Vector3 side = axis * (sent%2 == 0 ? 1f : -1f);
                    if (!OpenGround(7f,12f,side,out var at)) at = centre + side*6f;
                    if (Vector3.Dot(D.Player.forward,at-D.Player.position) < 0 && sent > 0) StoryUI.Bark(Me,"(Behind me!)");
                    var b = Beast(at, sent%3 == 2, hp); live.Add(b);
                    if (sent == 0) D.FaceToward(at);
                    sent++; waveAt = Time.time + (live.Count < 2 ? 0.8f : 3.5f);
                }
                int left = count - fallen;
                if (left != shown) { shown = left; StoryUI.SetObjective($"{label}   /   {left} left   /   Left click to strike, tap Shift to dodge"); }
                yield return null;
            }
            StoryGuide.Hide();
            D.PlayerHealth.Heal(2);
        }

        static bool _kingSeen;

        /// <summary>The first sight of the King: the slope comes down, he lands on the road, roars, and climbs back into the dark. Now you know what waits at the top.</summary>
        static IEnumerator KingShowsHimself(StoryStage.PlatformInfo pf, Vector3 field)
        {
            D.LockControl(true); D.PlayerHealth.SetInvulnerable(9f);
            Vector3 land = StoryStage.Ground(field + pf.along * 9f);
            D.FaceToward(land + Vector3.up*3f);
            D.StartCoroutine(Rockfall(null, pf, 2.2f));
            StoryUI.Bark(N.Veteran, "Rockfall! Against the wall, move!");
            yield return new WaitForSeconds(3.1f);
            Vector3 back = field - land; var king = StoryKing.Spawn(land + Vector3.up*30f, Mathf.Atan2(back.x,back.z)*Mathf.Rad2Deg); D.Track(king.gameObject);
            yield return king.Land(land);
            StoryRocks.Puff(land, 2.4f, 40);
            yield return new WaitForSeconds(0.35f);
            king.Play("Rake_R"); Dormant.Audio.GameAudio.PlayAt("Roar_0", land, 1f, 120f); Dormant.World.CameraShake.Shake(0.4f, 1.3f);
            StoryUI.Bark(Me, "(Four arms. Blind eyes. That isn't a beast... that is their King.)");
            yield return new WaitForSeconds(2.2f);
            Vector3 from = king.transform.position; king.Play("Lunge"); StoryRocks.Puff(from, 2f, 30);
            for (float t = 0f; t < 1f && king != null; t += Time.deltaTime/1.1f)
            { king.transform.position = from + (pf.along*8f - pf.outward*16f)*t + Vector3.up*(34f*t - 8f*t*t); yield return null; }
            if (king != null) Object.Destroy(king.gameObject);
            D.LockControl(false);
            StoryUI.Bark(N.Hero, "It went up. It left its children for us!");
            _kingSeen = true;
        }

        static IEnumerator CaravanFight()
        {
            _larvae.Clear(); _packs = 0;
            var pf = Shelter();
            Vector3 field = CampSpot(pf.fire + pf.outward*3f);
            D.Teleport(field - pf.along*2,Quaternion.LookRotation(pf.along).eulerAngles.y);
            if (!_kingSeen) yield return KingShowsHimself(pf, field);
            yield return Defence("Protect the caravan",field,pf.along,7,3,70);
            StoryUI.Bark(Me, "(The trail west is our only way out.)");
            yield return Hike("Climb the western switchback", WestBend, 2, 7);
        }

        static IEnumerator Pass()
        {
            StoryUI.Bark(N.Hero, "See that bend up ahead? They can hit us from both sides.");
            EnsureParty();
            yield return Hike("Reach the eastern pass", EastPass, 3);
            yield return Defence("Hold the pass",EastPass[EastPass.Length-1],Vector3.right,8,3,85);
        }

        static IEnumerator BloodTrail()
        {
            yield return Hike("Track the blood around the ridge", HighRoad, 1, 6);
            yield return StoryUI.Say(Me,"(Fresh blood. Someone made it past the beasts. Those tracks lead uphill.)");
            var wounded = StoryActor.Spawn(N.Scholar,ActorLook.Slave,StoryPoints.Pos("BloodRocks"),0);
            D.Track(wounded.gameObject);
            wounded.Hands.chained = false;
            wounded.Collapse();
            D.FaceToward(wounded.transform.position);
            int choice = 0;
            yield return StoryUI.Choose("The scholar is freezing. Something is moving above him.",new[]{
                StoryUI.Opt("Help him reach the terrace"),
                StoryUI.Opt("Take his draught and go on alone")
            }, i=>choice=i);
            if (choice == 0)
            {
                StoryFlags.Set("scholar-alive");
                wounded.gameObject.SetActive(false);
                var escort = StoryActor.Spawn(N.Scholar,ActorLook.Slave,wounded.transform.position,0);
                D.Track(escort.gameObject);
                escort.Hands.chained=false;
                StoryFollower.Follow(escort,D.Player,0);
                StoryUI.Bark(N.Scholar,"I saw it hunting. The King follows sound. A bell could buy you time.");
            }
            else
            {
                StoryFlags.Clear("scholar-alive");
                D.Player.GetComponent<Dormant.Player.PlayerInventory>().AddConsumable("healing_draught",1);
            }
            yield return Hike("Reach the torchlit terrace", OutpostRoad, 3, 9);
        }

        static IEnumerator LastStand()
        {
            var centre = new Vector3(24,79.8f,-15);
            StoryUI.Bark(N.Veteran,"Guard the stairs! The last of us are still coming up the road.");
            yield return Defence("Defend the terrace",centre,Vector3.left,10,4,95);
            yield return Refuge();
        }

        static IEnumerator Ascent()
        {
            StoryUI.Bark(Me,"(Seven flights. At the top, the King.)");
            yield return Hike("Climb the seven flights to the summit", SummitStairs, 2);
            D.PlayerHealth.Heal(D.PlayerHealth.Max);
            StoryUI.Bark(Me,"(The gate is open. There's no going back.)");
        }
    }
}
