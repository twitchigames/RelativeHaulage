using System;

namespace RelativisticTrader.Core
{
    /// <summary>Where the picture of a decal comes from: a mark of the game, letters of the game, or a file of the player.</summary>
    public enum DecalSource { Mark, Text, Picture }

    /// <summary>
    /// A picture that lies on the surface of a part, such as a name, a stripe or a logo. It belongs to the part and is placed in
    /// the part's own axes, so it goes wherever the part goes. It is never changed: every With gives a new one.
    /// </summary>
    public sealed class Decal
    {
        public const double SmallestSize = 0.1, LargestSize = 5000.0;   // metres
        public const double NarrowestShape = 0.05, WidestShape = 40.0;  // width as a share of the height

        /// <summary>Tells the decals of a design apart while it is open. It is not saved.</summary>
        public readonly int Id;
        /// <summary>The part that it belongs to.</summary>
        public readonly string Part;
        public readonly DecalSource Source;
        /// <summary>The name of the mark, the text itself, or the name of the picture file.</summary>
        public readonly string Name;
        /// <summary>The middle of the decal, the way it looks, and the way its top points before it is turned.</summary>
        public readonly DesignSpot Spot;
        /// <summary>The height in metres.</summary>
        public readonly double Size;
        /// <summary>The width as a share of the height. A text sets its own.</summary>
        public readonly double Wide;
        /// <summary>In degrees, anticlockwise for who looks at it.</summary>
        public readonly double Turn;
        /// <summary>The colour as 0xRRGGBB. White leaves a picture as it is.</summary>
        public readonly int Colour;
        /// <summary>Left and right swapped, so that the copy of a mark on the other side is its mirror image. Never for something to read.</summary>
        public readonly bool Flipped;

        public Decal(int id, string part, DecalSource source, string name, DesignSpot spot, double size, double wide, double turn, int colour, bool flipped = false)
        {
            Id = id;
            Part = part;
            Source = source;
            Name = name;
            Spot = spot;
            Size = Math.Max(SmallestSize, Math.Min(LargestSize, size));
            Wide = source == DecalSource.Text ? DecalSheet.WidthOf(name) : Math.Max(NarrowestShape, Math.Min(WidestShape, wide));
            Turn = turn - 360.0 * Math.Round(turn / 360.0);
            Colour = colour & 0xFFFFFF;
            Flipped = flipped && source == DecalSource.Mark;
        }

        public double Width { get { return Size * Wide; } }

        public Decal WithId(int id) { return new Decal(id, Part, Source, Name, Spot, Size, Wide, Turn, Colour, Flipped); }
        public Decal WithSpot(string part, DesignSpot spot) { return new Decal(Id, part, Source, Name, spot, Size, Wide, Turn, Colour, Flipped); }
        public Decal WithSize(double size) { return new Decal(Id, Part, Source, Name, Spot, size, Wide, Turn, Colour, Flipped); }
        public Decal WithWide(double wide) { return new Decal(Id, Part, Source, Name, Spot, Size, wide, Turn, Colour, Flipped); }
        public Decal WithTurn(double turn) { return new Decal(Id, Part, Source, Name, Spot, Size, Wide, turn, Colour, Flipped); }
        public Decal WithColour(int colour) { return new Decal(Id, Part, Source, Name, Spot, Size, Wide, Turn, colour, Flipped); }
        public Decal WithText(string text) { return new Decal(Id, Part, Source, text, Spot, Size, Wide, Turn, Colour, Flipped); }

        /// <summary>X is to the right and Y is up for who looks at the decal, and Z points out of the surface. In the part's own axes.</summary>
        public DesignPlacement Placement { get { return Spot.Placement.Of(DesignPlacement.TurnedRoundZ(Turn * Math.PI / 180.0)); } }

        /// <summary>
        /// The decal on the other side of a mirror. from is where its part lies, and to is where the part lies that gets the copy.
        /// Its place and the way it leans are mirrored, but what there is to read still reads from left to right.
        /// </summary>
        internal Decal Mirrored(DesignSnap.Reflection across, DesignPlacement from, string part, DesignPlacement to)
        {
            DesignSpot here = Spot.Seen(from), there = new DesignSpot(across.Point(here.At), across.Direction(here.Out), across.Direction(here.Up), here.Sink);
            return new Decal(Id, part, Source, Name, there.Seen(to.Inverse()), Size, Wide, -Turn, Colour, !Flipped);
        }
    }
}
