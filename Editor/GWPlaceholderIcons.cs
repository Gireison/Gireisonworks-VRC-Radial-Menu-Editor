using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gireisonworks.MenuEditor
{
    /// <summary>
    /// Placeholder icons for menu entries without an icon of their own, one per entry type.
    /// Drawn in code and kept in memory only: they are never assigned to a menu or saved, so they never reach VRChat.
    /// </summary>
    [InitializeOnLoad]
    public static class GWPlaceholderIcons
    {
        const int Size = 128;
        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        /// <summary>For the always dark radial menu. Slightly muted, so placeholders don't look like real icons.</summary>
        public static readonly Color RadialTint = new Color(0.72f, 0.82f, 0.84f, 0.85f);

        /// <summary>For the rest of the editor UI, which follows Unity's light or dark theme.</summary>
        public static Color UiTint => EditorGUIUtility.isProSkin ? new Color(0.78f, 0.82f, 0.83f, 0.9f) : new Color(0.25f, 0.28f, 0.30f, 0.9f);

        static GWPlaceholderIcons() => AssemblyReloadEvents.beforeAssemblyReload += Clear;

        static void Clear()
        {
            foreach (var t in cache.Values) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            cache.Clear();
        }

        /// <summary>White icon for a control type (tint it with GUI.color), or null for unknown types.</summary>
        public static Texture2D Get(int type)
        {
            if (cache.TryGetValue(type, out var tex) && tex != null) return tex;
            var shape = Shape((GWControlType)type);
            if (shape == null) return null;
            tex = Render(shape);
            cache[type] = tex;
            return tex;
        }

        static Texture2D Render(Func<Vector2, float> shape)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color[Size * Size];
            float unit = 2f / Size;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) * unit - 1f, (y + 0.5f) * unit - 1f);
                    px[y * Size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - shape(p) / unit));
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        // ------------------------------------------------------------------ shapes
        // Signed distances in -1..1 (y up): negative is inside.

        static Func<Vector2, float> Shape(GWControlType type)
        {
            switch (type)
            {
                case GWControlType.Button: // ring with a filled centre
                    return p => Mathf.Min(Ring(p, 0.72f, 0.07f), p.magnitude - 0.40f);
                case GWControlType.Toggle: // switch
                    return p => Mathf.Min(Mathf.Abs(Box(p, 0.78f, 0.44f, 0.44f)) - 0.07f, (p - new Vector2(0.34f, 0f)).magnitude - 0.24f);
                case GWControlType.SubMenu: // folder
                    return p => Mathf.Min(Box(p - new Vector2(0f, -0.10f), 0.80f, 0.52f, 0.10f), Box(p - new Vector2(-0.42f, 0.38f), 0.38f, 0.24f, 0.10f));
                case GWControlType.RadialPuppet: // dial
                    return p => Mathf.Min(
                        Mathf.Max(Ring(p, 0.70f, 0.10f), -(p.y + Mathf.Abs(p.x)) * 0.7071f),
                        Mathf.Min(Segment(p, Vector2.zero, new Vector2(0.28f, 0.34f), 0.08f), p.magnitude - 0.15f));
                case GWControlType.TwoAxisPuppet: // joystick field
                    return p => Mathf.Min(
                        Mathf.Min(Ring(p, 0.76f, 0.06f), Mathf.Min(Box(p, 0.74f, 0.03f, 0f), Box(p, 0.03f, 0.74f, 0f))),
                        (p - new Vector2(0.28f, 0.24f)).magnitude - 0.21f);
                case GWControlType.FourAxisPuppet: // four arrows
                    return p => Mathf.Min(
                        Mathf.Min(Mathf.Min(ArrowUp(p), ArrowUp(-p)), Mathf.Min(ArrowUp(new Vector2(p.y, p.x)), ArrowUp(new Vector2(p.y, -p.x)))),
                        p.magnitude - 0.15f);
                default: return null;
            }
        }

        static float Ring(Vector2 p, float radius, float half) => Mathf.Abs(p.magnitude - radius) - half;

        static float Box(Vector2 p, float hx, float hy, float round)
        {
            var q = new Vector2(Mathf.Abs(p.x) - hx + round, Mathf.Abs(p.y) - hy + round);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b, float half)
        {
            var d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
            return (p - a - d * t).magnitude - half;
        }

        /// <summary>Triangle pointing up: base at y 0.40, tip at y 0.86.</summary>
        static float ArrowUp(Vector2 p) =>
            Mathf.Max(0.40f - p.y, (Mathf.Abs(p.x) * 0.46f + (p.y - 0.86f) * 0.34f) / 0.572f);
    }
}
