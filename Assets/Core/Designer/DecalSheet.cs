using System;
using System.Collections.Generic;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>A rectangle of a decal, in metres from its middle, with the piece of the picture that goes on it.</summary>
    public readonly struct DecalStamp
    {
        public readonly double Left, Bottom, Right, Top;
        public readonly PicturePoint From, To;   // at the bottom left and the top right

        public DecalStamp(double left, double bottom, double right, double top, PicturePoint from, PicturePoint to)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
            From = from;
            To = to;
        }

        public PicturePoint At(double x, double y)
        {
            double u = (x - Left) / (Right - Left), v = (y - Bottom) / (Top - Bottom);
            return new PicturePoint(From.U + (To.U - From.U) * u, From.V + (To.V - From.V) * v);
        }
    }

    /// <summary>
    /// The sheet of marks and letters that comes with the game. SourceData/MakeDecals.py draws it, and DecalTable says what lies
    /// where. A text is put together from its letters, side by side.
    /// </summary>
    public static class DecalSheet
    {
        public const int LongestText = 24;
        private const double Space = 0.36, BetweenSigns = 0.16;   // shares of the height
        // A little more than the shape itself is cut out, so that its soft edge is not cut off.
        private const double Border = 0.02;

        public static IReadOnlyList<string> Marks { get { return MarkNames; } }
        private static readonly string[] MarkNames = Array.ConvertAll(DecalTable.Marks, mark => mark.name);

        public static bool IsMark(string name) { return Array.IndexOf(MarkNames, name) >= 0; }

        /// <summary>How many times as wide as high a new mark is.</summary>
        public static double StartWidthOf(string mark) { return DecalTable.Marks[Array.IndexOf(MarkNames, mark)].wide; }

        /// <summary>Whether a mark is a line, which can be as long as the player wants.</summary>
        public static bool CanStretch(string mark) { return StartWidthOf(mark) > 1.0; }

        /// <summary>What can be written of a text: capitals, numbers and a few signs.</summary>
        public static string Writable(string text)
        {
            var clean = new StringBuilder();
            foreach (char c in (text ?? "").ToUpperInvariant())
                if (clean.Length < LongestText && (c == ' ' || SignIndex(c) >= 0)) clean.Append(c);
            return clean.ToString();
        }

        /// <summary>Whether a text has something to show and nothing that cannot be written.</summary>
        public static bool IsText(string text) { return !string.IsNullOrEmpty(text) && text.Trim().Length > 0 && Writable(text) == text; }

        /// <summary>The width of a text as a share of its height.</summary>
        public static double WidthOf(string text)
        {
            double width = 0.0;
            foreach (char c in text) width += WidthOf(c) + BetweenSigns;
            return Math.Max(Space, width - BetweenSigns);
        }

        private static double WidthOf(char sign)
        {
            int index = SignIndex(sign);
            return index >= 0 ? DecalTable.Signs[index].width : Space;
        }

        private static int SignIndex(char sign) { return Array.FindIndex(DecalTable.Signs, s => s.sign == sign); }

        /// <summary>The piece of the sheet with a mark, to show it on a button.</summary>
        public static DecalStamp PictureOf(string mark)
        {
            int index = Array.IndexOf(MarkNames, mark);
            return Stamp(DecalTable.Signs.Length + index, -0.5, 0.5, 1.0, 1.0, SideBorder(index), false);
        }

        /// <summary>A mark that repeats has none at its left and right, because the next copy begins there.</summary>
        private static double SideBorder(int mark) { return DecalTable.Marks[mark].repeats ? 0.0 : Border; }

        /// <summary>The rectangles that a decal is made of.</summary>
        internal static List<DecalStamp> StampsOf(Decal decal)
        {
            switch (decal.Source)
            {
                case DecalSource.Text: return StampsOfText(decal.Name, decal.Size);
                case DecalSource.Mark: return StampsOfMark(decal);
                default: return new List<DecalStamp> { new DecalStamp(-decal.Width * 0.5, -decal.Size * 0.5, decal.Width * 0.5, decal.Size * 0.5, new PicturePoint(0.0, 0.0), new PicturePoint(1.0, 1.0)) };
            }
        }

        private static List<DecalStamp> StampsOfText(string text, double size)
        {
            var stamps = new List<DecalStamp>();
            double x = -WidthOf(text) * size * 0.5;
            foreach (char c in text)
            {
                double width = WidthOf(c);
                int index = SignIndex(c);
                if (index >= 0) stamps.Add(Stamp(index, x, x + width * size, size, width, Border, false));
                x += (width + BetweenSigns) * size;
            }
            return stamps;
        }

        private static List<DecalStamp> StampsOfMark(Decal decal)
        {
            int index = Array.IndexOf(MarkNames, decal.Name), copies = DecalTable.Marks[index].repeats ? Math.Max(1, (int)Math.Round(decal.Wide)) : 1;
            var stamps = new List<DecalStamp>();
            for (int i = 0; i < copies; i++)
            {
                double left = decal.Width * ((double)i / copies - 0.5);
                stamps.Add(Stamp(DecalTable.Signs.Length + index, left, left + decal.Width / copies, decal.Size, 1.0, SideBorder(index), decal.Flipped));
            }
            return stamps;
        }

        /// <summary>
        /// The shape in a cell of the sheet, put between left and right. shown is the width of the shape in the cell, and sideways
        /// is the border at its left and right, both as shares of its height.
        /// </summary>
        private static DecalStamp Stamp(int cell, double left, double right, double size, double shown, double sideways, bool flipped)
        {
            const double Cell = 1.0 / DecalTable.Grid, High = Cell * DecalTable.InsideShare;
            double u = (cell % DecalTable.Grid + 0.5) * Cell, v = 1.0 - (cell / DecalTable.Grid + 0.5) * Cell, stretched = (right - left) / shown * sideways;
            double halfU = High * (shown * 0.5 + sideways) * (flipped ? -1.0 : 1.0), halfV = High * (0.5 + Border);
            return new DecalStamp(left - stretched, -size * (0.5 + Border), right + stretched, size * (0.5 + Border), new PicturePoint(u - halfU, v - halfV), new PicturePoint(u + halfU, v + halfV));
        }
    }
}
