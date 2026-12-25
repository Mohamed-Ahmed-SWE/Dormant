using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Every world position the First Nightmare's story uses (WinterMountain), in one table so the map can change
    /// without touching the story code. Heights are snapped to the ground at runtime; only x / z (and yaw) matter.
    ///
    /// The teammate's map: a flat plain with a cone mountain in the middle. The Mountain Road (torches) spirals up it to
    /// the Summit Cave; the Shadow Temple stands on a mesa to the north-east. The story uses it like this:
    ///   march = the spiral road from the foot to the stone platform (a widening on the road, drop on the outside),
    ///   rockfall = the road just past the platform, climb = straight up the slope to the next ring of the road,
    ///   old path = that upper ring to the Summit Cave, then down and across to the temple on the mesa.
    /// </summary>
    public static class StoryPoints
    {
        public struct P
        {
            public Vector3 pos; public float yaw; public bool under;
            public P(float x, float z, float yaw) { pos = new Vector3(x, 0f, z); this.yaw = yaw; under = false; }
            /// <summary>A point under a roof (a cave): the ground is searched downward from about y.</summary>
            public P(float x, float y, float z, float yaw) { pos = new Vector3(x, y, z); this.yaw = yaw; under = true; }
        }

        static readonly Dictionary<string, P> Table = new Dictionary<string, P>
        {
            // MAP v3 (Black Mountain): all points follow the real road (Environment/FrozenCitadel/Data/layout_state.json "trail").
            // Act 1 - the march: from the caravan camp up the first switchbacks
            { "MarchStart",   new P(0f, -137f, 83f) },
            // Act 1-3 - the stone platform: the first road pull-out (8.5 m wide spot) with the drop on its south side
            { "Platform",     new P(-11.5f, -99.3f, 274f) },
            { "PlatformEdge", new P(-11.5f, -108f, 180f) },       // the drop the wagon goes over
            // Act 4 - the rockfall further up the same road; the alcove is on the next switchback above (looks down on the platform)
            { "ShelfRoad",    new P(-25.4f, -98.3f, 274f) },
            { "Rockfall",     new P(-39.4f, -97.1f, 276f) },
            { "Alcove",       new P(-36f, -69.5f, 180f) },
            { "WatchPoint",   new P(-32f, -69.5f, 180f) },
            // Act 5 - the upper road, then the terrace (stands in for the cave)
            { "OldPath",      new P(-23f, -68.4f, 90f) },
            { "BloodRocks",   new P(32.2f, -34.1f, 90f) },
            { "BellLedge",    new P(-34f, -15f, 90f) },
            { "MoonPath",     new P(-22f, -11f, 90f) },
            { "CaveMouth",    new P(3.7f, -14.1f, 90f) },
            { "CaveInside",   new P(24f, -15f, 90f) },
            // Act 7 - the summit arena (stands in for the temple hall)
            { "TempleSteps",  new P(-17.2f, 103.6f, 323f) },
            { "TempleAltar",  new P(-35.2f, 127.6f, 323f) },
            { "TempleDoor",   new P(-17.2f, 103.6f, 323f) },
            { "HallCentre",   new P(-35.2f, 127.6f, 323f) },
            { "Altar",        new P(-38f, 131f, 143f) },
            // side areas (open after Act 3)
            { "SideEast",     new P(43.7f, -62.5f, 0f) },
            { "SideWest",     new P(-64f, -72f, 0f) },
        };

        /// <summary>The march route: the real road's centre line (every 5 m) from the camp to the first pull-out and a little past it.</summary>
        public static readonly Vector2[] MarchRoute =
        {
            new Vector2(0.0f, -137.0f), new Vector2(5.0f, -136.4f), new Vector2(9.9f, -135.8f), new Vector2(14.9f, -135.2f), new Vector2(19.8f, -134.5f), new Vector2(24.8f, -133.8f), new Vector2(29.7f, -133.0f), new Vector2(34.7f, -132.2f), new Vector2(39.6f, -131.2f), new Vector2(44.5f, -130.2f), new Vector2(49.3f, -129.1f), new Vector2(54.1f, -127.7f), new Vector2(58.8f, -125.9f), new Vector2(63.3f, -123.7f), new Vector2(67.5f, -121.0f), new Vector2(70.4f, -117.0f), new Vector2(70.5f, -112.1f), new Vector2(67.7f, -108.0f), new Vector2(63.2f, -105.8f), new Vector2(58.3f, -104.8f), new Vector2(53.4f, -104.2f), new Vector2(48.4f, -103.8f), new Vector2(43.4f, -103.3f), new Vector2(38.4f, -102.9f), new Vector2(33.4f, -102.4f), new Vector2(28.4f, -102.1f), new Vector2(23.5f, -101.7f), new Vector2(18.5f, -101.3f), new Vector2(13.5f, -101.0f), new Vector2(8.5f, -100.6f), new Vector2(3.5f, -100.3f), new Vector2(-1.5f, -100.0f), new Vector2(-6.5f, -99.6f), new Vector2(-11.5f, -99.3f), new Vector2(-16.4f, -98.9f), new Vector2(-21.4f, -98.6f), new Vector2(-26.4f, -98.2f), new Vector2(-31.4f, -97.8f), new Vector2(-36.4f, -97.4f), new Vector2(-41.4f, -96.9f)
        };


        public static bool Has(string name) => Table.ContainsKey(name);

        public static P Get(string name)
        {
            if (!Table.TryGetValue(name, out var p)) { Debug.LogWarning("[StoryPoints] Unknown point " + name); return new P(0f, 0f, 0f); }
            p.pos = p.under ? GroundBelow(p.pos + Vector3.up * 3f) : Ground(p.pos);
            return p;
        }

        public static Vector3 Pos(string name) => Get(name).pos;

        /// <summary>The first surface below a point (for places under a roof).</summary>
        public static Vector3 GroundBelow(Vector3 from)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 g = from;
            foreach (var h in hits)
            {
                if (h.collider is CharacterController) continue;
                if (h.distance < best) { best = h.distance; g = h.point; }
            }
            return g;
        }

        /// <summary>The highest walkable surface under (x, z), ignoring triggers and characters.</summary>
        public static Vector3 Ground(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, 400f, p.z), Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (h.collider is CharacterController) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return new Vector3(p.x, best > float.MinValue ? best : p.y, p.z);
        }
    }
}
