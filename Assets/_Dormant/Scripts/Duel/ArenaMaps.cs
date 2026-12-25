using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Duel
{
    public struct CoverBox
    {
        public float x, z, w, d, h;
        public CoverBox(float x, float z, float w, float d, float h) { this.x = x; this.z = z; this.w = w; this.d = d; this.h = h; }
    }

    public sealed class ArenaMapInfo
    {
        public string id, title, scene, blurb;
        public Color floor, accent;
        public List<CoverBox> covers = new List<CoverBox>();
        public bool centerGem;
    }

    /// <summary>
    /// The maps of the Team Battle. One data source: the editor builder places the cover from it and the lobby draws
    /// its thumbnail (a top-down sketch of the same layout) from it, so the picture always matches the map.
    /// The White base is in the south (z = -24), the Black base in the north; the arena is 60 x 60 m.
    /// </summary>
    public static class ArenaMaps
    {
        public const float Half = 30f;
        public static readonly ArenaMapInfo[] All = { BuildDuskYard(), BuildHollowCourt() };

        public static ArenaMapInfo ById(string id)
        {
            foreach (var m in All) if (m.id == id) return m;
            return All[0];
        }

        static ArenaMapInfo BuildDuskYard()
        {
            var m = new ArenaMapInfo
            {
                id = "dusk_yard", title = "DUSK YARD", scene = "TeamArena",
                blurb = "Scattered walls and a plinth in the middle. Mixed ranges.",
                floor = new Color(0.55f, 0.52f, 0.58f), accent = new Color(1f, 0.75f, 0.45f), centerGem = true,
            };
            var south = new[]
            {
                new Vector2(-12f, -8f), new Vector2(12f, -8f), new Vector2(0f, -11f),
                new Vector2(-6f, -4f), new Vector2(6f, -4f), new Vector2(-21f, -13f),
                new Vector2(21f, -13f), new Vector2(-14f, -20f), new Vector2(14f, -20f),
            };
            int n = 0;
            foreach (int s in new[] { 1, -1 })
                foreach (var c in south)
                {
                    bool wide = n % 3 == 0;
                    m.covers.Add(new CoverBox(c.x, c.y * s, wide ? 5f : 2.2f, wide ? 1.1f : 2.2f, 1.8f));
                    n++;
                }
            m.covers.Add(new CoverBox(0f, 0f, 3.4f, 3.4f, 0.8f));                  // plinth
            m.covers.Add(new CoverBox(-4.5f, 0f, 1f, 5f, 1.2f));
            m.covers.Add(new CoverBox(4.5f, 0f, 1f, 5f, 1.2f));
            return m;
        }

        static ArenaMapInfo BuildHollowCourt()
        {
            var m = new ArenaMapInfo
            {
                id = "hollow_court", title = "HOLLOW COURT", scene = "TeamArena2",
                blurb = "A night court of tall pillars. Short sight lines, close fights.",
                floor = new Color(0.30f, 0.36f, 0.45f), accent = new Color(0.45f, 0.85f, 1f), centerGem = false,
            };
            foreach (float x in new[] { -24f, -12f, 12f, 24f })
                foreach (float z in new[] { -9f, -3f, 3f, 9f })
                    m.covers.Add(new CoverBox(x, z, 1.4f, 1.4f, 4f));
            m.covers.Add(new CoverBox(0f, -10f, 1.4f, 1.4f, 4f));
            m.covers.Add(new CoverBox(0f, 10f, 1.4f, 1.4f, 4f));
            m.covers.Add(new CoverBox(0f, -13f, 8f, 0.9f, 1.4f));                    // low barriers in front of each base
            m.covers.Add(new CoverBox(0f, 13f, 8f, 0.9f, 1.4f));
            return m;
        }

        // ---------------------------------------------------------------------
        // Thumbnails
        // ---------------------------------------------------------------------

        static readonly Dictionary<string, Texture2D> Thumbs = new Dictionary<string, Texture2D>();

        /// <summary>A small top-down sketch of the map for the lobby's map boxes.</summary>
        public static Texture2D Thumbnail(ArenaMapInfo map)
        {
            if (Thumbs.TryGetValue(map.id, out var cached) && cached != null) return cached;
            const int S = 192;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            Color floor = Color.Lerp(map.floor, Color.black, 0.45f);
            for (int i = 0; i < px.Length; i++) px[i] = floor;
            // faint grid
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    if (x % 24 == 0 || y % 24 == 0) px[y * S + x] = Color.Lerp(floor, Color.white, 0.08f);

            void Rect(float cx, float cz, float w, float d, Color c)
            {
                int x0 = Mathf.RoundToInt((cx - w * 0.5f + Half) / (Half * 2f) * S), x1 = Mathf.RoundToInt((cx + w * 0.5f + Half) / (Half * 2f) * S);
                int y0 = Mathf.RoundToInt((cz - d * 0.5f + Half) / (Half * 2f) * S), y1 = Mathf.RoundToInt((cz + d * 0.5f + Half) / (Half * 2f) * S);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(S, Mathf.Max(y1, y0 + 1)); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(S, Mathf.Max(x1, x0 + 1)); x++)
                        px[y * S + x] = c;
            }
            Rect(0f, -24f, 16f, 7f, new Color(0.82f, 0.84f, 0.92f));              // White base (south)
            Rect(0f, 24f, 16f, 7f, new Color(0.16f, 0.14f, 0.26f));               // Black base (north)
            foreach (var c in map.covers) Rect(c.x, c.z, c.w, c.d, Color.Lerp(map.accent, new Color(0.5f, 0.5f, 0.5f), 0.55f));
            if (map.centerGem) Rect(0f, 0f, 1.6f, 1.6f, new Color(0.4f, 0.95f, 1f));

            // border
            for (int i = 0; i < S; i++)
                for (int t = 0; t < 3; t++)
                {
                    px[t * S + i] = map.accent; px[(S - 1 - t) * S + i] = map.accent;
                    px[i * S + t] = map.accent; px[i * S + (S - 1 - t)] = map.accent;
                }
            tex.SetPixels(px);
            tex.Apply(false);
            Thumbs[map.id] = tex;
            return tex;
        }

        /// <summary>Spawn point of slot <paramref name="index"/> of <paramref name="count"/> on a team's base pad.</summary>
        public static Vector3 SpawnPoint(TeamSide side, int index, int count)
        {
            float z = side == TeamSide.White ? -24f : 24f;
            float t = count <= 1 ? 0.5f : index / (float)(count - 1);
            float x = Mathf.Lerp(-6.5f, 6.5f, t);
            return new Vector3(x, 0f, z);
        }

        public static Quaternion SpawnRotation(TeamSide side) => Quaternion.Euler(0f, side == TeamSide.White ? 0f : 180f, 0f);
    }
}
