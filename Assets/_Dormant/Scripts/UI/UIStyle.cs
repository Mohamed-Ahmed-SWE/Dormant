using System.Collections.Generic;
using Dormant.Items;
using UnityEngine;

namespace Dormant.UI
{
    public enum IconKind { Sword, Shield, Charm, Lantern, Flask, Shard, Echo, Rune, Gun, Revolver, Smg, Rifle, Shotgun, Sniper, Lmg }

    /// <summary>
    /// Procedural art for the in-game UI: rounded 9-slice panels, borders, diamonds and little item
    /// emblems. Everything is drawn from signed-distance shapes at first use, so no image files are needed
    /// (swap these for real art from Blender / Figma later; the call sites do not change).
    /// </summary>
    public static class UIStyle
    {
        public static Color GoldA(float a) => new Color(UIFactory.RuneColor.r, UIFactory.RuneColor.g, UIFactory.RuneColor.b, a);

        static Sprite _fill, _ring, _diamondFill, _diamondRing;
        static readonly Dictionary<IconKind, Sprite> Icons = new Dictionary<IconKind, Sprite>();

        /// <summary>Rounded rectangle with a soft top-to-bottom shade. 9-sliced; tint it with Image.color.</summary>
        public static Sprite Fill { get { if (_fill == null) BuildFrames(); return _fill; } }
        /// <summary>Thin rounded outline matching <see cref="Fill"/>. 9-sliced; use as a child to draw borders.</summary>
        public static Sprite Ring { get { if (_ring == null) BuildFrames(); return _ring; } }
        public static Sprite DiamondFill { get { if (_diamondFill == null) BuildDiamonds(); return _diamondFill; } }
        public static Sprite DiamondRing { get { if (_diamondRing == null) BuildDiamonds(); return _diamondRing; } }

        public static Sprite Icon(IconKind kind)
        {
            if (Icons.TryGetValue(kind, out var s) && s != null) return s;
            s = BuildIcon(kind);
            Icons[kind] = s;
            return s;
        }

        // ---------------------------------------------------------------------
        // item -> icon / colour
        // ---------------------------------------------------------------------

        public static IconKind IconOf(string id)
        {
            var db = ItemDatabase.Instance;
            if (db == null || string.IsNullOrEmpty(id)) return IconKind.Rune;
            var m = db.GetMemory(id);
            if (m != null)
            {
                switch (m.type)
                {
                    case MemoryType.Weapon: return IconKind.Sword;
                    case MemoryType.Armor: return IconKind.Shield;
                    case MemoryType.Charm: return IconKind.Charm;
                    default: return m.toolEffect == ToolEffect.Gun ? GunIcon(id) : IconKind.Lantern;
                }
            }
            if (db.GetConsumable(id) != null) return IconKind.Flask;
            if (db.GetEcho(id) != null) return IconKind.Echo;
            return IconKind.Rune;
        }

        static readonly Dictionary<string, IconKind> GunIcons = new Dictionary<string, IconKind>();

        /// <summary>Each gun class has its own silhouette, so four guns on the hotbar never look like four identical pistols.</summary>
        static IconKind GunIcon(string id)
        {
            if (GunIcons.TryGetValue(id, out var kind)) return kind;
            kind = IconKind.Gun;
            var def = Resources.Load<Dormant.Player.GunDefinition>("Guns/" + id);
            if (def != null)
            {
                switch (def.bodyStyle)
                {
                    case Dormant.Player.GunBodyStyle.Revolver: kind = IconKind.Revolver; break;
                    case Dormant.Player.GunBodyStyle.MachinePistol:
                    case Dormant.Player.GunBodyStyle.Smg: kind = IconKind.Smg; break;
                    case Dormant.Player.GunBodyStyle.ScopedRifle:
                    case Dormant.Player.GunBodyStyle.AssaultRifle: kind = IconKind.Rifle; break;
                    case Dormant.Player.GunBodyStyle.Shotgun:
                    case Dormant.Player.GunBodyStyle.AutoShotgun: kind = IconKind.Shotgun; break;
                    case Dormant.Player.GunBodyStyle.Sniper:
                    case Dormant.Player.GunBodyStyle.HeavySniper: kind = IconKind.Sniper; break;
                    case Dormant.Player.GunBodyStyle.Lmg: kind = IconKind.Lmg; break;
                }
                GunIcons[id] = kind;
            }
            return kind;
        }

        public static Color TintOf(string id)
        {
            var db = ItemDatabase.Instance;
            if (db == null || string.IsNullOrEmpty(id)) return new Color(1f, 1f, 1f, 0.2f);
            var m = db.GetMemory(id);
            if (m != null) return RankColor(m.rank);
            var c = db.GetConsumable(id);
            if (c != null) return c.effect == ConsumableEffect.Heal ? new Color(0.92f, 0.40f, 0.46f) : new Color(0.45f, 0.72f, 1f);
            var e = db.GetEcho(id);
            if (e != null) return new Color(0.75f, 0.58f, 1f);
            return UIFactory.RuneColor;
        }

        public static Color RankColor(Rank rank)
        {
            switch (rank)
            {
                case Rank.Awakened: return new Color(0.55f, 0.78f, 0.95f);
                case Rank.Ascended: return new Color(0.45f, 0.72f, 1f);
                case Rank.Transcendent: return new Color(0.78f, 0.56f, 1f);
                case Rank.Supreme: return new Color(1f, 0.72f, 0.36f);
                case Rank.Sacred: return new Color(1f, 0.48f, 0.42f);
                case Rank.Divine: return new Color(1f, 0.92f, 0.62f);
                default: return new Color(0.80f, 0.83f, 0.88f);
            }
        }

        // ---------------------------------------------------------------------
        // sprite builders
        // ---------------------------------------------------------------------

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        static Sprite MakeSprite(Texture2D tex, Color[] px, Vector4 border)
        {
            tex.SetPixels(px);
            tex.Apply(false, false);
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        static void BuildFrames()
        {
            const int S = 48;
            const float R = 12f, T = 2.4f;
            var fillTex = NewTex(S, S);
            var ringTex = NewTex(S, S);
            var fp = new Color[S * S];
            var rp = new Color[S * S];
            var half = new Vector2(S * 0.5f, S * 0.5f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f) - half;
                    float d = RBox(p, half, R);
                    float a = Mathf.Clamp01(0.5f - d);
                    float lum = Mathf.Lerp(0.70f, 1f, y / (S - 1f));
                    fp[y * S + x] = new Color(lum, lum, lum, a);
                    float inner = Mathf.Clamp01(0.5f - (d + T));
                    rp[y * S + x] = new Color(1f, 1f, 1f, Mathf.Max(0f, a - inner));
                }
            }
            _fill = MakeSprite(fillTex, fp, new Vector4(13, 13, 13, 13));
            _ring = MakeSprite(ringTex, rp, new Vector4(13, 13, 13, 13));
        }

        static void BuildDiamonds()
        {
            const int S = 64;
            var fillTex = NewTex(S, S);
            var ringTex = NewTex(S, S);
            var fp = new Color[S * S];
            var rp = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    var p = new Vector2(x + 0.5f - S * 0.5f, y + 0.5f - S * 0.5f);
                    float d = (Mathf.Abs(p.x) + Mathf.Abs(p.y) - 28f) * 0.7071f;
                    float a = Mathf.Clamp01(0.5f - d);
                    float lum = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(-d / 14f));
                    fp[y * S + x] = new Color(lum, lum, lum, a);
                    float inner = Mathf.Clamp01(0.5f - (d + 3f));
                    rp[y * S + x] = new Color(1f, 1f, 1f, Mathf.Max(0f, a - inner));
                }
            }
            _diamondFill = MakeSprite(fillTex, fp, Vector4.zero);
            _diamondRing = MakeSprite(ringTex, rp, Vector4.zero);
        }

        static Sprite BuildIcon(IconKind kind)
        {
            const int S = 64;
            var tex = NewTex(S, S);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Sdf(kind, new Vector2(x + 0.5f, y + 0.5f));
                    float a = Mathf.Clamp01(0.5f - d);
                    float edge = Mathf.Clamp01(-d / 3.5f);                   // 0 on the rim, 1 deep inside
                    float lum = Mathf.Lerp(1f, 0.58f, edge) * Mathf.Lerp(0.88f, 1.08f, y / (S - 1f));
                    lum = Mathf.Clamp01(lum);
                    px[y * S + x] = new Color(lum, lum, lum, a);
                }
            }
            return MakeSprite(tex, px, Vector4.zero);
        }

        // ---------------------------------------------------------------------
        // signed-distance shapes (pixel units, origin bottom-left of the 64x64 icon)
        // ---------------------------------------------------------------------

        static float RBox(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x) - half.x + r, Mathf.Abs(p.y) - half.y + r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float BoxD(Vector2 p, Vector2 c, Vector2 half)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        static float Circ(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        /// <summary>Stretched diamond (pointed tip / gem); approximate distance, fine for anti-aliasing.</summary>
        static float Tip(Vector2 p, Vector2 c, float hx, float hy)
            => (Mathf.Abs(p.x - c.x) / hx + Mathf.Abs(p.y - c.y) / hy - 1f) * Mathf.Min(hx, hy) * 0.7f;

        static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            float r = -deg * Mathf.Deg2Rad;
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            var v = p - c;
            return c + new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
        }

        static float Sdf(IconKind kind, Vector2 p)
        {
            switch (kind)
            {
                case IconKind.Sword:
                {
                    var q = Rot(p, new Vector2(32, 32), -45f);
                    float blade = Mathf.Min(BoxD(q, new Vector2(32, 35), new Vector2(3.6f, 19f)), Tip(q, new Vector2(32, 55), 3.6f, 8f));
                    float guard = BoxD(q, new Vector2(32, 17), new Vector2(11f, 2.6f));
                    float grip = Seg(q, new Vector2(32, 15), new Vector2(32, 6), 2.3f);
                    float pommel = Circ(q, new Vector2(32, 5), 3.6f);
                    float d = Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel));
                    return Mathf.Max(d, -Seg(q, new Vector2(32, 24), new Vector2(32, 48), 0.7f));
                }
                case IconKind.Shield:
                {
                    float d = Mathf.Min(BoxD(p, new Vector2(32, 45), new Vector2(17, 13)), Tip(p, new Vector2(32, 34), 17f, 25f));
                    float cross = Mathf.Min(BoxD(p, new Vector2(32, 34), new Vector2(2.2f, 14f)), BoxD(p, new Vector2(32, 40), new Vector2(8f, 2.2f)));
                    return Mathf.Max(d, -cross);
                }
                case IconKind.Charm:
                {
                    float ring = Mathf.Abs(Circ(p, new Vector2(32, 24), 13f)) - 3.2f;
                    float gem = Tip(p, new Vector2(32, 50), 9f, 10f);
                    float chain = Seg(p, new Vector2(32, 36), new Vector2(32, 41), 1.8f);
                    return Mathf.Min(ring, Mathf.Min(gem, chain));
                }
                case IconKind.Lantern:
                {
                    float body = Mathf.Max(BoxD(p, new Vector2(32, 26), new Vector2(11f, 13f)), -BoxD(p, new Vector2(32, 26), new Vector2(6.2f, 8.5f)));
                    float flame = Tip(p, new Vector2(32, 25), 3.6f, 6f);
                    float cap = BoxD(p, new Vector2(32, 42), new Vector2(14f, 2.8f));
                    float bas = BoxD(p, new Vector2(32, 10), new Vector2(13f, 2.8f));
                    float handle = Mathf.Max(Mathf.Abs(Circ(p, new Vector2(32, 48), 8.5f)) - 1.7f, 45f - p.y);
                    return Mathf.Min(Mathf.Min(body, flame), Mathf.Min(Mathf.Min(cap, bas), handle));
                }
                case IconKind.Flask:
                {
                    float body = Circ(p, new Vector2(32, 24), 15f);
                    float neck = BoxD(p, new Vector2(32, 44), new Vector2(5.2f, 9f));
                    float lip = BoxD(p, new Vector2(32, 54), new Vector2(8f, 2.6f));
                    float d = Mathf.Min(Mathf.Min(body, neck), lip);
                    return Mathf.Max(d, -Seg(p, new Vector2(23, 30), new Vector2(23, 23), 1.5f));
                }
                case IconKind.Shard:
                {
                    float d = Tip(p, new Vector2(32, 32), 14f, 27f);
                    float facets = Mathf.Min(Seg(p, new Vector2(32, 10), new Vector2(32, 54), 0.8f), Seg(p, new Vector2(20, 32), new Vector2(44, 32), 0.8f));
                    return Mathf.Max(d, -facets);
                }
                case IconKind.Gun:
                {
                    // a pistol facing right: slide, barrel, raked grip, trigger guard, and a sight notch cut into the slide
                    float slide = BoxD(p, new Vector2(33, 42), new Vector2(21f, 6.5f));
                    float barrel = BoxD(p, new Vector2(56, 41), new Vector2(3.5f, 3.2f));
                    var g = Rot(p, new Vector2(21, 28), 16f);
                    float grip = BoxD(g, new Vector2(21, 27), new Vector2(6.2f, 14f));
                    float guard = Mathf.Max(Mathf.Abs(Circ(p, new Vector2(32, 33), 6.5f)) - 1.7f, p.y - 35.5f);
                    float d = Mathf.Min(Mathf.Min(slide, barrel), Mathf.Min(grip, guard));
                    return Mathf.Max(d, -BoxD(p, new Vector2(18, 47), new Vector2(2.2f, 1.4f)));
                }
                case IconKind.Revolver:
                {
                    float barrel = BoxD(p, new Vector2(43, 44), new Vector2(17f, 3.6f));
                    float frame = BoxD(p, new Vector2(22, 41), new Vector2(10f, 7f));
                    float cyl = Circ(p, new Vector2(25, 40), 8.5f);
                    var g = Rot(p, new Vector2(14, 28), 22f);
                    float grip = BoxD(g, new Vector2(14, 27), new Vector2(5.5f, 13f));
                    float guard = Mathf.Max(Mathf.Abs(Circ(p, new Vector2(26, 31), 5.5f)) - 1.5f, p.y - 33f);
                    float d = Mathf.Min(Mathf.Min(barrel, frame), Mathf.Min(cyl, Mathf.Min(grip, guard)));
                    return Mathf.Max(d, -Circ(p, new Vector2(25, 40), 2.4f));
                }
                case IconKind.Smg:
                {
                    float body = BoxD(p, new Vector2(32, 42), new Vector2(19f, 5.5f));
                    float barrel = BoxD(p, new Vector2(56, 42), new Vector2(6f, 2.6f));
                    float mag = BoxD(p, new Vector2(35, 27), new Vector2(3.8f, 11f));
                    var g = Rot(p, new Vector2(21, 31), 14f);
                    float grip = BoxD(g, new Vector2(21, 30), new Vector2(4.6f, 10f));
                    float stock = Seg(p, new Vector2(13, 44), new Vector2(5, 40), 2f);
                    return Mathf.Min(Mathf.Min(body, barrel), Mathf.Min(mag, Mathf.Min(grip, stock)));
                }
                case IconKind.Rifle:
                {
                    float body = BoxD(p, new Vector2(34, 38), new Vector2(21f, 4.6f));
                    float barrel = BoxD(p, new Vector2(58, 38), new Vector2(5f, 1.8f));
                    float stock = BoxD(p, new Vector2(9, 35), new Vector2(7.5f, 5.5f));
                    var m = Rot(p, new Vector2(31, 28), -12f);
                    float mag = BoxD(m, new Vector2(31, 28), new Vector2(3.4f, 9.5f));
                    var g = Rot(p, new Vector2(20, 30), 16f);
                    float grip = BoxD(g, new Vector2(20, 29), new Vector2(3.6f, 8f));
                    float sight = BoxD(p, new Vector2(36, 45), new Vector2(8f, 2.2f));
                    return Mathf.Min(Mathf.Min(body, barrel), Mathf.Min(Mathf.Min(stock, mag), Mathf.Min(grip, sight)));
                }
                case IconKind.Shotgun:
                {
                    float barrel = BoxD(p, new Vector2(40, 40), new Vector2(23f, 2.8f));
                    float tube = BoxD(p, new Vector2(38, 35), new Vector2(21f, 2.4f));
                    float receiver = BoxD(p, new Vector2(22, 38), new Vector2(7f, 6f));
                    float pump = BoxD(p, new Vector2(40, 31), new Vector2(7f, 2.8f));
                    float stock = Mathf.Min(BoxD(p, new Vector2(9, 32), new Vector2(8f, 5f)), BoxD(p, new Vector2(15, 35), new Vector2(7f, 3.5f)));
                    return Mathf.Min(Mathf.Min(barrel, tube), Mathf.Min(receiver, Mathf.Min(pump, stock)));
                }
                case IconKind.Sniper:
                {
                    float barrel = BoxD(p, new Vector2(40, 36), new Vector2(23f, 1.8f));
                    float body = BoxD(p, new Vector2(28, 36), new Vector2(15f, 4f));
                    float stock = BoxD(p, new Vector2(10, 33), new Vector2(8f, 5f));
                    float scope = Mathf.Min(BoxD(p, new Vector2(30, 46), new Vector2(11f, 3.6f)), BoxD(p, new Vector2(30, 41), new Vector2(1.6f, 3f)));
                    float bipod = Seg(p, new Vector2(52, 34), new Vector2(57, 26), 1.1f);
                    var g = Rot(p, new Vector2(21, 26), 14f);
                    float grip = BoxD(g, new Vector2(21, 27), new Vector2(3.4f, 7f));
                    return Mathf.Min(Mathf.Min(barrel, body), Mathf.Min(Mathf.Min(stock, scope), Mathf.Min(bipod, grip)));
                }
                case IconKind.Lmg:
                {
                    float body = BoxD(p, new Vector2(33, 40), new Vector2(21f, 5f));
                    float barrel = BoxD(p, new Vector2(57, 40), new Vector2(6f, 2.4f));
                    float stock = BoxD(p, new Vector2(8, 36), new Vector2(7f, 5.5f));
                    float box = BoxD(p, new Vector2(33, 27), new Vector2(8f, 7f));
                    float bipod = Mathf.Min(Seg(p, new Vector2(52, 38), new Vector2(57, 26), 1.1f), Seg(p, new Vector2(52, 38), new Vector2(48, 26), 1.1f));
                    float handle = Seg(p, new Vector2(34, 48), new Vector2(46, 48), 1.4f);
                    return Mathf.Min(Mathf.Min(body, barrel), Mathf.Min(Mathf.Min(stock, box), Mathf.Min(bipod, handle)));
                }
                case IconKind.Echo:
                {
                    float d = Mathf.Min(Circ(p, new Vector2(32, 22), 13f), Tip(p, new Vector2(32, 36), 11f, 24f));
                    return Mathf.Max(d, -Circ(p, new Vector2(32, 22), 4.5f));
                }
                default:
                {
                    float ring = Mathf.Abs(Tip(p, new Vector2(32, 32), 26f, 26f)) - 2.6f;
                    return Mathf.Min(ring, Circ(p, new Vector2(32, 32), 5f));
                }
            }
        }
    }
}
