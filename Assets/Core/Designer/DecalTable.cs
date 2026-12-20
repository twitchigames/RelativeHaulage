// Written by SourceData/MakeDecals.py together with the sheet decals.png. Change it there, not here.

namespace RelativisticTrader.Core
{
    internal static class DecalTable
    {
        public const int Grid = 9;
        public const double InsideShare = 0.75;   // how much of a cell the shape takes up

        /// <summary>Every sign for a text, in the order of the cells, with its width as a share of its height.</summary>
        public static readonly (char sign, double width)[] Signs =
        {
            ('A', 0.64),
            ('B', 0.64),
            ('C', 0.64),
            ('D', 0.64),
            ('E', 0.58),
            ('F', 0.56),
            ('G', 0.64),
            ('H', 0.64),
            ('I', 0.17),
            ('J', 0.58),
            ('K', 0.64),
            ('L', 0.56),
            ('M', 0.84),
            ('N', 0.68),
            ('O', 0.64),
            ('P', 0.64),
            ('Q', 0.64),
            ('R', 0.64),
            ('S', 0.64),
            ('T', 0.64),
            ('U', 0.64),
            ('V', 0.7),
            ('W', 0.92),
            ('X', 0.7),
            ('Y', 0.7),
            ('Z', 0.64),
            ('0', 0.64),
            ('1', 0.4),
            ('2', 0.64),
            ('3', 0.64),
            ('4', 0.64),
            ('5', 0.64),
            ('6', 0.64),
            ('7', 0.64),
            ('8', 0.64),
            ('9', 0.64),
            ('-', 0.4),
            ('.', 0.17),
            ('/', 0.5),
            ('\'', 0.17),
            ('+', 0.52),
            ('!', 0.17),
        };

        /// <summary>The marks, in the cells after the signs: name, starting width as a share of the height, and whether a longer one repeats.</summary>
        public static readonly (string name, double wide, bool repeats)[] Marks =
        {
            ("Line", 8.0, false),
            ("Two lines", 8.0, false),
            ("Thin line", 8.0, false),
            ("Hazard", 6.0, true),
            ("Dashes", 6.0, true),
            ("Arrow line", 6.0, true),
            ("Checkers", 6.0, true),
            ("Arrow", 1.0, false),
            ("Chevron", 1.0, false),
            ("Two chevrons", 1.0, false),
            ("Disc", 1.0, false),
            ("Ring", 1.0, false),
            ("Target", 1.0, false),
            ("Hexagon", 1.0, false),
            ("Hexagon frame", 1.0, false),
            ("Triangle", 1.0, false),
            ("Diamond", 1.0, false),
            ("Star", 1.0, false),
            ("Square frame", 1.0, false),
            ("Warning", 1.0, false),
            ("No entry", 1.0, false),
            ("Dock ring", 1.0, false),
            ("Dock corners", 1.0, false),
            ("Landing", 1.0, false),
            ("Radiation", 1.0, false),
            ("Power", 1.0, false),
            ("Fire", 1.0, false),
            ("Workshop", 1.0, false),
            ("Harbour", 1.0, false),
            ("Shield", 1.0, false),
            ("Planet", 1.0, false),
            ("Wings", 1.0, false),
        };
    }
}
