using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Makes the pixels of a player's picture fit to be used as a decal. There are four bytes for each pixel: red, green, blue
    /// and how solid it is. It uses nothing of Unity, so it can run in the background.
    /// </summary>
    public static class DecalPixels
    {
        private const int Solid = 3, PerPixel = 4;

        /// <summary>Halves a picture until no side is longer than largest, and gives a colour to the pixels that cannot be seen.</summary>
        public static byte[] Prepare(byte[] pixels, ref int wide, ref int high, int largest)
        {
            while (Math.Max(wide, high) > largest) pixels = Halve(pixels, ref wide, ref high);
            FillUnseen(pixels);
            return pixels;
        }

        /// <summary>Every new pixel is the mean of four. Solid ones count for more, so that nothing unseen colours the edges.</summary>
        private static byte[] Halve(byte[] old, ref int wide, ref int high)
        {
            int oldWide = wide, oldHigh = high;
            wide = Math.Max(1, oldWide / 2);
            high = Math.Max(1, oldHigh / 2);
            var made = new byte[wide * high * PerPixel];
            for (int y = 0, to = 0; y < high; y++)
            {
                int low = 2 * y * oldWide, up = Math.Min(2 * y + 1, oldHigh - 1) * oldWide;
                for (int x = 0; x < wide; x++, to += PerPixel)
                {
                    int left = 2 * x, right = Math.Min(left + 1, oldWide - 1);
                    int a = (low + left) * PerPixel, b = (low + right) * PerPixel, c = (up + left) * PerPixel, d = (up + right) * PerPixel;
                    int sa = old[a + Solid], sb = old[b + Solid], sc = old[c + Solid], sd = old[d + Solid], sum = sa + sb + sc + sd;
                    if (sum == 0) continue;
                    for (int i = 0; i < Solid; i++) made[to + i] = (byte)((old[a + i] * sa + old[b + i] * sb + old[c + i] * sc + old[d + i] * sd + sum / 2) / sum);
                    made[to + Solid] = (byte)((sum + 2) / 4);
                }
            }
            return made;
        }

        /// <summary>
        /// Gives the pixels that cannot be seen the mean colour of the others. Programs leave them black or white, and that would
        /// shine through at the edges when the picture is drawn smaller.
        /// </summary>
        private static void FillUnseen(byte[] pixels)
        {
            long red = 0, green = 0, blue = 0, weight = 0;
            for (int i = 0; i < pixels.Length; i += PerPixel)
            {
                int solid = pixels[i + Solid];
                red += pixels[i] * solid;
                green += pixels[i + 1] * solid;
                blue += pixels[i + 2] * solid;
                weight += solid;
            }
            if (weight == 0) return;
            byte r = (byte)(red / weight), g = (byte)(green / weight), b = (byte)(blue / weight);
            for (int i = 0; i < pixels.Length; i += PerPixel)
            {
                if (pixels[i + Solid] != 0) continue;
                pixels[i] = r;
                pixels[i + 1] = g;
                pixels[i + 2] = b;
            }
        }
    }
}
