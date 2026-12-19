using System;

namespace RelativisticTrader.Core
{
    /// <summary>A strip of another material that a face wears along one of its edges.</summary>
    public readonly struct Trim
    {
        public readonly PaintStyle Style;
        /// <summary>The colour as 0xRRGGBB.</summary>
        public readonly int Colour;
        /// <summary>How wide the strip is, as a share of the inner radius of the face.</summary>
        public readonly double Width;

        public Trim(PaintStyle style, int colour, double width)
        {
            Style = style;
            Colour = colour;
            Width = width;
        }
    }

    /// <summary>The rules for how two materials meet. This is the place to change how joints look.</summary>
    public static class MaterialJoints
    {
        private const int Dark = 0x3C3F45, Steel = 0x777B84;

        /// <summary>The trim keeps the colour of the face that wears it.</summary>
        private const int OwnColour = -1;

        /// <summary>Materials of one family meet the others in the same way.</summary>
        [Flags]
        private enum Family { Plate = 1, Glass = 2, Structure = 4, Hot = 8, Marking = 16, Light = 32, Any = 63 }

        /// <summary>The shapes of joint at which a trim is worn.</summary>
        [Flags]
        private enum At
        {
            Flat = 1,
            /// <summary>Also where the two faces make a corner.</summary>
            Corner = 2,
            /// <summary>Also where a real gap already keeps the two apart.</summary>
            Gap = 4
        }

        // The first rule that fits a pair decides, and only one of the two faces ever wears the trim.
        private static readonly Rule[] Rules =
        {
            //        worn by           next to           trim               colour     width  at                              why
            new Rule(Family.Light,     Family.Light,     PaintStyle.Gasket, Dark,      0.06, At.Flat),                        // two colours of light stay apart
            new Rule(Family.Any,       Family.Light,     PaintStyle.Frame,  Dark,      0.14, At.Flat | At.Corner),            // what is around a lamp becomes its housing
            new Rule(Family.Glass,     Family.Glass,     PaintStyle.Frame,  Steel,     0.10, At.Flat | At.Corner),            // two kinds of window share one post
            new Rule(Family.Glass,     Family.Any,       PaintStyle.Frame,  Steel,     0.16, At.Flat | At.Corner | At.Gap),   // glass always sits in a frame
            new Rule(Family.Hot,       Family.Hot,       PaintStyle.Gasket, Dark,      0.08, At.Flat | At.Corner),            // two radiators need no shield
            new Rule(Family.Any,       Family.Hot,       PaintStyle.Heat,   Dark,      0.13, At.Flat | At.Corner | At.Gap),   // what is next to a radiator gets a heat shield
            new Rule(Family.Marking,   Family.Any,       PaintStyle.Gasket, Dark,      0.10, At.Flat | At.Corner),            // warning stripes end in a dark line
            new Rule(Family.Plate,     Family.Structure, PaintStyle.Lip,    OwnColour, 0.16, At.Flat | At.Corner),            // armour is bolted onto open structure
            new Rule(Family.Structure, Family.Structure, PaintStyle.Gasket, Dark,      0.08, At.Flat | At.Corner),
            new Rule(Family.Plate,     Family.Plate,     PaintStyle.Gasket, Dark,      0.07, At.Flat)                         // two colours of armour: a thin seal, but an edge is enough by itself
        };

        /// <summary>The trim that my face needs along its edge with their face, or null.</summary>
        public static Trim? Between(Paint mine, Paint theirs, Bend bend, bool groove)
        {
            if (mine.SameMaterial(theirs)) return null;
            Family my = FamilyOf(mine.Style), their = FamilyOf(theirs.Style);
            foreach (Rule rule in Rules)
            {
                bool iCanWearIt = rule.Fits(my, their), theyCanWearIt = rule.Fits(their, my);
                if (!iCanWearIt && !theyCanWearIt) continue;
                bool iWearIt = iCanWearIt && (!theyCanWearIt || ComesFirst(mine, theirs));
                return iWearIt && rule.IsWornAt(bend, groove) ? rule.TrimFor(mine) : (Trim?)null;
            }
            return null;
        }

        private static Family FamilyOf(PaintStyle style)
        {
            switch (style)
            {
                case PaintStyle.Windows:
                case PaintStyle.Residential:
                case PaintStyle.Greenhouse: return Family.Glass;
                case PaintStyle.Reinforced:
                case PaintStyle.Industrial: return Family.Structure;
                case PaintStyle.Radiator: return Family.Hot;
                case PaintStyle.Hazard: return Family.Marking;
                case PaintStyle.Light: return Family.Light;
                default: return Family.Plate;
            }
        }

        /// <summary>Picks one of two equal materials by their paint and not by their place, so that mirrored places look the same.</summary>
        private static bool ComesFirst(Paint a, Paint b) { return a.Colour != b.Colour ? a.Colour < b.Colour : a.Style < b.Style; }

        private sealed class Rule
        {
            private readonly Family _wearer, _other;
            private readonly PaintStyle _style;
            private readonly int _colour;
            private readonly double _width;
            private readonly At _at;

            public Rule(Family wearer, Family other, PaintStyle style, int colour, double width, At at)
            {
                _wearer = wearer;
                _other = other;
                _style = style;
                _colour = colour;
                _width = width;
                _at = at;
            }

            public bool Fits(Family wearer, Family other) { return (_wearer & wearer) != 0 && (_other & other) != 0; }

            public bool IsWornAt(Bend bend, bool groove)
            {
                return (bend == Bend.Flat || (_at & At.Corner) != 0) && (!groove || (_at & At.Gap) != 0);
            }

            public Trim TrimFor(Paint wearer) { return new Trim(_style, _colour == OwnColour ? wearer.Colour : _colour, _width); }
        }
    }
}
