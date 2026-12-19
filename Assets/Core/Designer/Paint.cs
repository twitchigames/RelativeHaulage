using System;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>What a surface is made of. Each style has its own sheet of designs, named like the style in lower case.</summary>
    public enum PaintStyle
    {
        Smooth, Armor, Reinforced, Windows, Residential, Industrial, Greenhouse, Radiator, Hazard, Light,
        /// <summary>From here on: styles for the trims between two materials (see MaterialJoints), not for whole faces.</summary>
        Frame, Lip, Gasket, Heat
    }

    /// <summary>The paint on one face: a style in a colour, with one of the designs of that style.</summary>
    public readonly struct Paint : IEquatable<Paint>
    {
        /// <summary>The design is picked by the place of the face, so that mirrored places look the same.</summary>
        public const int AutomaticDesign = -1;

        public readonly PaintStyle Style;
        /// <summary>The colour as 0xRRGGBB.</summary>
        public readonly int Colour;
        public readonly int Design;
        /// <summary>How many steps the design is turned: quarter turns on a panel, one corner at a time on a plate.</summary>
        public readonly int Turn;

        public Paint(PaintStyle style, int colour, int design = AutomaticDesign, int turn = 0)
        {
            Style = style;
            Colour = colour & 0xFFFFFF;
            Design = design;
            Turn = turn;
        }

        public Paint WithDesign(int design) { return new Paint(Style, Colour, design, Turn); }
        public Paint WithTurn(int turn) { return new Paint(Style, Colour, Design, turn); }

        /// <summary>Whether two paints look like one material, so that no joint is needed between them.</summary>
        public bool SameMaterial(Paint o) { return Style == o.Style && Colour == o.Colour; }
        public bool Equals(Paint o) { return SameMaterial(o) && Design == o.Design && Turn == o.Turn; }
        public override bool Equals(object o) { return o is Paint && Equals((Paint)o); }
        public override int GetHashCode() { return (((int)Style * 31 + Colour) * 31 + Design) * 31 + Turn; }

        /// <summary>The form used in a design file, such as "Armor #d32a20 -1 0".</summary>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} #{1:x6} {2} {3}", Style, Colour, Design, Turn);
        }

        /// <summary>Reads the form of ToString. A file can come from anybody, so anything else is refused.</summary>
        public static bool TryParse(string text, out Paint paint)
        {
            paint = default(Paint);
            string[] words = (text ?? "").Split(' ');
            PaintStyle style;
            int colour, design, turn;
            if (words.Length != 4 || words[1].Length != 7 || words[1][0] != '#') return false;
            if (!Enum.TryParse(words[0], out style) || !Enum.IsDefined(typeof(PaintStyle), style) || char.IsDigit(words[0][0])) return false;
            if (!int.TryParse(words[1].Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out colour)) return false;
            if (!int.TryParse(words[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out design) || design < AutomaticDesign) return false;
            if (!int.TryParse(words[3], NumberStyles.None, CultureInfo.InvariantCulture, out turn)) return false;
            paint = new Paint(style, colour, design, turn);
            return true;
        }
    }
}
