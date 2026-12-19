using System;
using UnityEngine;

namespace Otuken.UI
{
    /// <summary>
    /// HUD placement in virtual canvas pixels (1280×720 reference, height-matched), origin TOP-LEFT and y down like
    /// the SPEC, inside the safe rectangle. Widgets convert with <see cref="ToAnchored"/>.
    /// </summary>
    public static class HudLayout
    {
        /// <summary>Health panel: phones top left under the pause/mic/hero buttons [FIX 19.4.9]; PC bottom left.</summary>
        public static Vector2 HealthPanel(Rect safe, bool phone, float hudScale)
        {
            if (phone) return new Vector2(safe.xMin + 12f, safe.yMin + 72f + 92f * hudScale);
            return new Vector2(safe.xMin + 24f * hudScale, safe.yMax - 26f * hudScale);
        }

        /// <summary>Phone health panel numbers: token r 20, number 24 px, "/ max" 12 px, bar 200 × 12 (8.3.4).</summary>
        public static readonly Vector2 PhoneBar = new Vector2(200f, 12f);
        public static Vector2 PcBar(float k) => new Vector2(260f * k, 14f * k);

        /// <summary>Status chips: under the health panel on phones, (12, 140) from the safe corner on PC (8.3.20).</summary>
        public static Vector2 StatusChips(Rect safe, bool phone, float hudScale)
        {
            if (phone) { var h = HealthPanel(safe, true, hudScale); return new Vector2(h.x, h.y + 56f); }
            return new Vector2(safe.xMin + 12f, safe.yMin + 140f);
        }

        /// <summary>Top-left buttons 52×52: pause at +(12, 10); mic at +72 when online; hero at +72 or +132 (8.3.19).</summary>
        public static Vector2 TopButton(Rect safe, int slot) => new Vector2(safe.xMin + 12f + 60f * slot, safe.yMin + 10f);

        /// <summary>Score panel width min(580, vw − 300), 64 tall, at safe.y + 10 (8.3.12).</summary>
        public static float ScoreWidth(float vw) => MathF.Min(580f, vw - 300f);

        /// <summary>PC ability tiles: three 60k tiles, 12k gaps, right edge at safe.right − 24k (order alt, skill2, skill).</summary>
        public static Vector2 PcTile(Rect safe, int index, float k)
        {
            float size = 60f * k, gap = 12f * k;
            float right = safe.xMax - 24f * k;
            float x = right - (3 - index) * size - (2 - index) * gap;
            return new Vector2(x, safe.yMax - 26f * k - size);
        }

        /// <summary>PC ultimate: bottom centre, radius 44k, centre at safe.bottom − 26k − r (8.3.6).</summary>
        public static Vector2 PcUltCentre(Rect safe, float k) => new Vector2(safe.center.x, safe.yMax - 26f * k - 44f * k);

        /// <summary>Kill feed rows from y + 112, 330 × 24 at 28 px pitch, right aligned (8.3.17).</summary>
        public static Vector2 KillFeedRow(Rect safe, int row) => new Vector2(safe.xMax - 12f - 330f, safe.yMin + 112f + 28f * row);

        /// <summary>Top-left canvas point (y down) to an anchored position for a RectTransform anchored top-left.</summary>
        public static Vector2 ToAnchored(Vector2 topLeftPoint) => new Vector2(topLeftPoint.x, -topLeftPoint.y);

        /// <summary>Unity's Screen.safeArea (pixels, y up) to the virtual canvas (y down) for a canvas of height 720.</summary>
        public static Rect SafeToCanvas(Rect safePx, float screenW, float screenH, float canvasH = 720f)
        {
            if (screenH <= 0f) return new Rect(0, 0, canvasH * 16f / 9f, canvasH);
            float k = canvasH / screenH;
            float top = (screenH - safePx.yMax) * k;
            return new Rect(safePx.xMin * k, top, safePx.width * k, safePx.height * k);
        }
    }

    /// <summary>Grid that fits N hero cards in an area: picks the column count giving the largest square cell.</summary>
    public static class HeroGridLayout
    {
        public struct Result
        {
            public int Columns, Rows;
            public float Cell;
        }

        public static Result Fit(int count, float width, float height, float gap, float maxCell)
        {
            var best = new Result { Columns = Math.Max(1, count), Rows = 1, Cell = 0f };
            for (int c = 1; c <= Math.Max(1, count); c++)
            {
                int r = (count + c - 1) / c;
                float cw = (width - (c - 1) * gap) / c;
                float ch = (height - (r - 1) * gap) / r;
                float cell = MathF.Min(MathF.Min(cw, ch), maxCell);
                // Prefer fewer rows when the cell size ties (6 × 2 over 4 × 3 on a wide strip).
                if (cell > best.Cell + 0.01f || (MathF.Abs(cell - best.Cell) <= 0.01f && r < best.Rows))
                    best = new Result { Columns = c, Rows = r, Cell = cell };
            }
            return best;
        }
    }
}
