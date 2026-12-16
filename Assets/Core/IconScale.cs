using System;

namespace RelativisticTrader.Core
{
    /// <summary>How small a station icon is allowed to get at a given distance.</summary>
    public static class IconScale
    {
        /// <summary>
        /// The smallest radius, in pixels, a station icon is drawn at. Within the standoff distance it is the full minimum, as always.
        /// Beyond that the minimum shrinks with the logarithm of the distance, from the full minimum at the standoff distance to
        /// nothing at the vanishing distance, so a station far enough away cannot be seen. A log curve is gentle: the true angular
        /// size would fall as 1/distance and the stations would be gone within a few standoff distances.
        /// </summary>
        public static double MinRadiusPixels(double distanceLy, double standoffLy, double vanishLy, double minPixels)
        {
            if (distanceLy <= standoffLy || vanishLy <= standoffLy) return distanceLy <= standoffLy ? minPixels : 0.0;
            if (distanceLy >= vanishLy) return 0.0;
            double t = Math.Log(distanceLy / standoffLy) / Math.Log(vanishLy / standoffLy);
            return minPixels * (1.0 - t);
        }
    }
}
