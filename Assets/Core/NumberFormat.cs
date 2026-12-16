using System;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>Numbers for the screen. Plain digits up to six figures, scientific notation only beyond that.</summary>
    public static class NumberFormat
    {
        /// <summary>
        /// The value to the given number of significant figures, but never fewer than the whole-number digits, so 10,090 stays 10,090 at
        /// four figures. Thousands separators, trailing zeros dropped. Values of a million and over, and very small ones, fall back
        /// to scientific notation.
        /// </summary>
        public static string Plain(double value, int significantFigures)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return value.ToString(CultureInfo.InvariantCulture);
            double a = Math.Abs(value);
            if (a == 0.0) return "0";
            if (a >= 1.0e6 || a < 1.0e-4) return value.ToString("G" + significantFigures, CultureInfo.InvariantCulture);

            int exponent = (int)Math.Floor(Math.Log10(a));
            int decimals = Math.Max(0, significantFigures - 1 - exponent);
            string text = value.ToString("N" + decimals, CultureInfo.InvariantCulture);
            if (decimals > 0 && text.IndexOf('.') >= 0) text = text.TrimEnd('0').TrimEnd('.');
            return text;
        }
    }
}
