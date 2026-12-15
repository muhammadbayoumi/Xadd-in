using System;

namespace mbi.stationx.core
{
    /// <summary>A side of the road axis, looking toward increasing stations.</summary>
    public enum Side
    {
        /// <summary>To the left of the axis.</summary>
        Left = 1,

        /// <summary>To the right of the axis.</summary>
        Right = 2,
    }

    /// <summary>
    /// Owner ruling R13: a side and a signed offset are both kept, and they must agree. The rule is stated once, here,
    /// in the math frame; the table reader converts a table's signed value before asking.
    /// </summary>
    public static class SideRule
    {
        /// <summary>
        /// True when a side and a signed lateral offset (metres, positive to the left) agree: the offset lies on that
        /// side, or is exactly 0, which agrees with either side.
        /// </summary>
        public static bool Agrees(Side side, double offset)
        {
            if (side != Side.Left && side != Side.Right)
                throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown side.");
            Check.Finite(offset, nameof(offset));
            if (offset == 0.0) return true;
            return side == Side.Left ? offset > 0.0 : offset < 0.0;
        }
    }
}
