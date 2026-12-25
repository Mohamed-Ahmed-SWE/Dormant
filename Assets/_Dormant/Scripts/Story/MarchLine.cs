using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Act 1's chained march: a line of slaves chained wrist to wrist walking up the mountain road behind the supply wagon,
    /// soldiers with torches alongside, the veteran with the whip near the player, and the young soldier (Hero) walking the
    /// line. The player is one link in the chain: free to drift and lag a little, but the chain drags him along.
    ///
    /// Distances are along the road (a smoothed path through StoryPoints.MarchRoute, heights from the terrain).
    /// Story events hook onto the player's distance with At(metres, action).
    /// </summary>
    [DefaultExecutionOrder(300)]
    public sealed class MarchLine : MonoBehaviour
    {
        // ---- tuning ----
        public float pace = 1.65f;           // m/s
        public float spacing = 1.55f;        // m between slaves
        public float slack = 1.25f;          // how far the player can stray from his link
        const int AheadSlaves = 10, BehindSlaves = 2;

        // ---- path ----
        readonly List<Vector3> _p = new List<Vector3>();
        readonly List<float> _d = new List<float>();
        readonly List<Vector3> _out = new List<Vector3>();     // horizontal unit vector toward the drop
        float _len;
        Terrain _terrain;

        // ---- cast ----
        public readonly List<StoryActor> line = new List<StoryActor>();   // front to back; null = the player's link
        public int PlayerIndex { get; private set; }
        public StoryActor BroadShoulders, Shifty, Scholar, Veteran, Hero;
        public readonly List<StoryActor> soldiers = new List<StoryActor>();
        readonly List<float> _soldierOffset = new List<float>(), _soldierLat = new List<float>(), _soldierPhase = new List<float>();
        Transform _wagon; readonly List<Transform> _oxen = new List<Transform>();
        Quaternion _wagonFix = Quaternion.identity;
        LineRenderer _chain;

        // ---- state ----
        public float Head { get; private set; }
        public bool moving = true;
        public float PlayerS => Head - PlayerIndex * spacing;
        public float Length => _len;
        public bool Arrived => PlayerS >= _len - (AheadSlaves * spacing + 6f);
        public float TautSeconds { get; private set; }
        public bool PlayerChained = true;
        /// <summary>When set, the player's chain is held at this point instead of his place in the walking line (the camp).</summary>
        public Vector3? anchor;
        float _heroS, _heroDir = 1f, _vetLookUntil, _vetNextLook;
        readonly List<KeyValuePair<float, Action>> _events = new List<KeyValuePair<float, Action>>();

        StoryDirector D => StoryDirector.Instance;

        // =========================================================================================== build
        public static MarchLine Build(StoryDirector d)
        {
            var go = new GameObject("MarchLine");
            d.Track(go);
            var m = go.AddComponent<MarchLine>();
            m.BuildPath();
            m.BuildCast();
            return m;
        }

        void BuildPath()
        {
            _terrain = Terrain.activeTerrain;
            var r = StoryPoints.MarchRoute;
            var raw = new List<Vector3>();
            foreach (var v in r) raw.Add(new Vector3(v.x, 0f, v.y));
            // Catmull-Rom through the route, a sample every ~1 m
            for (int i = 0; i < raw.Count - 1; i++)
            {
                Vector3 p0 = raw[Mathf.Max(0, i - 1)], p1 = raw[i], p2 = raw[i + 1], p3 = raw[Mathf.Min(raw.Count - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2)));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    _p.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            _p.Add(raw[raw.Count - 1]);
            for (int i = 0; i < _p.Count; i++) _p[i] = new Vector3(_p[i].x, H(_p[i]), _p[i].z);
            _d.Add(0f);
            for (int i = 1; i < _p.Count; i++) _d.Add(_d[i - 1] + Flat(_p[i] - _p[i - 1]).magnitude);
            _len = _d[_d.Count - 1];
            Vector3 centre = new Vector3(0f, 0f, 110f);
            for (int i = 0; i < _p.Count; i++)
            {
                Vector3 tan = Tangent(i);
                Vector3 right = Vector3.Cross(Vector3.up, tan).normalized;
                // the drop is on the downhill side of the road (the road is cut into a slope, so the lower side is the outside)
                float hl = H(_p[i] - right * 5f), hr = H(_p[i] + right * 5f);
                _out.Add(hr < hl ? right : -right);
            }
        }

        float H(Vector3 p) => StoryPoints.Ground(p).y;      // the real walkable surface (road meshes + terrain), not just the heightmap
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        Vector3 Tangent(int i) => Flat(_p[Mathf.Min(_p.Count - 1, i + 1)] - _p[Mathf.Max(0, i - 1)]).normalized;

        int Seg(float s)
        {
            int lo = 0, hi = _d.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (_d[mid] <= s) lo = mid; else hi = mid; }
            return lo;
        }

        /// <summary>Point on the road at distance s (extrapolated before the start / after the end) plus a sideways offset toward the drop.</summary>
        public Vector3 At(float s, float lateral = 0f)
        {
            Vector3 p; Vector3 o;
            if (s <= 0f) { Vector3 t = Tangent(0); p = _p[0] + t * s; o = _out[0]; }
            else if (s >= _len) { Vector3 t = Tangent(_p.Count - 1); p = _p[_p.Count - 1] + t * (s - _len); o = _out[_out.Count - 1]; }
            else
            {
                int i = Seg(s); float k = Mathf.InverseLerp(_d[i], _d[i + 1], s);
                p = Vector3.Lerp(_p[i], _p[i + 1], k); o = Vector3.Slerp(_out[i], _out[i + 1], k);
            }
            p += o * lateral;
            p.y = H(p);
            return p;
        }

        public Vector3 TangentAt(float s) => Tangent(Mathf.Clamp(Seg(Mathf.Clamp(s, 0f, _len)), 0, _p.Count - 1));
        public Vector3 OutwardAt(float s) => _out[Mathf.Clamp(Seg(Mathf.Clamp(s, 0f, _len)), 0, _out.Count - 1)];

        void BuildCast()
        {
            PlayerIndex = AheadSlaves + 1;
            Head = PlayerIndex * spacing;                  // the player's link starts at the route's first point
            int total = AheadSlaves + 1 + 1 + 2 + BehindSlaves;   // ... Broad-Shoulders, player, Shifty, Scholar, ...
            for (int i = 0; i < total; i++)
            {
                if (i == PlayerIndex) { line.Add(null); continue; }
                string name = i == PlayerIndex - 1 ? StoryNames.BroadShoulders : i == PlayerIndex + 1 ? StoryNames.Shifty : i == PlayerIndex + 2 ? StoryNames.Scholar : "Slave";
                float s = Head - i * spacing;
                var a = StoryActor.Spawn(name, ActorLook.Slave, At(s), Yaw(s), transform);
                line.Add(a);
            }
            BroadShoulders = line[PlayerIndex - 1]; Shifty = line[PlayerIndex + 1]; Scholar = line[PlayerIndex + 2];
            BroadShoulders.transform.localScale = Vector3.one * 1.12f;
            Scholar.transform.localScale = Vector3.one * 1.04f;

            // soldiers: offsets along the line (from the head), side (+ = toward the drop)
            float[] off = { -1.5f, 6f, 12f, 19f, 26f };
            float[] lat = { -2.2f, 2.1f, -2.3f, 2.0f, -2.2f };
            for (int i = 0; i < off.Length; i++)
            {
                var sld = StoryActor.Spawn(StoryNames.Soldier, ActorLook.Soldier, At(Head - off[i], lat[i]), Yaw(Head), transform);
                if (i % 2 == 0) sld.GiveTorch();
                soldiers.Add(sld); _soldierOffset.Add(off[i]); _soldierLat.Add(lat[i]); _soldierPhase.Add(UnityEngine.Random.value * 20f);
            }
            Veteran = StoryActor.Spawn(StoryNames.Veteran, ActorLook.Veteran, At(PlayerS + 2.5f, -2.2f), Yaw(Head), transform);
            Veteran.transform.localScale = Vector3.one * 1.06f;
            Hero = StoryActor.Spawn(StoryNames.Hero, ActorLook.Hero, At(Head - 8f, -2.6f), Yaw(Head), transform);
            Hero.GiveTorch();
            _heroS = Head - 8f;

            BuildWagon();
            BuildChain();
            AddTalk();
        }

        float Yaw(float s) { var t = TangentAt(s); return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; }

        void BuildWagon()
        {
            // the scene's own wagon is static-batched (its clones would draw back at the camp): use the saved copy
            var src = Resources.Load<GameObject>("Story/CoveredWagon") ?? GameObject.Find("Level_WinterMountain/Camp_Caravan/CoveredWagon");
            if (src != null)
            {
                _wagon = Instantiate(src, transform).transform;
                _wagon.name = "SupplyWagon";
                foreach (var c in _wagon.GetComponentsInChildren<Collider>()) Destroy(c);
                // the wagon's long axis: the biggest horizontal size of its bounds when unrotated
                var box = src.GetComponent<BoxCollider>();
                if (box != null && box.size.x > box.size.z) _wagonFix = Quaternion.Euler(0f, 90f, 0f);
            }
            else
            {
                _wagon = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                _wagon.SetParent(transform); _wagon.localScale = new Vector3(1.8f, 1.6f, 3.6f);
                Destroy(_wagon.GetComponent<Collider>());
            }
            var hide = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.18f, 0.13f, 0.1f) };
            for (int i = 0; i < 2; i++)
            {
                var ox = new GameObject("Ox").transform; ox.SetParent(transform);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.transform.SetParent(ox, false);
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); body.transform.localScale = new Vector3(0.9f, 1.1f, 0.95f);
                body.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere); head.transform.SetParent(ox, false);
                head.transform.localScale = new Vector3(0.45f, 0.45f, 0.6f); head.transform.localPosition = new Vector3(0f, 1.15f, 1.25f);
                foreach (var leg in new[] { new Vector3(-0.3f, 0.4f, 0.7f), new Vector3(0.3f, 0.4f, 0.7f), new Vector3(-0.3f, 0.4f, -0.7f), new Vector3(0.3f, 0.4f, -0.7f) })
                {
                    var l = GameObject.CreatePrimitive(PrimitiveType.Cylinder); l.transform.SetParent(ox, false);
                    l.transform.localScale = new Vector3(0.16f, 0.4f, 0.16f); l.transform.localPosition = leg;
                }
                foreach (var r in ox.GetComponentsInChildren<Renderer>()) r.sharedMaterial = hide;
                foreach (var c in ox.GetComponentsInChildren<Collider>()) Destroy(c);
                _oxen.Add(ox);
            }
        }

        void BuildChain()
        {
            var go = new GameObject("Chain");
            go.transform.SetParent(transform, false);
            _chain = go.AddComponent<LineRenderer>();
            _chain.widthMultiplier = 0.045f;
            _chain.numCornerVertices = 2;
            _chain.textureMode = LineTextureMode.Tile;
            _chain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            _chain.sharedMaterial = ChainMaterial();
        }

        static Material _chainMat;
        public static Material ChainMaterial()
        {
            if (_chainMat != null) return _chainMat;
            // a procedural link pattern: dark iron ovals on a transparent strip
            var tex = new Texture2D(64, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    // alternating links: a flat oval (lit rim, dark hole) then an edge-on link (a solid bar)
                    float u = (x % 32) / 32f * 2f - 1f, v = y / 32f * 2f - 1f;
                    bool edgeOn = x >= 32;
                    float shade;
                    if (edgeOn) shade = Mathf.Abs(v) < 0.45f ? 0.75f + 0.25f * (1f - Mathf.Abs(v) / 0.45f) : 0.25f;
                    else { float rr = Mathf.Sqrt(u * u * 0.8f + v * v * 1.4f); shade = rr > 0.45f && rr < 1f ? 0.95f - Mathf.Abs(rr - 0.72f) : 0.18f; }
                    tex.SetPixel(x, y, new Color(0.30f * shade, 0.29f * shade, 0.28f * shade, 1f));
                }
            tex.Apply();
            _chainMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _chainMat.mainTexture = tex;
            if (_chainMat.HasProperty("_BaseMap")) _chainMat.SetTexture("_BaseMap", tex);
            _chainMat.color = Color.white;
            return _chainMat;
        }

        // =========================================================================================== talk
        int _bsTalk, _shTalk, _scTalk;
        void AddTalk()
        {
            string[] bs =
            {
                "Keep your feet, temple rat. If you go down, you drag me with you.",
                "Debts put me in these chains. What put you in them? ...Oh. Right. You were born to it.",
                "The mountain's cold enough to kill a man on its own. Nobody needs to lift a finger.",
            };
            string[] sh =
            {
                "Bread like stone and water like ice. They fed us better in the dungeon.",
                "No boots either, eh? I've been watching the soldiers' boots. Fine leather, every pair.",
                "Don't look at me like that, boy. I'm only counting who drops next.",
            };
            string[] sc =
            {
                "Breathe through your nose. The cold bites less that way.",
                "This road is older than the Empire. Pilgrims once climbed it to a temple near the peak... before your god's temples were burned.",
                "Every road ends somewhere. The trick is to still be walking when it does.",
            };
            Talk(BroadShoulders, () => bs[Mathf.Min(_bsTalk++, bs.Length - 1)]);
            Talk(Shifty, () => sh[Mathf.Min(_shTalk++, sh.Length - 1)]);
            Talk(Scholar, () => StoryFlags.Has("bloodbane-seen") && _scTalk >= 1 && !StoryFlags.Has("scholar-told-bloodbane")
                ? TellBloodbane() : sc[Mathf.Min(_scTalk++, sc.Length - 1)]);
            Talk(Hero, () => "...Eyes forward.");
            Talk(Veteran, () => "One more word and I'll open your back again.");
        }

        string TellBloodbane()
        {
            StoryFlags.Set("scholar-told-bloodbane");
            return $"The red berries? {StoryNames.Bloodbane}. It grows where blood soaks the snow. A handful in a man's water, and he never sees the summit.";
        }

        /// <summary>Small-talk prompts on the caravan; switched off once the attack starts.</summary>
        public bool talkOpen = true;

        void Talk(StoryActor who, Func<string> line)
        {
            if (who == null) return;
            StoryInteractable.Add(who.gameObject, "Talk to " + who.displayName, 3.2f, () =>
            {
                var l = line();
                StoryUI.Bark(who.displayName, l);
            }, () => talkOpen && who != null && !who.Dead).offset = Vector3.up;
        }

        // =========================================================================================== events
        public void At(float playerDistance, Action a) => _events.Add(new KeyValuePair<float, Action>(playerDistance, a));

        // =========================================================================================== per frame
        void Update()
        {
            if (moving) Head += pace * Time.deltaTime;
            for (int i = _events.Count - 1; i >= 0; i--)
                if (PlayerS >= _events[i].Key) { var a = _events[i].Value; _events.RemoveAt(i); a?.Invoke(); }

            // slaves
            for (int i = 0; i < line.Count; i++)
            {
                var a = line[i]; if (a == null || a.Dead || _released.Contains(a)) continue;
                float s = Head - i * spacing;
                float sway = Mathf.Sin(Time.time * 0.7f + i * 1.9f) * 0.25f;
                Place(a.transform, s, sway, 4f);
            }
            // soldiers
            for (int i = 0; i < soldiers.Count; i++)
            {
                var sld = soldiers[i]; if (sld == null || _released.Contains(sld)) continue;
                float s = Head - _soldierOffset[i];
                Place(sld.transform, s, _soldierLat[i], 0f);
                Vector3 face = TangentAt(s);              // soldiers walk forward, facing where they go (no sideways crab-walking)
                Turn(sld.transform, face, 220f);
            }
            // the veteran stays near the player and sometimes turns to watch him
            if (Veteran != null && !_released.Contains(Veteran))
            {
                float s = PlayerS + 2.6f;
                Place(Veteran.transform, s, -2.2f, 0f);
                if (Time.time > _vetNextLook) { _vetLookUntil = Time.time + UnityEngine.Random.Range(2.5f, 4f); _vetNextLook = _vetLookUntil + UnityEngine.Random.Range(5f, 9f); }
                Vector3 face = TangentAt(s);
                Turn(Veteran.transform, face, 260f);
            }
            // the young soldier walks up and down the line
            if (Hero != null && !_released.Contains(Hero))
            {
                float front = Head - 1f, back = Head - (line.Count + 1) * spacing;
                _heroS += (pace + 0.3f * _heroDir) * Time.deltaTime;
                if (_heroS > front) _heroDir = -1f; else if (_heroS < back) _heroDir = 1f;
                Place(Hero.transform, _heroS, -2.7f, 0f);
                Turn(Hero.transform, TangentAt(_heroS), 200f);
            }
            // wagon and oxen ahead of the line
            if (_wagon != null && !_wagonReleased)
            {
                float s = Head + 3.2f;
                Vector3 p = At(s); Vector3 t = TangentAt(s);
                _wagon.position = p; _wagon.rotation = Quaternion.Slerp(_wagon.rotation, Quaternion.LookRotation(t) * _wagonFix, Mathf.Clamp01(Time.deltaTime * 4f));   // eased turn: no snap at the hairpins
                for (int i = 0; i < _oxen.Count; i++)
                {
                    Vector3 o = At(s + 4.2f, i == 0 ? -0.6f : 0.6f);
                    _oxen[i].position = o + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 3f + i)) * 0.04f;
                    _oxen[i].rotation = Quaternion.Slerp(_oxen[i].rotation, Quaternion.LookRotation(t), Mathf.Clamp01(Time.deltaTime * 5f));
                }
            }
        }

        readonly HashSet<StoryActor> _released = new HashSet<StoryActor>();

        /// <summary>Stops driving an actor (a beat moves it itself from now on).</summary>
        public void Release(StoryActor a) { if (a != null) _released.Add(a); }
        /// <summary>Gives an actor back to the line.</summary>
        public void Unrelease(StoryActor a) { if (a != null) _released.Remove(a); }
        public void ReleaseAll() { foreach (var a in line) if (a != null) _released.Add(a); foreach (var s in soldiers) _released.Add(s); _released.Add(Veteran); _released.Add(Hero); _wagonReleased = true; moving = false; }
        bool _wagonReleased;
        public void ReleaseWagon() { _wagonReleased = true; }
        public Transform Wagon => _wagon;
        public IReadOnlyList<Transform> Oxen => _oxen;

        void Place(Transform t, float s, float lateral, float turnBias)
        {
            Vector3 p = At(s, SafeLateral(s, lateral));
            t.position = Vector3.Lerp(t.position, p, Mathf.Clamp01(Time.deltaTime * 5f));
            if (turnBias > 0f) Turn(t, TangentAt(s), 180f);
        }

        /// <summary>Keeps a walker off walls and rocks: pulls the sideways offset in when something solid is in the way.</summary>
        float SafeLateral(float s, float lateral)
        {
            if (Mathf.Abs(lateral) < 0.05f) return lateral;
            Vector3 o = OutwardAt(s) * Mathf.Sign(lateral);
            Vector3 from = At(s) + Vector3.up * 1.0f;
            if (Physics.Raycast(from, o, out var hit, Mathf.Abs(lateral) + 0.6f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.isTrigger
                && hit.collider.GetComponentInParent<StoryActor>() == null && !(hit.collider is CharacterController))
                return Mathf.Sign(lateral) * Mathf.Max(0f, hit.distance - 0.7f);
            return lateral;
        }

        static void Turn(Transform t, Vector3 dir, float degPerSec)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) return;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir), degPerSec * Time.deltaTime);
        }

        /// <summary>Takes one slave out of the line (dead, thrown away); the slaves behind keep their places.</summary>
        public void RemoveFromLine(StoryActor a) { int i = line.IndexOf(a); if (i >= 0) { _released.Add(a); } }

        // =========================================================================================== the player link
        void LateUpdate()
        {
            UpdateChain();
            if (!PlayerChained || D == null || D.Player == null || D.PlayerCc == null) return;
            Vector3 slot = anchor ?? At(PlayerS);
            Vector3 pp = D.Player.position;
            Vector3 off = Flat(pp - slot);
            float dist = off.magnitude;
            AutoWalk(slot, dist);
            if (dist > slack)
            {
                Vector3 pull = -off.normalized * Mathf.Min(dist - slack, 6f * Time.deltaTime + (dist - slack) * 0.5f);
                if (D.PlayerCc.enabled) D.PlayerCc.Move(pull);
                TautSeconds += Time.deltaTime;
            }
            else TautSeconds = Mathf.Max(0f, TautSeconds - Time.deltaTime * 0.5f);
            if (dist > 16f) D.Teleport(slot, anchor.HasValue ? D.Player.eulerAngles.y : Yaw(PlayerS));          // fell behind a rock or out of the world: back into line
        }

        StarterAssetsInputs _inputs; bool _autoWalking;
        void AutoWalk(Vector3 slot, float dist)
        {
            var tpc = D.Tpc; if (tpc == null) return;
            if (_inputs == null) _inputs = D.Player.GetComponent<StarterAssetsInputs>();
            bool idle = _inputs == null || _inputs.move.sqrMagnitude < 0.01f;
            if (D.ControlHeld) { _autoWalking = false; return; }
            if (idle && dist > 0.35f)
            {
                _autoWalking = true;
                tpc.ControlLocked = true;
                Vector3 to = Flat(slot - D.Player.position);
                float sp = Mathf.Clamp(dist * 1.6f, 0f, pace * 1.5f);
                tpc.ForcedHorizontalVelocity = to.normalized * sp;
                if (to.sqrMagnitude > 0.01f) D.Player.rotation = Quaternion.RotateTowards(D.Player.rotation, Quaternion.LookRotation(to.normalized), 240f * Time.deltaTime);
            }
            else if (_autoWalking)
            {
                _autoWalking = false;
                tpc.ControlLocked = false;
                tpc.ForcedHorizontalVelocity = Vector3.zero;
            }
        }

        void UpdateChain()
        {
            if (_chain == null) return;
            var pts = new List<Vector3>();
            Vector3 prev = _wagon != null ? _wagon.position - TangentAt(Head) * 2.2f + Vector3.up * 0.9f : At(Head + 1f) + Vector3.up;
            for (int i = 0; i < line.Count; i++)
            {
                Vector3 w;
                var a = line[i];
                if (a == null)
                {
                    var v = PlayerSlaveVisual.Instance;
                    if (!PlayerChained || v == null || v.Hands == null) continue;
                    w = v.Hands.WristCenter;
                }
                else
                {
                    if (a.Dead || _released.Contains(a) || a.Hands == null || !a.Hands.chained) continue;
                    w = a.Hands.WristCenter;
                }
                AddSag(pts, prev, w, 1.9f);
                prev = w;
            }
            pts.Add(prev);
            _chain.positionCount = pts.Count;
            _chain.SetPositions(pts.ToArray());
        }

        static void AddSag(List<Vector3> pts, Vector3 a, Vector3 b, float chainLen)
        {
            float d = (b - a).magnitude;
            float sag = d < chainLen ? 0.5f * Mathf.Sqrt(chainLen * chainLen - d * d) * 0.38f : 0f;
            const int n = 5;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)n;
                pts.Add(Vector3.Lerp(a, b, t) - Vector3.up * (sag * 4f * t * (1f - t)));
            }
        }

        // =========================================================================================== watchers (Bloodbane)
        /// <summary>True if a soldier, the veteran or the young soldier is looking at the player right now.</summary>
        public bool PlayerWatched(out StoryActor by)
        {
            by = null;
            if (D == null || D.Player == null) return false;
            Vector3 pp = D.Player.position + Vector3.up * 1.2f;
            foreach (var w in Watchers())
            {
                if (w == null) continue;
                Vector3 to = pp - (w.transform.position + Vector3.up * 1.6f);
                if (to.magnitude > 11f) continue;
                if (Vector3.Angle(Flat(w.transform.forward), Flat(to)) > 55f) continue;
                if (Physics.Raycast(w.transform.position + Vector3.up * 1.6f, to.normalized, out var h, to.magnitude - 0.4f, ~0, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<StoryActor>() == null && h.collider.GetComponentInParent<CharacterController>() == null) continue;   // scenery in the way
                by = w; return true;
            }
            return false;
        }

        IEnumerable<StoryActor> Watchers()
        {
            foreach (var s in soldiers) yield return s;
            yield return Veteran;
            yield return Hero;
        }

        // =========================================================================================== player setup
        public void ChainPlayer(bool on)
        {
            PlayerChained = on;
            var tpc = D != null ? D.Tpc : null;
            if (tpc != null)
            {
                if (on) { _savedMove = tpc.MoveSpeed; _savedSprint = tpc.SprintSpeed; _savedJump = tpc.JumpHeight; tpc.MoveSpeed = 2.1f; tpc.SprintSpeed = 2.1f; tpc.JumpHeight = 0f; }
                else if (_savedMove > 0f) { tpc.MoveSpeed = _savedMove; tpc.SprintSpeed = _savedSprint; tpc.JumpHeight = _savedJump; }
            }
            var combat = D != null && D.Player != null ? D.Player.GetComponent<Dormant.Player.PlayerCombat>() : null;
            if (combat != null) combat.enabled = !on;
            var v = PlayerSlaveVisual.Instance;
            if (v != null && v.Hands != null) v.Hands.chained = on;
        }
        float _savedMove, _savedSprint, _savedJump;

        /// <summary>Lets the chained player throw punches (the larva fight).</summary>
        public void SetCombat(bool on)
        {
            var combat = D != null && D.Player != null ? D.Player.GetComponent<Dormant.Player.PlayerCombat>() : null;
            if (combat != null) combat.enabled = on;
        }

        public void SetHead(float head) { Head = head; }

        void OnDestroy()
        {
            if (_autoWalking && D != null && D.Tpc != null) { D.Tpc.ControlLocked = false; D.Tpc.ForcedHorizontalVelocity = Vector3.zero; }
            if (PlayerChained && _savedMove > 0f) ChainPlayer(false);
        }
    }
}
