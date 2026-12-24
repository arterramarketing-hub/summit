using UnityEngine;

namespace Summit
{
    /// <summary>
    /// The end of a run's screen as one column down the safe area: the slip (the itemized bill, or the snowball's score
    /// row by row) at the top, the title under it (YOU SURVIVED / WIPED OUT), the score line, TO CAMP, RIDE AGAIN, the
    /// points card, and the best line at the foot. The HUD places its parts by it (Hud.EndColumn, the slip in
    /// HudReceipt) and the camp's menus theirs (MetaUi.ShowEnd): the two canvases are scaled and fitted to the safe
    /// area alike, so the same numbers mean the same place on both.
    ///
    /// Every part keeps the place it has always had on a phone. On a shorter screen the lower block (TO CAMP, RIDE
    /// AGAIN, the card) rises clear of the best line. The slip has the room from its top margin down to a gap over the
    /// title; when that is too little for its first rows the title and the score line come down towards TO CAMP, then
    /// the slip's top margin closes, then the title shrinks. A slip longer than its room scrolls (HudReceipt).
    /// All in canvas units, y up from the middle of the safe area.
    /// </summary>
    public static class EndLayout
    {
        /// <summary>Where the parts stand on a phone (their middles; the card's top).</summary>
        public const float TitleY = 260f, ScoreY = 150f, PlayY = -90f, PlayH = 132f, RideY = -250f, CardTop = -330f, CardH = 400f;
        /// <summary>The space kept between any two parts of the column; and between the slip's torn edge and the title's line.</summary>
        public const float Gap = 24f, SlipGap = 30f;
        /// <summary>The top of the best line's plate, up from the bottom of the safe area (Hud: its type's foot at 120, the
        /// plate 14 under that and about 66 high), with a little over.</summary>
        const float BestTop = 180f;
        /// <summary>The slip's top, down from the top of the safe area; and as close as it comes on a short screen.</summary>
        const float SlipTop = 70f, SlipTopTight = Brand.Margin;
        /// <summary>The fewest rows the slip is given room for before the title gives way (fewer if it has fewer).</summary>
        const int SlipRowsKept = 3;

        /// <summary>How far TO CAMP, RIDE AGAIN and the points card rise from their places to clear the best line (0 on a phone).</summary>
        public static float Lift(float safeHeight) => Mathf.Max(0f, CardH - CardTop + BestTop + Gap - safeHeight * 0.5f);

        public struct Column
        {
            /// <summary>The title's middle and its scale, the score line's middle.</summary>
            public float titleY, titleScale, scoreY;
            /// <summary>The title's top as it stands (its line's height at its scale).</summary>
            public float titleTop;
            /// <summary>How far the lower block rises (Lift).</summary>
            public float lift;
            /// <summary>The slip's top and the lowest its foot (the torn edge) may come, both down from the top of the safe area (negative).</summary>
            public float slipTop, slipFoot;
        }

        /// <summary>
        /// The column for a safe area of this size (canvas units), a slip of `slipRows` rows (0: none) each `slipRow` high
        /// over its header, total and torn edge (`slipFixed`), a title of this size (its type's width and line height at
        /// scale 1) and a score line this tall (its plate).
        /// </summary>
        public static Column Fit(Vector2 safe, int slipRows, float slipFixed, float slipRow, Vector2 title, float scoreHeight)
        {
            float half = safe.y * 0.5f, scoreHalf = scoreHeight * 0.5f;
            var c = new Column { titleY = TitleY, scoreY = ScoreY, lift = Lift(safe.y) };
            // the title no wider than the screen leaves between its margins
            c.titleScale = title.x > 1f ? Mathf.Min(1f, (safe.x - 2f * Brand.Margin) / title.x) : 1f;
            // the score line's plate clear over TO CAMP (risen or not)
            float floor = PlayY + PlayH * 0.5f + c.lift + Gap;
            if (c.scoreY - scoreHalf < floor) { float up = floor - (c.scoreY - scoreHalf); c.titleY += up; c.scoreY += up; }
            float top = half - SlipTop;
            float TitleTop() => c.titleY + title.y * c.titleScale * 0.5f;
            float Room() => top - (TitleTop() + SlipGap);
            float need = slipRows > 0 ? slipFixed + Mathf.Min(slipRows, SlipRowsKept) * slipRow : 0f;
            if (Room() < need)
            {
                // the title and the score line come down, as far as TO CAMP lets them
                float down = Mathf.Min(need - Room(), Mathf.Max(0f, c.scoreY - scoreHalf - floor));
                c.titleY -= down; c.scoreY -= down;
            }
            if (Room() < need) top = half - SlipTopTight;
            if (Room() < need)
            {
                // and last, the title shrinks (to half at the most), its foot where it is
                float foot = c.titleY - title.y * c.titleScale * 0.5f;
                float h = Mathf.Max(title.y * 0.5f, title.y * c.titleScale - (need - Room()));
                c.titleScale = Mathf.Min(c.titleScale, h / Mathf.Max(1f, title.y));
                c.titleY = foot + title.y * c.titleScale * 0.5f;
            }
            c.titleTop = TitleTop();
            c.slipTop = top - half;
            c.slipFoot = c.titleTop + SlipGap - half;
            return c;
        }
    }
}
