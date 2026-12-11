using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Gireisonworks.MenuEditor
{
    /// <summary>
    /// Draws a VRChat-style radial menu with IMGUI/Handles and does the hit testing.
    /// Item 0 sits at the top, the others follow clockwise, the centre is the "back" button.
    /// </summary>
    public static class GWRadialMenu
    {
        public const int Center = -2;
        public const int None = -1;

        public struct Layout
        {
            public Vector2 center;
            public float rOuter, rInner;
            public int count;
        }

        static readonly Color ColRim = new Color(0.05f, 0.05f, 0.06f, 0.95f);
        static readonly Color ColSegment = new Color(0.16f, 0.17f, 0.19f, 0.97f);
        static readonly Color ColSegmentAlt = new Color(0.19f, 0.20f, 0.22f, 0.97f);
        static readonly Color ColHover = new Color(0.20f, 0.36f, 0.38f, 1f);
        static readonly Color ColSelected = new Color(0.06f, 0.55f, 0.58f, 1f);
        static readonly Color ColDrop = new Color(0.85f, 0.62f, 0.15f, 1f);
        static readonly Color ColLine = new Color(0.32f, 0.85f, 0.86f, 0.55f);
        static readonly Color ColCenter = new Color(0.10f, 0.11f, 0.12f, 1f);
        public static readonly Color ColPreview = new Color(0.72f, 0.52f, 0.98f, 1f);
        static readonly Color ColPreviewSegment = new Color(0.25f, 0.19f, 0.36f, 0.97f);
        static readonly Color ColPreviewHover = new Color(0.36f, 0.27f, 0.52f, 1f);
        static readonly Color ColPreviewSelected = new Color(0.47f, 0.30f, 0.74f, 1f);
        static readonly Color ColText = new Color(0.95f, 0.97f, 0.98f, 1f);
        static readonly Color ColSubText = new Color(0.62f, 0.80f, 0.82f, 1f);

        public static Color SeverityColor(GWSeverity s)
        {
            switch (s)
            {
                case GWSeverity.Error: return new Color(0.92f, 0.26f, 0.24f, 1f);
                case GWSeverity.Warning: return new Color(0.98f, 0.68f, 0.15f, 1f);
                case GWSeverity.Info: return new Color(0.45f, 0.70f, 0.95f, 1f);
                default: return Color.clear;
            }
        }

        static GUIStyle nameStyle, typeStyle, centerStyle, emptyStyle;

        static void InitStyles()
        {
            if (nameStyle != null) return;
            nameStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.UpperCenter, wordWrap = true, clipping = TextClipping.Clip, fontSize = 11,
                normal = { textColor = ColText },
            };
            typeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.UpperCenter, clipping = TextClipping.Clip, fontSize = 9,
                normal = { textColor = ColSubText },
            };
            centerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 11,
                normal = { textColor = ColText },
            };
            emptyStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter, wordWrap = true,
                normal = { textColor = ColSubText },
            };
        }

        public static Layout Compute(Rect area, int count)
        {
            float r = Mathf.Max(70f, Mathf.Min(area.width, area.height) * 0.5f - 12f);
            return new Layout { center = area.center, rOuter = r, rInner = r * 0.30f, count = count };
        }

        static float Step(int n) => 360f / Mathf.Max(1, n);
        static float StartAngle(int i, int n) => -90f - Step(n) * 0.5f + i * Step(n);
        static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);

        public static int HitTest(Layout l, Vector2 p)
        {
            var d = p - l.center;
            float dist = d.magnitude;
            if (dist <= l.rInner) return Center;
            if (dist > l.rOuter || l.count <= 0) return None;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; // screen space: y down → clockwise
            float rel = Mathf.Repeat(a - StartAngle(0, l.count), 360f);
            return Mathf.Clamp(Mathf.FloorToInt(rel / Step(l.count)), 0, l.count - 1);
        }

        public static void Draw(Layout l, IList<GWControl> controls, int selected, int hover, int dropTarget, bool centerHover,
            string centerLabel, string emptyLabel, Func<int, GWSeverity> severity, Func<GWControl, string> typeLabel, Func<GWControl, Texture> fallbackIcon)
        {
            if (Event.current.type != EventType.Repaint) return;
            InitStyles();
            var c3 = (Vector3)l.center;
            var fwd = Vector3.forward;
            int n = controls.Count;

            Handles.color = ColRim;
            Handles.DrawSolidDisc(c3, fwd, l.rOuter + 5f);
            // purple rim: entries that another tool adds during the build
            Handles.color = ColPreview;
            for (int i = 0; i < n; i++)
                if (controls[i].source != null) Handles.DrawSolidArc(c3, fwd, Dir(StartAngle(i, n)), Step(n), l.rOuter + 4f);

            if (n == 0)
            {
                Handles.color = ColSegment;
                Handles.DrawSolidDisc(c3, fwd, l.rOuter);
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    bool pv = controls[i].preview;
                    Handles.color = i == dropTarget ? ColDrop
                        : i == selected ? (pv ? ColPreviewSelected : ColSelected)
                        : i == hover ? (pv ? ColPreviewHover : ColHover)
                        : pv ? ColPreviewSegment : (i % 2 == 0 ? ColSegment : ColSegmentAlt);
                    Handles.DrawSolidArc(c3, fwd, Dir(StartAngle(i, n)), Step(n), l.rOuter);
                }
                if (n > 1)
                {
                    Handles.color = ColLine;
                    for (int i = 0; i < n; i++)
                    {
                        var d = Dir(StartAngle(i, n));
                        Handles.DrawAAPolyLine(2f, c3 + d * l.rInner, c3 + d * l.rOuter);
                    }
                }
            }
            Handles.color = ColLine;
            Handles.DrawWireDisc(c3, fwd, l.rOuter);

            // centre / back button
            Handles.color = ColRim;
            Handles.DrawSolidDisc(c3, fwd, l.rInner + 3f);
            Handles.color = centerHover ? ColHover : ColCenter;
            Handles.DrawSolidDisc(c3, fwd, l.rInner);
            Handles.color = ColLine;
            Handles.DrawWireDisc(c3, fwd, l.rInner);
            float cs = l.rInner * 1.5f;
            GUI.Label(new Rect(l.center.x - cs * 0.5f, l.center.y - cs * 0.5f, cs, cs), centerLabel, centerStyle);

            if (n == 0)
            {
                float w = (l.rOuter - l.rInner) * 0.9f;
                GUI.Label(new Rect(l.center.x - w * 0.5f, l.center.y - l.rInner - (l.rOuter - l.rInner) * 0.55f, w, 40f), emptyLabel, emptyStyle);
                return;
            }

            float ring = l.rOuter - l.rInner;
            float rm = l.rInner + ring * 0.5f;
            float arc = 2f * Mathf.PI * rm * Step(n) / 360f;
            float iconSize = Mathf.Clamp(Mathf.Min(ring, arc) * 0.36f, 18f, 64f);
            float labelW = Mathf.Clamp(Mathf.Min(ring * 1.05f, arc * 0.92f), 50f, 180f);

            for (int i = 0; i < n; i++)
            {
                var ctl = controls[i];
                float mid = StartAngle(i, n) + Step(n) * 0.5f;
                var p = l.center + (Vector2)Dir(mid) * rm;
                var iconRect = new Rect(p.x - iconSize * 0.5f, p.y - iconSize * 0.5f - 12f, iconSize, iconSize);
                var ownIcon = ctl.buildIcon != null ? ctl.buildIcon : ctl.icon;
                Texture tex = ownIcon != null ? ownIcon : fallbackIcon?.Invoke(ctl);
                if (tex != null)
                {
                    var oldColor = GUI.color;
                    if (ownIcon == null) GUI.color *= GWPlaceholderIcons.RadialTint;
                    GUI.DrawTexture(iconRect, tex, ScaleMode.ScaleToFit, true);
                    GUI.color = oldColor;
                }

                var name = GWMenu.PlainName(ctl.buildName ?? ctl.name);
                if (string.IsNullOrEmpty(name)) name = "—";
                GUI.Label(new Rect(p.x - labelW * 0.5f, iconRect.yMax + 2f, labelW, 30f), name, nameStyle);
                var tl = typeLabel?.Invoke(ctl);
                if (!string.IsNullOrEmpty(tl))
                    GUI.Label(new Rect(p.x - labelW * 0.5f, iconRect.yMax + 30f, labelW, 14f), tl, typeStyle);

                var sev = severity?.Invoke(i) ?? GWSeverity.None;
                if (sev >= GWSeverity.Warning)
                {
                    var bp = c3 + Dir(mid) * (l.rOuter - 11f);
                    Handles.color = ColRim;
                    Handles.DrawSolidDisc(bp, fwd, 7f);
                    Handles.color = SeverityColor(sev);
                    Handles.DrawSolidDisc(bp, fwd, 5.5f);
                }
            }
        }
    }
}
