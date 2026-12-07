using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Ve vong tron % Tu Vi hoac quat dem nguoc hoi chieu ky nang bang Painter2D trong 1 Draw Call.
    /// </summary>
    public sealed class RadialRingElement : VisualElement
    {
        private float _progress = 0f;
        private Color _trackColor = new Color(0.75f, 0.85f, 0.79f, 0.55f);
        private Color _fillColor = new Color(0.87f, 0.62f, 0.14f, 0.95f);
        private float _lineWidth = 4.5f;

        public RadialRingElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        public void SetProgress(float progress01, Color fillColor, Color trackColor, float width = 4.5f)
        {
            float clamped = Mathf.Clamp01(progress01);
            if (Mathf.Abs(_progress - clamped) < 0.005f &&
                _fillColor == fillColor &&
                _trackColor == trackColor &&
                Mathf.Approximately(_lineWidth, width))
                return;

            _progress = clamped;
            _fillColor = fillColor;
            _trackColor = trackColor;
            _lineWidth = width;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= 4f || h <= 4f) return;

            var painter = ctx.painter2D;
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            float radius = Mathf.Min(w, h) * 0.5f - _lineWidth;
            if (radius <= 2f) return;

            painter.lineCap = LineCap.Round;
            painter.lineWidth = _lineWidth;

            painter.strokeColor = _trackColor;
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.Stroke();

            if (_progress > 0.005f)
            {
                painter.strokeColor = _fillColor;
                painter.BeginPath();
                painter.Arc(center, radius, -90f, -90f + 360f * _progress);
                painter.Stroke();
            }
        }
    }

    /// <summary>
    /// Lop ve duong noi linh mach giua cac node Cay Ky Nang Dao Van bang Painter2D (co Fog of War & Zoom).
    /// </summary>
    public sealed class DaoVanGraphLayer : VisualElement
    {
        private IReadOnlyList<DaoVanNodeSpec> _nodes;
        private readonly Dictionary<string, DaoVanNodeSpec> _nodeById = new Dictionary<string, DaoVanNodeSpec>(StringComparer.Ordinal);
        private int _cachedNodesCount = -1;
        private Func<string, int> _levelLookup;
        private Func<DaoVanNodeSpec, bool> _visibilityLookup;
        private Vector2 _panOffset;
        private float _zoom = 1f;

        public DaoVanGraphLayer()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        public void Bind(IReadOnlyList<DaoVanNodeSpec> nodes, Func<string, int> levelLookup, Vector2 pan, float zoom, Func<DaoVanNodeSpec, bool> visibilityLookup = null)
        {
            bool nodesChanged = !ReferenceEquals(_nodes, nodes) || (nodes != null ? nodes.Count : -1) != _cachedNodesCount;
            _nodes = nodes;
            if (nodesChanged)
            {
                _nodeById.Clear();
                _cachedNodesCount = nodes != null ? nodes.Count : -1;
                if (nodes != null)
                {
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var n = nodes[i];
                        if (n != null && !string.IsNullOrEmpty(n.id))
                            _nodeById[n.id] = n;
                    }
                }
            }
            _levelLookup = levelLookup;
            _visibilityLookup = visibilityLookup;
            _panOffset = pan;
            _zoom = Mathf.Clamp(zoom, 0.45f, 1.85f);
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            if (_nodes == null || _levelLookup == null) return;
            float cx = contentRect.width * 0.5f + _panOffset.x;
            float cy = contentRect.height * 0.5f + _panOffset.y;

            var painter = ctx.painter2D;
            painter.lineCap = LineCap.Round;

            for (int i = 0; i < _nodes.Count; i++)
            {
                var node = _nodes[i];
                if (string.IsNullOrEmpty(node.parentId)) continue;
                if (_visibilityLookup != null && !_visibilityLookup(node)) continue;

                DaoVanNodeSpec parent = FindParent(node.parentId);
                if (parent == null) continue;
                if (_visibilityLookup != null && !_visibilityLookup(parent)) continue;

                Vector2 a = new Vector2(cx + parent.normalizedPos.x * _zoom, cy + parent.normalizedPos.y * _zoom);
                Vector2 b = new Vector2(cx + node.normalizedPos.x * _zoom, cy + node.normalizedPos.y * _zoom);

                bool unlocked = _levelLookup(node.id) > 0;
                bool parentActive = _levelLookup(parent.id) > 0;

                painter.lineWidth = Mathf.Clamp((unlocked ? 4.4f : 2.6f) * _zoom, 1.6f, 7.2f);
                painter.strokeColor = unlocked
                    ? new Color(0.84f, 0.60f, 0.16f, 0.94f)
                    : parentActive
                        ? new Color(0.16f, 0.58f, 0.46f, 0.78f)
                        : new Color(0.62f, 0.70f, 0.67f, 0.45f);

                painter.BeginPath();
                painter.MoveTo(a);
                Vector2 mid = (a + b) * 0.5f + new Vector2((b.y - a.y) * 0.08f, (a.x - b.x) * 0.08f);
                painter.QuadraticCurveTo(mid, b);
                painter.Stroke();
            }
        }

        private DaoVanNodeSpec FindParent(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _nodeById.TryGetValue(id, out var found) ? found : null;
        }
    }

    /// <summary>
    /// Animated Painter2D Shimmer & Corner Sparkle Border Overlay for High-Tier UI items
    /// (Dia/Thien Equipment, Lv.7-10 Swords, Thuong Pham / Cuc Pham Pills).
    /// Zero shader compatibility risk on WebGL2 & Mobile Safari, auto-pauses when detached or ReduceFlash enabled.
    /// </summary>
    public sealed class ShimmerBorderOverlay : VisualElement
    {
        private Color _primaryGlow;
        private Color _secondaryGlow;
        private bool _isMythic;
        private float _phase;
        private float _phaseOffset;
        private IVisualElementScheduledItem _ticker;
        private bool _staticPaintedInEco;
        private int _reduceFlashTickDivider;

        public ShimmerBorderOverlay(Color primaryGlow, Color secondaryGlow, bool isMythic = false)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = -1;
            style.right = -1;
            style.top = -1;
            style.bottom = -1;
            _primaryGlow = primaryGlow;
            _secondaryGlow = secondaryGlow;
            _isMythic = isMythic;
            _phaseOffset = (GetHashCode() & 0xFF) / 255f;

            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<AttachToPanelEvent>(_ => StartTicker());
            RegisterCallback<DetachFromPanelEvent>(_ => StopTicker());
        }

        private void StartTicker()
        {
            if (_ticker != null) return;
            _staticPaintedInEco = false;
            _ticker = schedule.Execute(() =>
            {
                if (panel == null ||
                    resolvedStyle.display == DisplayStyle.None ||
                    resolvedStyle.visibility == Visibility.Hidden ||
                    resolvedStyle.opacity <= 0.01f)
                    return;

                var budget = RenderQualityBudget.ResolveCurrent();
                if (budget.isAfkDim || budget.isSoftwareUltraLow || budget.isMinimalVfx)
                {
                    // Static high-tier frame once under eco/software GPU budgets (0 ongoing Painter2D tessellations).
                    if (!_staticPaintedInEco)
                    {
                        _staticPaintedInEco = true;
                        _phase = _phaseOffset;
                        MarkDirtyRepaint();
                    }
                    return;
                }
                _staticPaintedInEco = false;

                bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;
                if (reduceFlash && ((++_reduceFlashTickDivider & 1) != 0))
                    return;

                _phase = Mathf.Repeat(Time.unscaledTime * (reduceFlash ? 0.18f : (_isMythic ? 0.56f : 0.40f)) + _phaseOffset, 1f);
                MarkDirtyRepaint();
            }).Every(66); // Smooth ~15 FPS shimmer (~40% fewer Painter2D repaints on WebGL)
        }

        private void StopTicker()
        {
            _ticker?.Pause();
            _ticker = null;
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            float w = contentRect.width;
            float h = contentRect.height;
            if (w <= 10f || h <= 10f) return;

            var painter = ctx.painter2D;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;

            float pad = 1.5f;
            float rw = w - pad * 2f;
            float rh = h - pad * 2f;
            float perim = 2f * (rw + rh);
            if (perim <= 8f) return;

            // 1. Animated luminous trail sweeping smoothly around the item border!
            int sweepCount = _isMythic ? 2 : 1;
            for (int s = 0; s < sweepCount; s++)
            {
                float headU = Mathf.Repeat(_phase + s * 0.5f, 1f);
                Color col = (s == 0) ? _primaryGlow : _secondaryGlow;
                DrawPerimeterArc(painter, pad, pad, rw, rh, headU, _isMythic ? 0.24f : 0.19f, _isMythic ? 2.8f : 2.2f, col);
            }

            // 2. Subtle diagonal crystalline gloss streak crossing the upper-left corner periodically
            float sheenWindow = Mathf.Repeat(_phase * 1.15f, 1f);
            if (sheenWindow < 0.35f)
            {
                float u = sheenWindow / 0.35f;
                float diag = Mathf.Lerp(-0.15f, 1.15f, u);
                Vector2 pA = new Vector2(Mathf.Clamp(diag * w, 3f, w - 3f), Mathf.Clamp((diag - 0.35f) * h, 3f, h - 3f));
                Vector2 pB = new Vector2(Mathf.Clamp((diag - 0.35f) * w, 3f, w - 3f), Mathf.Clamp(diag * h, 3f, h - 3f));
                Color sheenCol = new Color(1f, 0.99f, 0.90f, Mathf.Sin(u * Mathf.PI) * (_isMythic ? 0.42f : 0.28f));
                painter.lineWidth = _isMythic ? 3.2f : 2.2f;
                painter.strokeColor = sheenCol;
                painter.BeginPath();
                painter.MoveTo(pA);
                painter.LineTo(pB);
                painter.Stroke();
            }

            // 3. Pulsing 4-point Xianxia corner stars (2 corners for High, 4 corners for Mythic!)
            DrawCornerSparkle(painter, new Vector2(w - 5f, 5f), _phase, _isMythic ? 5.6f : 4.4f, _primaryGlow);
            DrawCornerSparkle(painter, new Vector2(5f, h - 5f), Mathf.Repeat(_phase + 0.5f, 1f), _isMythic ? 5.0f : 3.8f, _secondaryGlow);
            if (_isMythic)
            {
                DrawCornerSparkle(painter, new Vector2(5f, 5f), Mathf.Repeat(_phase + 0.25f, 1f), 4.6f, Color.white);
                DrawCornerSparkle(painter, new Vector2(w - 5f, h - 5f), Mathf.Repeat(_phase + 0.75f, 1f), 4.6f, _primaryGlow);
            }
        }

        private static void DrawPerimeterArc(Painter2D painter, float x, float y, float w, float h, float headU, float tailLenU, float width, Color color)
        {
            const int segs = 10;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float u0 = Mathf.Repeat(headU - tailLenU * t0, 1f);
                float u1 = Mathf.Repeat(headU - tailLenU * t1, 1f);
                Vector2 a = SampleRectPerimeter(x, y, w, h, u0);
                Vector2 b = SampleRectPerimeter(x, y, w, h, u1);
                if ((a - b).sqrMagnitude > (w + h) * (w + h) * 0.25f) continue;

                float fade = Mathf.Pow(1f - t0, 1.6f);
                painter.lineWidth = Mathf.Lerp(width, 0.9f, t0);
                painter.strokeColor = new Color(
                    Mathf.Lerp(color.r, 1f, (1f - t0) * 0.65f),
                    Mathf.Lerp(color.g, 1f, (1f - t0) * 0.65f),
                    Mathf.Lerp(color.b, 1f, (1f - t0) * 0.65f),
                    color.a * fade);
                painter.BeginPath();
                painter.MoveTo(a);
                painter.LineTo(b);
                painter.Stroke();
            }
        }

        private static Vector2 SampleRectPerimeter(float x, float y, float w, float h, float u)
        {
            float perim = 2f * (w + h);
            float d = Mathf.Repeat(u, 1f) * perim;
            if (d <= w) return new Vector2(x + d, y);
            d -= w;
            if (d <= h) return new Vector2(x + w, y + d);
            d -= h;
            if (d <= w) return new Vector2(x + w - d, y + h);
            d -= w;
            return new Vector2(x, y + h - d);
        }

        private static void DrawCornerSparkle(Painter2D painter, Vector2 center, float phase, float maxArm, Color glowColor)
        {
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase * Mathf.PI * 2f)), 2f);
            if (pulse < 0.08f) return;
            float arm = maxArm * (0.45f + 0.55f * pulse);
            painter.lineWidth = 1.45f;
            painter.strokeColor = new Color(
                Mathf.Lerp(glowColor.r, 1f, 0.72f),
                Mathf.Lerp(glowColor.g, 1f, 0.72f),
                Mathf.Lerp(glowColor.b, 1f, 0.72f),
                0.95f * pulse);
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-arm, 0f));
            painter.LineTo(center + new Vector2(arm, 0f));
            painter.MoveTo(center + new Vector2(0f, -arm));
            painter.LineTo(center + new Vector2(0f, arm));
            painter.Stroke();
        }
    }
}
