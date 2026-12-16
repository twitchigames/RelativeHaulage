using System;

namespace RelativisticTrader.Core
{
    /// <summary>How small a station icon is allowed to get at a given distance.</summary>
    public static class IconScale
    {
        /// <summary>
        /// The smallest radius, in pixels, a station icon is drawn at. Within the standoff distance it is the full minimum, as always.
        /// Beyond that it falls as (standoff / distance) to a power. A power of 1 is the true 1/distance fall-off of angular size, so
        /// the minimum is a tenth at ten standoff distances. A smaller power is gentler: 0.5 falls as the square root, and 0 never shrinks.
        /// </summary>
        public static double MinRadiusPixels(double distanceLy, double standoffLy, double fadePower, double minPixels)
        {
            if (distanceLy <= standoffLy || standoffLy <= 0.0) return minPixels;
            return minPixels * Math.Pow(standoffLy / distanceLy, Math.Max(fadePower, 0.0));
        }
    }
}
