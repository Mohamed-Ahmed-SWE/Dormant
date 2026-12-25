#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Dormant.Core;
using Dormant.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Dormant.Film
{
    /// <summary>The shots of the opening film, each one a set-up plus what happens at second t.</summary>
    public sealed partial class FilmStage
    {
        const string Wolf = "Cinematic/WolfHero.prefab", En = "Resources/Enemies/", St = "Resources/Story/Actors/", Rock = "Environment/PolyHaven/Models/", Knight = "Characters/Paladin/Paladin.fbx";
        static readonly Color Teal = new Color(0.74f, 0.96f, 1f), Moonlight = new Color(0.62f, 0.80f, 1f), Fire = new Color(1f, 0.55f, 0.22f);

        void Build(string shot)
        {
            switch (shot)
            {
                case "peaks": Peaks(); break; case "eye": Eye(); break; case "howl": Howl(); break; case "howl2": HowlWide(); break; case "leap": Leap(); break;
                case "army": Army(); break; case "field": Field(); break; case "king": King(); break; case "roar": Roar(); break;
                case "caravan": Caravan(); break; case "slave": SlaveFace(); break; case "wear": Wear(); break; case "raise": Raise(); break; case "stand": Stand(); break;
                case "dreamers": Dreamers(); break; case "burning": Burning(); break; case "awaken": Awaken(); break; case "spell": Spell(); break; case "risen": Risen(); break; case "warden": Warden(); break;
                case "fight_combo": Fight("combo"); break; case "fight_kick": Fight("kick"); break; case "fight_head": Fight("head"); break; case "fight_roll": Fight("roll"); break; case "fight_power": Fight("power"); break; case "fight_boss": Fight("boss"); break;
                default: throw new Exception("unknown shot " + shot);
            }
        }

        static void HideSkyMoon() { var m = GameObject.Find("Moon"); if (m != null) m.SetActive(false); }

        Transform BigMoon(Vector3 cam, Vector3 dir, float degrees, float bright = 1f, float dist = 4200f)
        {
            dir.Normalize(); float size = 2f * dist * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);
            var halo = Card("Film_Soft", cam + dir * (dist + 60f), size * 5.5f, size * 5.5f, new Color(0.34f, 0.58f, 0.74f, 0.55f)); halo.rotation = Quaternion.LookRotation(dir);
            var m = Card("Film_Moon", cam + dir * dist, size, size, new Color(bright * 0.92f, bright * 0.98f, bright, 1f)); m.rotation = Quaternion.LookRotation(dir); halo.GetComponent<Renderer>().sortingOrder = -2; m.GetComponent<Renderer>().sortingOrder = -1; return m;
        }

        // ---------------------------------------------------------------- the beast and the moon (WinterMountain)

        static readonly Vector3 Crag = new Vector3(-150f, 236f, -210f);

        void CragSet(bool gap = false, float turn = 0f)
        {
            ClearGame(); HideSkyMoon(); if (RenderSettings.sun != null) RenderSettings.sun.intensity *= 0.25f; RenderSettings.ambientIntensity *= 0.5f;
            var mat = GameObject.Find("Rocks_Cliffs")?.GetComponentInChildren<Renderer>()?.sharedMaterial;
            void Tower(Vector3 top, float s, float yaw)
            {
                var a = Prop(Rock + "rock_07/rock_07.fbx", top, Quaternion.Euler(0, yaw, 0), 1f, mat); var b = Bounds(a); a.transform.localScale *= s / Mathf.Max(b.size.x, b.size.z); b = Bounds(a); a.transform.position += new Vector3(top.x - b.center.x, top.y - b.max.y + 0.05f * s, top.z - b.center.z);
                for (int i = 0; i < 3; i++) { var c = Prop(Rock + "rock_09/rock_09.fbx", top, Quaternion.Euler(0, yaw + 70 * i, 0), 1f, mat); var q = Bounds(c); c.transform.localScale *= s * (1.3f + i * 0.5f) / Mathf.Max(q.size.x, q.size.z); q = Bounds(c); c.transform.position += new Vector3(top.x - q.center.x, top.y - s * (0.28f + 0.42f * i) - q.max.y, top.z - q.center.z); }
            }
            if (gap) { Tower(Crag + new Vector3(-7.5f, 0f, 0f), 9f, 20f); Tower(Crag + new Vector3(7.5f, -0.6f, 0f), 9f, 130f); } else Tower(Crag, 9f, 40f + turn);
            Physics.SyncTransforms();
        }
        static Bounds Bounds(GameObject g) { var r = g.GetComponentsInChildren<Renderer>(); var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b; }
        /// <summary>The highest rock surface under a point, by the meshes themselves.</summary>
        Vector3 RockTop(Vector3 p)
        {
            foreach (var mf in GetComponentsInChildren<MeshFilter>()) if (mf.GetComponent<Collider>() == null && mf.name != "Card" && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 200) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms(); return Ground(p, 30f);
        }

        /// <summary>The wolf's paws follow the real rock under them.</summary>
        static Act Paws(Act a, bool planted = false) { var q = Dormant.Enemies.QuadrupedFeet.Attach(a.go); if (q != null) { q.instant = true; q.planted = planted; } return a; }

        void Eye()
        {
            CragSet(); var w = Actor(Wolf, RockTop(Crag), 90f).Play("Idle", 0.7f); var head = w.Find("head"); _dur = 4f; BigMoon(Crag, new Vector3(-0.4f, 0.25f, 1f), 16f, 0.8f);
            var key = Lamp(Crag, Moonlight, 0f, 14f, null, 60f, Crag); var rim = Lamp(Crag, Moonlight, 6f, 14f, null, 70f, Crag); var eyes = w.go.GetComponentsInChildren<Renderer>().SelectMany(r => r.materials).Where(m => m.name.Contains("Eye")).ToArray(); var em = eyes.Select(m => m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black).ToArray(); foreach (var m in eyes) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
            Grade(0.1f, 18f, -8f, Teal); Flecks(Crag + Vector3.up, new Vector3(6, 4, 6), 90, 0.03f, new Color(0.8f, 0.9f, 1f, 0.5f), new Vector3(0.7f, -0.35f, 0f));
            _step = t =>
            {
                var h = head.position + w.tr.forward * 0.12f; float k = S(0.6f, 1.9f, t); for (int i = 0; i < eyes.Length; i++) eyes[i].SetColor("_EmissionColor", new Color(2.6f, 1.35f, 0.35f) * (k * (1.6f + 0.8f * S(1.9f, 2.3f, t))));
                Cam(h + new Vector3(1.10f - 0.06f * t, 0.10f, -1.40f), h + new Vector3(0.0f, 0.02f, 0f), 20f, t, 0.5f); Focus(1.62f - 0.08f * t, 4f, 80f);
                key.transform.position = h + new Vector3(2.2f, 0.2f, -2.4f); key.transform.LookAt(h); key.intensity = 7f * S(1.0f, 2.6f, t); rim.transform.position = h + new Vector3(-2.2f, 1.8f, 2.4f); rim.transform.LookAt(h); rim.intensity = 60f * S(0f, 1.4f, t);
            };
        }

        void Howl()
        {
            CragSet(); var at = RockTop(Crag); var w = Actor(Wolf, at, 90f).Play("Howl", 0.72f, 0.1f, 0f, false); var neck = w.Find("neck") ?? w.Find("head"); _dur = 6f; var c0 = at + new Vector3(0.65f, 0.95f, -2.35f);
            BigMoon(c0, new Vector3(0.46f, 0.42f, 1f), 13f, 1.15f); for (int i = 0; i < 7; i++) Card("Film_Mist_" + i % 2, c0 + new Vector3(-900 + 320 * i, 120 + 130 * (i % 3), 2600), 2100, 330, new Color(0.10f, 0.30f, 0.38f, 0.55f));
            var r1 = Lamp(at + new Vector3(2.6f, 3.4f, 3.2f), Moonlight, 170f, 16f, null, 70f, at + Vector3.up * 1.2f); Lamp(at + new Vector3(-2.8f, 2.4f, 2.4f), Moonlight, 80f, 14f, null, 70f, at + Vector3.up);
            Grade(-0.05f, 24f, -6f, new Color(0.62f, 0.94f, 1f)); Flecks(at + Vector3.up, new Vector3(9, 5, 7), 130, 0.028f, new Color(0.7f, 0.9f, 1f, 0.6f), new Vector3(0.9f, -0.4f, 0f));
            _step = t => { var look = at + new Vector3(0.92f, 1.42f, 0f); Cam(c0 + new Vector3(0.04f * t, 0.03f * t, 0.09f * t), look, 33f, t, 0.5f); Focus(2.4f - 0.09f * t, 2f, 85f); };
        }

        void HowlWide()
        {
            CragSet(false, 180f); var at = RockTop(Crag + new Vector3(0.9f, 0f, 0f)); Paws(Actor(Wolf, at, 90f, 1.9f).Play("Howl", 0.72f, 1.3f, 0f, false), true); _dur = 3.6f; var c0 = at + new Vector3(0f, -1.6f, -22f); BigMoon(c0, at + new Vector3(0.8f, 2.6f, 0f) - c0, 19f, 1.1f);
            Lamp(at + new Vector3(3f, 4f, 4f), Moonlight, 40f, 20f, null, 70f, at + Vector3.up); Mist(at + new Vector3(0, -7f, 6f), new Vector3(50, 5, 12), 26, 13f, new Color(0.35f, 0.55f, 0.66f, 0.30f), new Vector3(1.2f, 0, 0)); Grade(0f, 20f, -6f, new Color(0.66f, 0.94f, 1f));
            _step = t => Cam(c0 + new Vector3(-0.5f * t, 0.12f * t, -0.8f * t), at + new Vector3(0.3f, 0.6f, 0f), 24f, t, 0.3f);
        }

        void Leap()
        {
            CragSet(true); var a = RockTop(Crag + new Vector3(-7.5f, 0, 0)); var e = RockTop(Crag + new Vector3(6.2f, 0, 0)); var w = Paws(Actor(Wolf, a, 90f, 1.8f).Play("Run", 0.75f)); _dur = 3.2f; bool j = false, l = false; var mid = (a + e) * 0.5f; var c0 = mid + new Vector3(0f, -3.6f, -19f);
            BigMoon(c0, mid + Vector3.up * 3.6f - c0, 24f, 1.1f); Lamp(mid + new Vector3(0f, 9f, 7f), Moonlight, 80f, 30f, null, 90f, mid); Grade(0f, 20f, -6f, new Color(0.66f, 0.94f, 1f)); Mist(mid + new Vector3(0, -8f, 5f), new Vector3(60, 5, 12), 28, 13f, new Color(0.35f, 0.55f, 0.66f, 0.32f), new Vector3(1.5f, 0, 0));
            Vector3 from = a + new Vector3(2.6f, 0.02f, 0), to = e + new Vector3(0f, 0f, 0);
            _step = t =>
            {
                if (t < 0.7f) { var p = Vector3.Lerp(a + new Vector3(-3.4f, 0, 0), from, t / 0.7f); p.y = RayY(p, a.y); w.tr.position = p; }
                else if (t < 2.3f) { if (!j) { j = true; w.Play("Leap", 0.72f, 0.05f, 0.1f, false); } float k = (t - 0.7f) / 1.6f; w.tr.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * 2.6f * k * (1f - k)); w.tr.rotation = Quaternion.Euler(Mathf.Lerp(-22f, 24f, k), 90f, 0f); }
                else { if (!l) { l = true; w.Play("Run", 0.9f, 0f, 0.12f); w.tr.rotation = Quaternion.Euler(0, 90, 0); } var p = to + new Vector3((t - 2.3f) * 5.5f, 0, 0); p.y = RayY(p, to.y); w.tr.position = p; }
                Cam(c0 + new Vector3(0.5f * t, 0, 0), mid + new Vector3(-1f + 0.7f * t, 1.6f, 0), 36f, t, 0.5f);
            };
        }
        static float RayY(Vector3 p, float dflt) => Physics.Raycast(new Vector3(p.x, dflt + 6f, p.z), Vector3.down, out var h, 9f) ? h.point.y : dflt;

        void Peaks()
        {
            ClearGame(); HideSkyMoon(); _dur = 8f; var top = new Vector3(-35f, 146f, 128f); Vector3 a = new Vector3(-190f, 122f, -430f), b = new Vector3(-120f, 150f, -300f); BigMoon(b, top + new Vector3(62f, 78f, 0f) - b, 15f, 1.05f); if (RenderSettings.sun != null) RenderSettings.sun.intensity *= 1.15f;
            Mist(new Vector3(-60, 45, -60), new Vector3(520, 30, 420), 60, 130f, new Color(0.45f, 0.6f, 0.75f, 0.17f), new Vector3(5f, 0, 0)); Grade(0.45f, 14f, -4f, Teal);
            _step = t => { float k = S(-1f, 9f, t); var p = Vector3.Lerp(a, b, k); Cam(p, Vector3.Lerp(top + new Vector3(30, 60, 0), top + new Vector3(24, 14, 0), k), 42f, t, 0.35f); };
        }

        // ---------------------------------------------------------------- the kings' army (WinterMountain valley)

        void Army()
        {
            ClearGame(); HideSkyMoon(); _terrain = true; _dur = 4.6f; var c = Ground(new Vector3(-6f, 0f, -176f)); var men = new List<Act>(); var rnd = new System.Random(4); BigMoon(c, new Vector3(0.45f, 0.30f, 1f), 9f);
            for (int r = 0; r < 9; r++) for (int i = 0; i < 6; i++) { var p = Ground(c + new Vector3((i - 2.5f) * 1.75f + (float)rnd.NextDouble() * 0.3f, 0, 8f + r * 2.1f)); var m = Actor(Knight, p, 180f, 1f); m.Play(Walk, 0.95f + 0.06f * (float)rnd.NextDouble(), (r * 0.07f + i * 0.03f) % 1f, 0f); men.Add(m); if (r < 5) GiveSword(m); if ((i == 0 || i == 5) && r % 2 == 0) Torch(m); }
            Mist(c + new Vector3(0, 1.5f, 20), new Vector3(40, 3, 40), 24, 8f, new Color(0.6f, 0.7f, 0.85f, 0.06f), new Vector3(1f, 0, 0)); Flecks(c + new Vector3(0, 3, 6), new Vector3(20, 8, 20), 500, 0.035f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.6f, -1.1f, 0)); Lamp(c + new Vector3(-6, 7, 2), Moonlight, 40f, 40f, null, 80f, c + new Vector3(0, 1, 12)); Grade(0.35f, 14f, -4f, new Color(0.88f, 0.97f, 1f));
            _step = t => { foreach (var m in men) { var p = m.tr.position + new Vector3(0, 0, -1.35f / Fps); m.tr.position = Ground(p, 8f); } var g = Ground(c); Cam(g + new Vector3(2.7f - 0.25f * t, 0.95f + 0.08f * t, 1.5f), Ground(c + new Vector3(-0.5f, 0, 8.5f)) + Vector3.up * 1.5f, 38f, t, 1.0f); Focus(6.5f, 4.5f, 55f); };
        }

        void Torch(Act a)
        {
            var hand = a.B(HumanBodyBones.LeftHand); if (hand == null) return; var g = new GameObject("Torch").transform; g.SetParent(a.tr, false); g.localPosition = new Vector3(-0.48f, 1.55f, 0.22f);
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(stick.GetComponent<Collider>()); stick.transform.SetParent(g, false); stick.transform.localScale = new Vector3(0.05f, 0.45f, 0.05f); stick.GetComponent<Renderer>().material.color = new Color(0.16f, 0.1f, 0.06f);
            var f = Flecks(g.position + Vector3.up * 0.5f, new Vector3(0.12f, 0.05f, 0.12f), 34, 0.22f, new Color(1f, 0.46f, 0.12f, 0.75f), new Vector3(0, 1.1f, 0), 0.55f); f.transform.SetParent(g, true); var m = f.main; m.simulationSpace = ParticleSystemSimulationSpace.Local; var nz = f.noise; nz.enabled = false; m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f); var vl = f.velocityOverLifetime; vl.space = ParticleSystemSimulationSpace.Local; Lamp(g.position + Vector3.up * 0.6f, Fire, 3.6f, 8f, g);
        }

        void Field()
        {
            ClearGame(); HideSkyMoon(); _terrain = true; _dur = 4.4f; var c = Ground(new Vector3(-6f, 0f, -176f)); var rnd = new System.Random(9); BigMoon(c, new Vector3(0.25f, 0.22f, 1f), 12f);
            for (int i = 0; i < 26; i++) { var p = Ground(c + new Vector3(((float)rnd.NextDouble() - 0.5f) * 17f, 0, 4f + (float)rnd.NextDouble() * 20f)); var m = Actor(Knight, p, (float)rnd.NextDouble() * 360f).Play("Two Handed Sword Death", 0f, 2.35f, 0f, false); if (i % 2 == 0 && _swordSource != null) { var s = Instantiate(_swordSource.gameObject, transform).transform; s.gameObject.SetActive(true); foreach (var r in s.GetComponentsInChildren<Renderer>(true)) r.enabled = !(r is TrailRenderer); s.position = p + new Vector3(0.9f, 0.95f, 0.2f); s.rotation = Quaternion.LookRotation(Vector3.down + new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.5f, 0, ((float)rnd.NextDouble() - 0.5f) * 0.5f)); } }
            var pack = new List<Act>(); for (int i = 0; i < 4; i++) pack.Add(Paws(Actor(Wolf, Ground(c + new Vector3(-3.5f + 2.6f * i, 0, 11.5f + 2.3f * (i % 2))), 180f + (i - 1.5f) * 8f, 1f + 0.12f * (i % 2)).Play("Walk", 0.8f, i * 0.23f)));
            Mist(c + new Vector3(0, 1f, 14), new Vector3(34, 2, 30), 30, 7f, new Color(0.55f, 0.66f, 0.8f, 0.08f), new Vector3(0.7f, 0, 0)); Flecks(c + new Vector3(0, 3, 6), new Vector3(20, 8, 20), 420, 0.035f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.2f, -0.9f, 0)); Lamp(c + new Vector3(5, 7, 22), Moonlight, 60f, 40f, null, 90f, c + new Vector3(0, 0, 10)); Grade(0.25f, 18f, -14f, Teal);
            _step = t => { foreach (var w in pack) w.tr.position = Ground(w.tr.position + w.tr.forward * (1.05f / Fps), 8f); Cam(c + new Vector3(-1.6f + 0.3f * t, 0.62f, 0.4f * t), Ground(c + new Vector3(0.2f, 0, 10f)) + Vector3.up * 0.75f, 32f, t, 0.7f); Focus(Mathf.Lerp(7f, 12f, S(0.2f, 1.6f, t)), 3.5f, 60f); };
        }

        // ---------------------------------------------------------------- the Mountain King (summit)

        void King()
        {
            ClearGame(); HideSkyMoon(); _dur = 4.6f; var c = Ground(new Vector3(-35f, 142f, 126f)); BigMoon(c, new Vector3(0.12f, 0.30f, 1f), 17f); var k = Actor(En + "MountainKing.prefab", c + new Vector3(0, 0, 6f), 180f, 2f).Play("Walk", 0.55f);
            Lamp(c + new Vector3(5, 9, 14), Moonlight, 120f, 40f, null, 80f, c + new Vector3(0, 2, 5)); Lamp(c + new Vector3(-5, 2.4f, -1), new Color(0.6f, 0.75f, 1f), 9f, 16f, null, 80f, c + new Vector3(0, 3, 6)); Mist(c + new Vector3(0, 1, 9), new Vector3(30, 2, 22), 40, 7f, new Color(0.55f, 0.66f, 0.8f, 0.16f), new Vector3(0.8f, 0, 0)); Flecks(c + new Vector3(0, 4, 2), new Vector3(18, 9, 18), 420, 0.035f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.4f, -0.9f, 0)); Grade(0.25f, 18f, -8f, Teal);
            _step = t => { k.tr.position += new Vector3(0, 0, -0.75f / Fps); float step = Mathf.Repeat(t, 1f) < 0.12f ? 0.05f : 0f; Cam(c + new Vector3(1.4f - 0.2f * t, 0.5f, -1.2f) + Shake(t, step), c + new Vector3(0, 2.7f, 5f), 46f, t, 0.8f); };
        }

        void Roar()
        {
            ClearGame(); HideSkyMoon(); _dur = 3.6f; var c = Ground(new Vector3(-35f, 142f, 126f)); BigMoon(c, new Vector3(-0.55f, 0.42f, 1f), 17f); var k = Actor(En + "MountainKing.prefab", c, 180f, 2f).Play("Idle", 0.7f); var head = k.Find("head"); bool r = false;
            Lamp(c + new Vector3(3.5f, 6, 4), Moonlight, 90f, 30f, null, 70f, c + Vector3.up * 3f); var key = Lamp(c + new Vector3(-3, 2.5f, -5), new Color(0.6f, 0.75f, 1f), 11f, 16f, null, 60f, c + Vector3.up * 3f); Flecks(c + new Vector3(0, 4, -1), new Vector3(10, 7, 8), 260, 0.03f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.4f, -0.9f, 0)); Grade(0.25f, 20f, -8f, Teal);
            _step = t => { if (t > 0.9f && !r) { r = true; k.Play("Attack", 0.42f, 0f, 0.3f, false); } var h = head != null ? head.position : c + Vector3.up * 3.6f; float s = S(1.1f, 1.5f, t) * (1f - S(2.6f, 3.4f, t)); Cam(Vector3.Lerp(_cam.transform.position, h + new Vector3(0.7f, -0.55f, -3.1f + 0.15f * t), t < 0.05f ? 1f : 0.12f) + Shake(t, 0.07f * s), h + new Vector3(0, 0.02f, 0), 32f, t, 0.7f); Focus(3f, 3.2f, 80f); };
        }

        // ---------------------------------------------------------------- the slave (WinterMountain)

        Act Chained(string path, Vector3 p, float yaw, bool chain = true)
        { var a = Actor(path, p, yaw); if (chain) { var h = a.go.AddComponent<Dormant.Story.ChainedHands>(); h.Bind(a.an); h.chained = true; } return a; }

        void Caravan()
        {
            ClearGame(); HideSkyMoon(); _dur = 5f; Vector3 a = new Vector3(-40f, 32f, -97f), b = new Vector3(-64f, 35f, -92f); var d = (b - a); d.y = 0; d.Normalize(); float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; string[] who = { "PrisonerMaleB", "NaelNew", "PrisonerFemale", "PrisonerMaleA", "PrisonerMaleB", "PrisonerFemale" }; var l = new List<Act>();
            for (int i = 0; i < who.Length; i++) l.Add(Chained(St + who[i] + ".prefab", Ground(a + d * (9f - i * 1.7f)), yaw).Play(Walk, 0.85f, i * 0.19f)); for (int i = 0; i < 2; i++) { var g = Actor(Knight, Ground(a + d * (11.2f - i * 14f) + Vector3.Cross(d, Vector3.up) * 0.9f), yaw).Play(Walk, 0.85f, i * 0.4f); Torch(g); l.Add(g); }
            var side = Vector3.Cross(Vector3.up, d); BigMoon(a, d * 1f + Vector3.up * 0.32f + side * 0.25f, 11f); Flecks(a + d * 5f + Vector3.up * 2f, new Vector3(16, 7, 16), 700, 0.035f, new Color(0.95f, 0.97f, 1f, 0.85f), new Vector3(-2.2f, -1.0f, 0.4f)); Lamp(a + d * 12f + Vector3.up * 7f, Moonlight, 60f, 34f, null, 80f, a + d * 4f); Grade(0.5f, 12f, -8f, new Color(0.88f, 0.97f, 1f)); Mist(a + d * 9f, new Vector3(24, 3, 24), 30, 6f, new Color(0.6f, 0.7f, 0.85f, 0.14f), new Vector3(-1f, 0, 0));
            _step = t => { foreach (var x in l) x.tr.position = Ground(x.tr.position + d * (1.1f / Fps), 4f); var m = Ground(a + d * (12.6f + 0.2f * t) - side * 1.9f, 5f); Cam(m + Vector3.up * 1.15f, m - d * 7f + side * 2.0f + Vector3.up * 1.15f, 38f, t, 1.1f); Focus(4.6f, 3f, 70f); };
        }

        void SlaveFace()
        {
            ClearGame(); HideSkyMoon(); _dur = 5f; var c = Ground(new Vector3(-4f, 4f, -147f)); var n = Chained(St + "NaelNew.prefab", c, 180f).Play(Idle, 0.8f); var head = n.B(HumanBodyBones.Head); BigMoon(c, new Vector3(-0.5f, 0.35f, 1f), 12f, 0.9f);
            var key = Lamp(c + new Vector3(1.7f, 2.0f, -1.9f), Fire, 5.5f, 7f, null, 70f, c + Vector3.up * 1.7f, true); Lamp(c + new Vector3(-1.8f, 2.6f, 1.8f), Moonlight, 22f, 8f, null, 60f, c + Vector3.up * 1.7f); Lamp(c + new Vector3(-1.6f, 1.6f, -2.2f), Moonlight, 1.6f, 8f); Flecks(c + new Vector3(0, 2, 0), new Vector3(6, 4, 6), 220, 0.022f, new Color(0.95f, 0.97f, 1f, 0.85f), new Vector3(-0.9f, -0.6f, 0)); Grade(0.35f, 14f, -6f, new Color(0.92f, 0.98f, 1f));
            _step = t => { key.intensity = 5.5f + 1.4f * (Mathf.PerlinNoise(t * 6f, 0) - 0.5f); var h = head.position + Vector3.up * 0.06f; Cam(h + new Vector3(0.42f - 0.05f * t, -0.05f, -1.55f + 0.11f * t), h + new Vector3(0, 0.0f, 0), 24f, t, 0.5f); Focus(1.5f - 0.1f * t, 2.4f, 85f); };
        }

        void Wear()
        {
            SlaveFace(); _dur = 5.4f; var n = Acts[0]; var head = n.B(HumanBodyBones.Head); var eye = new List<Material>(); foreach (var r in n.go.GetComponentsInChildren<Renderer>()) foreach (var m in r.materials) if (m.name.Contains("Eyes")) eye.Add(m); var old = _step; var key = GetComponentsInChildren<Light>()[0];
            var h0 = Vector3.zero; _step = t =>
            {
                var h = head.position + Vector3.up * 0.05f; Cam(h + new Vector3(0.02f, 0.0f, -1.15f + 0.03f * t), h, 21f, t, 0.35f); Focus(1.07f - 0.03f * t, 4f, 80f); float k = S(1.6f, 3.4f, t); key.intensity = Mathf.Lerp(5f, 0.25f, k);
                foreach (var m in eye) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.75f, 0.95f, 1f) * (3.2f * k)); m.SetColor("_BaseColor", Color.Lerp(Color.white, new Color(0.9f, 0.97f, 1f), k)); m.SetTexture("_EmissionMap", null); }
                _col.postExposure.Override(Mathf.Lerp(0.35f, -0.35f, k));
            };
        }

        void Raise()
        {
            ClearGame(); HideSkyMoon(); _dur = 5.6f; var c = Ground(new Vector3(-35f, 142f, 128f)); var n = Actor(St + "NaelNew.prefab", c + new Vector3(0, 0, 3.4f), 180f).Play(Walk, 0.8f); GiveSword(n, 1f); n.blade = new Vector3(0.18f, -0.72f, 0.66f); BigMoon(c + new Vector3(0, 1, -5), new Vector3(0.0f, 0.24f, 1f), 21f, 1.05f);
            Lamp(c + new Vector3(2.6f, 5f, 6f), Moonlight, 90f, 22f, null, 70f, c + Vector3.up); Lamp(c + new Vector3(-2.6f, 4f, 5f), Moonlight, 50f, 22f, null, 70f, c + Vector3.up); var key = Lamp(c + new Vector3(2.2f, 1.6f, -3.2f), new Color(0.75f, 0.85f, 1f), 7f, 12f, null, 60f, c + Vector3.up * 1.3f); var glow = Lamp(c, new Color(0.55f, 0.75f, 1f), 0f, 9f); Mist(c + new Vector3(0, 0.8f, 7), new Vector3(26, 2, 14), 34, 6f, new Color(0.55f, 0.66f, 0.8f, 0.16f), new Vector3(0.7f, 0, 0)); Flecks(c + new Vector3(0, 3, 0), new Vector3(12, 7, 10), 360, 0.028f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.2f, -0.7f, 0)); Grade(0.3f, 18f, -6f, Teal); bool idle = false;
            _step = t =>
            {
                if (t < 2.7f) n.tr.position = Ground(n.tr.position + new Vector3(0, 0, -1.05f / Fps), 5f); else if (!idle) { idle = true; n.Play(Idle, 0.8f, 0f, 0.35f); }
                n.raise = S(3.0f, 3.9f, t); n.raiseDir = new Vector3(0.10f, 1f, 0.10f); if (n.sword != null) glow.transform.position = n.sword.position + Vector3.up * 0.9f; glow.intensity = 14f * S(3.7f, 4.0f, t) * (1f - 0.6f * S(4.0f, 5.2f, t));
                Cam(c + new Vector3(0.9f - 0.12f * t, 0.55f + 0.02f * t, -2.7f), c + new Vector3(0, 1.45f + 0.45f * S(2.6f, 4f, t), 1f), 42f, t, 0.8f);
            };
        }

        void Stand()
        {
            ClearGame(); HideSkyMoon(); _dur = 6.2f; var c = Ground(new Vector3(-35f, 142f, 112f)); var n = Actor(St + "NaelNew.prefab", c, 0f).Play(Idle, 0.8f); GiveSword(n, 1f); n.blade = new Vector3(0.22f, -0.8f, 0.5f); BigMoon(c + new Vector3(0, 1.4f, -4), new Vector3(0.0f, 0.27f, 1f), 22f, 1.0f); var foes = new List<Act>(); var rnd = new System.Random(5);
            string[] kinds = { "Hound", "Acolyte", "Hound", "MountainKingLarva", "Acolyte", "Scavenger" };
            for (int i = 0; i < 24; i++) { string k = kinds[i % kinds.Length]; float ang = Mathf.Lerp(-34f, 34f, (float)rnd.NextDouble()) * Mathf.Deg2Rad, r = 7.5f + (i % 4) * 2.0f + (float)rnd.NextDouble(); var p = Ground(c + new Vector3(Mathf.Sin(ang) * r, 0, Mathf.Cos(ang) * r)); var f = Actor(k == "Hound" ? Wolf : En + k + ".prefab", p, 180f + ang * Mathf.Rad2Deg); f.tr.localScale *= k == "Hound" ? 1.15f : 1f; f.Play(k == "PaleWarden" ? "Prowl" : k == "Acolyte" ? Walk : "Walk", 0.5f, (float)rnd.NextDouble()); foes.Add(f); }
            var king = Actor(En + "MountainKing.prefab", Ground(c + new Vector3(-1.8f, 0, 16.5f)), 180f, 3.4f).Play("Idle", 0.7f); Actor(En + "PaleWarden.prefab", Ground(c + new Vector3(7.5f, 0, 17f)), 205f, 0.8f).Play("Idle", 0.8f); Lamp(c + new Vector3(-6, 5, 10), new Color(0.6f, 0.75f, 1f), 60f, 26f, null, 60f, c + new Vector3(-1.8f, 4f, 16f)); Lamp(c + new Vector3(0, 12f, 30f), Moonlight, 260f, 60f, null, 90f, c + new Vector3(0, 0, 10)); Lamp(c + new Vector3(2.5f, 3.5f, 3f), Moonlight, 30f, 12f, null, 70f, c + Vector3.up); Lamp(c + new Vector3(-2f, 2f, -3f), new Color(0.7f, 0.8f, 1f), 4f, 10f); Lamp(c + new Vector3(0, 5f, 4f), new Color(0.6f, 0.75f, 1f), 16f, 24f, null, 100f, c + new Vector3(0, 0, 14)); Mist(c + new Vector3(0, 0.8f, 12), new Vector3(34, 2, 24), 44, 6f, new Color(0.55f, 0.66f, 0.8f, 0.14f), new Vector3(0.7f, 0, 0)); Flecks(c + new Vector3(0, 3, 0), new Vector3(16, 7, 14), 420, 0.028f, new Color(0.9f, 0.95f, 1f, 0.8f), new Vector3(1.2f, -0.7f, 0)); Grade(0.35f, 16f, -6f, Teal);
            _step = t => { foreach (var f in foes) f.tr.position = Ground(f.tr.position + f.tr.forward * (0.35f / Fps), 6f); n.raise = S(2.6f, 3.6f, t); n.raiseDir = new Vector3(0.12f, 1f, 0.15f); Cam(c + new Vector3(1.3f - 0.1f * t, 1.25f + 0.05f * t, -3.9f - 0.12f * t), c + new Vector3(0, 1.75f, 6f), 42f, t, 0.8f); };
        }

        // ---------------------------------------------------------------- the city that forgot how to die (DarkCity)

        void Dreamers()
        {
            ClearGame(); _dur = 5.2f; var c = Ground(new Vector3(0f, 2f, 40f), 3f); string[] who = { "PrisonerFemale", "PrisonerMaleB", "NaelNew", "PrisonerMaleA" }; var candles = new List<Light>(); var flames = new List<Transform>(); var stone = GameObject.CreatePrimitive(PrimitiveType.Cube); stone.SetActive(false); var sm = new Material(Shader.Find("Universal Render Pipeline/Lit")); sm.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.25f)); sm.SetFloat("_Smoothness", 0.25f);
            for (int i = 0; i < 12; i++)
            {
                float x = (i % 2 == 0 ? -1.9f : 1.9f), z = 1.5f + (i / 2) * 2.5f; var p = Ground(c + new Vector3(x, 0, z), 3f); var s = Instantiate(stone, transform); DestroyImmediate(s.GetComponent<Collider>()); s.SetActive(true); s.transform.position = p + Vector3.up * 0.3f; s.transform.localScale = new Vector3(2.35f, 0.6f, 1.05f); s.GetComponent<Renderer>().sharedMaterial = sm;
                var a = Actor(St + who[i % 4] + ".prefab", p, 0f).Play(Idle, 0.25f, i * 0.4f); float dir = x < 0 ? -90f : 90f; a.tr.rotation = Quaternion.Euler(0, dir, 0) * Quaternion.Euler(-90f, 0, 0); a.tr.position = p + new Vector3(Mathf.Sign(x) * 0.95f, 0.76f, 0);
                var l = Lamp(p + new Vector3(Mathf.Sign(-x) * 1.35f, 0.95f, 0.75f), Fire, 1.6f, 4.5f); candles.Add(l); var fl = Card("Film_Soft", l.transform.position - Vector3.up * 0.08f, 0.13f, 0.24f, new Color(1f, 0.66f, 0.28f, 1f)); flames.Add(fl); var cd = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(cd.GetComponent<Collider>()); cd.transform.SetParent(transform); cd.transform.position = l.transform.position - Vector3.up * 0.55f; cd.transform.localScale = new Vector3(0.07f, 0.4f, 0.07f); cd.GetComponent<Renderer>().material.color = new Color(0.75f, 0.68f, 0.55f);
            }
            Mist(c + new Vector3(0, 0.5f, 9), new Vector3(16, 1, 22), 34, 4f, new Color(0.5f, 0.5f, 0.62f, 0.15f), new Vector3(0.3f, 0, 0)); Grade(0.35f, 14f, -8f, new Color(0.86f, 0.95f, 1f), -18f);
            _step = t => { for (int i = 0; i < candles.Count; i++) candles[i].intensity = (1.5f + 0.7f * Mathf.PerlinNoise(t * 5f, i)) * (1f - S(2.6f + 0.18f * (12 - i) * 0.5f, 3.0f + 0.18f * (12 - i) * 0.5f, t)); for (int i = 0; i < flames.Count; i++) flames[i].localScale = new Vector3(0.13f, 0.24f, 1f) * (candles[i].intensity / 1.8f); Cam(c + new Vector3(0.2f, 1.75f, -2.2f + 0.75f * t), c + new Vector3(0, 0.75f, 5.2f + 0.75f * t), 42f, t, 0.6f); };
        }

        void Risen()
        {
            ClearGame(); _dur = 5f; var c = Ground(new Vector3(0f, 2f, 40f), 3f); var l = new List<Act>(); var sp = new List<float>(); var rnd = new System.Random(3);
            for (int i = 0; i < 9; i++) { var a = Actor(En + "Acolyte.prefab", Ground(c + new Vector3(((i * 5) % 9 - 4f) * 1.05f, 0, 6.5f + (i % 3) * 2.2f), 3f), 180f, 1f + 0.05f * (i % 3)).Play(Walk, 0.7f + 0.2f * (float)rnd.NextDouble(), (float)rnd.NextDouble()); l.Add(a); sp.Add(0.95f + 0.2f * (float)rnd.NextDouble()); }
            for (int i = 0; i < 5; i++) { var a = Actor(En + (i % 2 == 0 ? "MountainKingLarva" : "Scavenger") + ".prefab", Ground(c + new Vector3((i - 2f) * 2.0f, 0, 17f + 1.6f * (i % 2)), 3f), 180f).Play("Run", 0.9f, 0.1f * i); l.Add(a); sp.Add(3.3f); }
            Lamp(c + new Vector3(0, 6, 20), new Color(1f, 0.32f, 0.24f), 110f, 34f, null, 90f, c + new Vector3(0, 0, 8)); Lamp(c + new Vector3(-3, 2.6f, -1), new Color(0.75f, 0.85f, 1f), 75f, 24f, null, 90f, c + new Vector3(0, 1, 7)); Mist(c + new Vector3(0, 0.8f, 12), new Vector3(20, 2, 20), 44, 5f, new Color(0.62f, 0.42f, 0.44f, 0.10f), new Vector3(0.5f, 0, 0)); Grade(0.3f, 18f, -14f, new Color(0.94f, 0.95f, 1f));
            _step = t => { for (int i = 0; i < l.Count; i++) l[i].tr.position = Ground(l[i].tr.position + new Vector3(0, 0, -sp[i] / Fps), 3f); Cam(c + new Vector3(0.5f, 1.0f, 0.2f - 0.25f * t) + Shake(t, 0.015f), c + new Vector3(0, 1.25f, 8f), 40f, t, 1.4f); Focus(Mathf.Lerp(8f, 4.2f, t / 5f), 3.2f, 60f); };
        }

        // ---------------------------------------------------------------- stills for the storyboard

        void Blaze(Vector3 p, float size)
        {
            var f = Flecks(p + Vector3.up * size * 0.4f, new Vector3(size * 0.7f, 0.2f, size * 0.7f), 46, size * 0.75f, new Color(1f, 0.42f, 0.10f, 0.62f), new Vector3(0.5f, size * 0.9f, 0), 1.5f); Flecks(p + Vector3.up * size * 0.2f, new Vector3(size * 0.4f, 0.2f, size * 0.4f), 24, size * 0.42f, new Color(1f, 0.85f, 0.45f, 0.7f), new Vector3(0.3f, size * 0.6f, 0), 1.0f).GetComponent<ParticleSystemRenderer>().material = Dormant.World.ParticleMaterials.Flame(); f.GetComponent<ParticleSystemRenderer>().material = Dormant.World.ParticleMaterials.Flame(); f.transform.rotation = Quaternion.identity; { var mm = f.main; mm.startRotation = 0f; }
            Flecks(p + Vector3.up * size * 2.4f, new Vector3(size * 1.6f, size * 2f, size * 1.6f), 60, 0.05f, new Color(1f, 0.6f, 0.2f, 1f), new Vector3(1.2f, 1.2f, 0), 3f); Lamp(p + Vector3.up * size * 0.8f, Fire, 30f * size, 9f * size);
        }

        void Burning()
        {
            ClearGame(); _dur = 2.1f; var c = Ground(new Vector3(0f, 2f, 40f), 3f); Blaze(c + new Vector3(-6.5f, 0, 10), 3f); Blaze(c + new Vector3(6.5f, 0, 15), 3.6f); Blaze(c + new Vector3(-5.5f, 0, 24), 4.2f); Blaze(c + new Vector3(4.5f, 0, 32), 4f); Blaze(c + new Vector3(3.8f, 0, 5), 1.2f);
            Actor(En + "PaleWarden.prefab", c + new Vector3(0.3f, 0, 13.5f), 180f, 1.0f).Play("Alert", 0f, 0.4f, 0f, false); string[] who = { "PrisonerFemale", "PrisonerMaleB", "PrisonerMaleA" }; for (int i = 0; i < 3; i++) Actor(St + who[i] + ".prefab", Ground(c + new Vector3(-1.9f + 1.7f * i, 0, 4.4f + 1.3f * (i % 2)), 3f), 165f + 14f * i).Play(Run, 0f, 0.12f + 0.2f * i);
            Mist(c + new Vector3(0, 6f, 26), new Vector3(24, 9, 24), 40, 9f, new Color(0.10f, 0.07f, 0.07f, 0.35f), new Vector3(0.6f, 0.4f, 0)); Lamp(c + new Vector3(0, 2.2f, 0.4f), new Color(1f, 0.7f, 0.5f), 12f, 12f); Grade(0.35f, 16f, 6f, Color.white);
            _step = t => Cam(c + new Vector3(0.2f, 0.9f, -0.6f), c + new Vector3(0, 3.0f, 10f), 56f);
        }

        void Awaken()
        {
            ClearGame(); HideSkyMoon(); _dur = 2.1f; var c = Ground(new Vector3(-35f, 142f, 126f)); var n = Actor(St + "NaelNew.prefab", c, 180f).Play(Idle, 0f, 0.6f, 0f, false); BigMoon(c, new Vector3(0f, 0.1f, 1f), 9f, 0.5f);
            foreach (var x in n.go.GetComponentsInChildren<Renderer>()) foreach (var m in x.materials) if (m.name.Contains("Eyes")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.7f, 0.9f, 1f) * 4f); m.SetTexture("_EmissionMap", null); }
            for (int i = 0; i < 26; i++) { float a = i / 26f * 6.283f; var k = Card("Film_Mist_" + i % 2, c + new Vector3(Mathf.Cos(a) * 1.5f, 1.2f + Mathf.Sin(a) * 1.4f, 0.9f + 0.03f * i), 2.4f, 2.4f, i % 3 == 0 ? new Color(0.45f, 0.35f, 1f, 0.55f) : new Color(0.05f, 0.03f, 0.12f, 0.85f)); k.rotation = Quaternion.Euler(0, 0, i * 47f); }
            Lamp(c + new Vector3(0, 1.2f, 1.6f), new Color(0.55f, 0.45f, 1f), 26f, 8f); Lamp(c + new Vector3(0.2f, 1.2f, -1.0f), new Color(0.6f, 0.75f, 1f), 1.6f, 5f); Lamp(c + new Vector3(-2, 2.6f, 0.6f), new Color(0.5f, 0.6f, 1f), 26f, 7f); Lamp(c + new Vector3(2, 2.6f, 0.6f), new Color(0.6f, 0.4f, 1f), 26f, 7f); Flecks(c + Vector3.up * 1.3f, new Vector3(3.5f, 3f, 2f), 160, 0.035f, new Color(0.7f, 0.75f, 1f, 1f), new Vector3(0, 0.8f, 0), 3f); Grade(0.35f, 18f, 4f, Color.white);
            _step = t => Cam(c + new Vector3(0.42f, 1.38f, -1.55f), c + new Vector3(0.05f, 1.60f, 0), 36f);
        }

        void Spell()
        {
            CragSet(); _dur = 2.1f; var at = RockTop(Crag); Actor(St + "NaelNew.prefab", at, 0f).Play(Idle, 0f, 0.5f); var c0 = at + new Vector3(0f, -1.1f, -15f); BigMoon(c0, at + new Vector3(0f, 4.6f, 0f) - c0, 34f, 1f); Lamp(at + new Vector3(2f, 4f, 4f), Moonlight, 60f, 16f, null, 70f, at + Vector3.up); Mist(at + new Vector3(0, -6f, 5f), new Vector3(50, 5, 12), 26, 12f, new Color(0.45f, 0.45f, 0.75f, 0.28f), Vector3.zero); Grade(0.05f, 20f, -4f, new Color(0.80f, 0.82f, 1f));
            _step = t => Cam(c0, at + new Vector3(0, 3.1f, 0f), 44f);
        }

        void Warden()
        {
            ClearGame(); _dur = 2.6f; var c = Ground(new Vector3(0f, 2f, 52f), 3f); var w = Actor(En + "PaleWarden.prefab", c + new Vector3(0, 0, 13f), 180f).Play("Prowl", 1f); bool j = false; Lamp(c + new Vector3(3, 6, 10), new Color(1f, 0.35f, 0.26f), 90f, 24f, null, 80f, c + new Vector3(0, 1, 4)); Lamp(c + new Vector3(-2.5f, 2f, -2f), new Color(0.75f, 0.85f, 1f), 90f, 26f, null, 80f, c + new Vector3(0, 1, 4)); Mist(c + new Vector3(0, 0.8f, 8), new Vector3(18, 2, 12), 34, 5f, new Color(0.62f, 0.42f, 0.44f, 0.16f), new Vector3(0.5f, 0, 0)); Grade(0.3f, 20f, -6f, new Color(1f, 0.94f, 0.94f));
            _step = t => { if (t < 1.2f) w.tr.position += new Vector3(0, 0, -2.4f / Fps); else { if (!j) { j = true; w.Play("Lunge", 0.9f, 0.1f, 0.12f, false); } w.tr.position += new Vector3(0, 0, -1.6f / Fps); } Cam(c + new Vector3(0.6f, 0.6f, -1.5f) + Shake(t, 0.05f * S(1.6f, 2f, t)), c + new Vector3(0, 2.4f, 7f), 46f, t, 1.2f); };
        }

        // ---------------------------------------------------------------- real fighting: the game's own player, moves and enemies (ForgottenShore / DarkCity)

        static void Press(params Key[] k) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k)); }

        void Fight(string kind)
        {
            var combat = _player.GetComponentInChildren<PlayerCombat>(); var pt = combat.transform; var hp = combat.GetComponent<Dormant.Combat.Health>(); bool boss = kind == "boss"; string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var inv = combat.GetComponent<PlayerInventory>(); foreach (var e in FindObjectsByType<Dormant.Enemies.EnemyBrain>(FindObjectsSortMode.None)) e.gameObject.SetActive(false);
            Vector3 c = scene == "DarkCity" ? new Vector3(0, 2, 40f) : new Vector3(0f, 6f, 20f); c = Ground(c, 25f); var cc = combat.GetComponent<CharacterController>(); cc.enabled = false; pt.position = c + Vector3.up * 0.05f; pt.rotation = Quaternion.identity; cc.enabled = true;
            string foe = boss ? "Fragment" : kind == "head" ? "Acolyte" : kind == "kick" ? "Acolyte" : "Hound"; var foes = new List<Act>(); int n = boss ? 1 : kind == "combo" || kind == "power" ? 3 : 1;
            for (int i = 0; i < n; i++) { var p = Ground(c + (boss ? new Vector3(0, 0, 25f) : new Vector3((i - (n - 1) * 0.5f) * 1.7f, 0, (kind == "head" ? 2.15f : kind == "kick" ? 3.7f : 3.4f) + 0.7f * (i % 2))), 6f); var a = Actor(foe == "Hound" ? Wolf : En + foe + ".prefab", p, 180f); a.Play(boss ? "Idle_Menace" : foe == "Hound" ? "Run" : Walk, 0.9f, i * 0.2f); foes.Add(a); }
            var F2 = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; typeof(PlayerCombat).GetField("hitStop", F2)?.SetValue(combat, 0f); Act pup = null; if (kind == "kick" || kind == "head") { var src = combat.gameObject; pup = Actor(src, pt.position, 0f).Play(Idle); GiveSword(pup, 1f); pup.blade = new Vector3(0.25f, -0.62f, -0.55f); foreach (var l in pup.go.GetComponentsInChildren<Transform>(true)) if (l != null && l.name == "Sword" && l != pup.sword) l.gameObject.SetActive(false); pt.position += Vector3.down * 40f; foreach (var x in _player.GetComponentsInChildren<Renderer>()) x.enabled = false; pt = pup.tr; }
            else { inv.enabled = true; foreach (var a in foes) if (!boss) { var cap = a.go.AddComponent<CapsuleCollider>(); cap.isTrigger = true; cap.center = Vector3.up * 0.9f; cap.radius = 0.55f; cap.height = 1.8f; var hh = a.go.AddComponent<Dormant.Combat.Health>(); hh.SetMax(5); } }
            var start = typeof(PlayerCombat).GetMethod("StartAttack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); _dur = boss ? 4f : kind == "combo" ? 3f : kind == "power" ? 3.4f : 2.2f; int stage = 0; float hit = -1f; bool dead = false;
            Color warm = scene == "DarkCity" ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.62f, 0.45f); Lamp(c + new Vector3(4, 6, 8), warm, 90f, 26f, null, 80f, c + Vector3.up); Lamp(c + new Vector3(kind == "head" || kind == "combo" ? 4f : -4f, 2.6f, -2.5f), new Color(0.78f, 0.87f, 1f), 70f, 18f, null, 90f, c + new Vector3(0, 1, 2)); Mist(c + new Vector3(0, 0.6f, 6), new Vector3(20, 1.5f, 16), 30, 5f, new Color(0.6f, 0.5f, 0.55f, 0.12f), new Vector3(0.6f, 0, 0)); Flecks(c + new Vector3(0, 2, 2), new Vector3(10, 5, 10), 90, 0.03f, new Color(1f, 0.6f, 0.3f, 0.8f), new Vector3(0.5f, 0.6f, 0)); Grade(0.3f, 16f, 2f, Color.white);
            var mv = combat.GetComponent<PlayerMoveset>(); 
            void Power(AspectPower p) { var ab = combat.GetComponent<AspectAbility>(); var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var info = Dormant.Core.AspectCatalog.All.First(x => x.power == p); ((AspectInfo[])typeof(AspectAbility).GetField("_slots", F).GetValue(ab))[0] = info; typeof(AspectAbility).GetMethod("TryActivate", F).Invoke(ab, new object[] { 0 }); }
            void Fall(Act a, float push) { a.Play(foe == "Hound" ? "Death" : foe == "Fragment" ? "Stagger_Heavy" : "Two Handed Sword Death", 1.15f, 0.05f, 0.08f, false); }
            _step = t =>
            {
                if (hp != null) hp.SetInvulnerable(1f); foreach (var a in foes) if (!dead && !boss && t < 0.55f) a.tr.position = Ground(a.tr.position + new Vector3(0, 0, -(foe == "Hound" ? 2.6f : 1.6f) / Fps), 4f);
                Vector3 pp = pt.position, cam, look; float fov = 40f;
                switch (kind)
                {
                    case "combo":
                        if (stage == 0 && t > 0.35f) { stage = 1; start.Invoke(combat, new object[] { 0 }); } if (stage == 1 && t > 1.05f) { stage = 2; start.Invoke(combat, new object[] { 1 }); } if (stage == 2 && t > 1.8f) { stage = 3; start.Invoke(combat, new object[] { 2 }); }
                        if (t > 0.62f && hit < 0f) { hit = t; Fall(foes[0], 1f); } if (t > 1.35f && hit < 1f) { hit = 1.4f; Fall(foes[1], 1f); } if (t > 2.15f && hit < 2f) { hit = 2.2f; Fall(foes[2], 1f); }
                        cam = pp + new Vector3(3.6f - 0.4f * t, 1.35f, 0.4f - 1.0f * t); look = pp + new Vector3(0, 1.0f, 1.5f); fov = 44f; break;
                    case "kick": if (stage == 0 && t > 0.3f) { stage = 1; pup.Play("Hurricane Kick", 1.25f, 0f, 0.12f, false); } if (t > 1.0f && !dead) { dead = true; Fall(foes[0], 2f); } if (dead) foes[0].tr.position += new Vector3(0, 0, 2.4f * Mathf.Clamp01(1.6f - t) / Fps); cam = c + new Vector3(-4.1f + 0.3f * t, 0.8f, 0.9f + 0.3f * t); look = c + new Vector3(0.2f, 1.1f, 1.7f); break;
                    case "head": if (stage == 0 && t > 0.25f) { stage = 1; pup.Play("Headbutt", 1.2f, 0f, 0.12f, false); } if (t > 1.05f && !dead) { dead = true; Fall(foes[0], 1f); } cam = pp + new Vector3(2.3f, 1.45f, 0.35f - 0.1f * t); look = pp + new Vector3(0, 1.35f, 0.75f); fov = 38f; break;
                    case "roll": if (stage == 0 && t > 0.2f) { stage = 1; foes[0].Play("Leap", 0.9f, 0.1f, 0.1f, false); typeof(PlayerCombat).GetMethod("StartRoll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(combat, null); } if (stage == 1 && t > 1.35f) { stage = 4; pt.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(foes[0].tr.position - pp, Vector3.up)); start.Invoke(combat, new object[] { 2 }); } if (t > 0.2f && t < 1.2f) foes[0].tr.position += new Vector3(0, 0, -4.2f / Fps); if (t > 1.65f && !dead) { dead = true; Fall(foes[0], 1f); } cam = c + new Vector3(1.2f, 1.0f, -4.2f); look = Vector3.Lerp(c, pp, 0.6f) + new Vector3(0, 0.9f, 0.6f); fov = 46f; break;
                    case "power": if (stage == 0 && t > 0.3f) { stage = 1; Power(AspectPower.FrostLance); } if (t > 1.3f && !dead) { dead = true; foreach (var a in foes) Fall(a, 1f); } cam = pp + new Vector3(-2.2f + 0.7f * t, 1.0f, -3.4f); look = pp + new Vector3(0, 1.2f, 2.2f); fov = 46f; break;
                    default: if (stage == 0 && t > 0.2f) { stage = 1; foes[0].Play("Blade_Sweep", 0.9f, 0f, 0.2f, false); } if (stage == 1 && t > 2.4f) { stage = 2; foes[0].Play("Idle_Menace", 1f, 0f, 0.3f); } if (stage == 2 && t > 2.6f) { stage = 3; start.Invoke(combat, new object[] { 2 }); } cam = pp + new Vector3(2.0f - 0.35f * t, 0.5f, -4.6f); look = pp + new Vector3(0, 4.6f, 8f); fov = 50f; break;
                }
                Cam(cam + Shake(t, 0.03f), look, fov, t, 1.3f);
            };
        }
    }
}
#endif
