using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The "decals" list of a design file, from the lowest decal to the one on top. One entry is
    ///   { "part": "p1", "kind": "mark", "text" or "picture", "name": "Arrow", "at": [0, 0, 100], "out": [0, 0, 1], "up": [0, 1, 0],
    ///     "size": 20, "wide": 1, "turn": 45, "colour": "#ffffff", "flipped": false }
    /// in the axes of the part. A picture is named by its file in the Decals folder of the faction. If that file is missing, the
    /// design can still be opened.
    /// </summary>
    internal static class DecalFile
    {
        private const double FurthestAway = 1e5;   // metres
        private const int Decimals = 6;             // a thousandth of a millimetre

        public static List<object> Write(IEnumerable<Decal> decals)
        {
            var list = new List<object>();
            foreach (Decal d in decals)
                list.Add(new Dictionary<string, object>
                {
                    { "part", d.Part }, { "kind", d.Source.ToString().ToLowerInvariant() }, { "name", d.Name },
                    { "at", Numbers(d.Spot.At) }, { "out", Numbers(d.Spot.Out) }, { "up", Numbers(d.Spot.Up) },
                    { "size", d.Size }, { "wide", d.Wide }, { "turn", d.Turn }, { "colour", "#" + d.Colour.ToString("x6", CultureInfo.InvariantCulture) }, { "flipped", d.Flipped }
                });
            return list;
        }

        /// <summary>Reads the list. A file from before there were decals has none. Throws FormatException, with a text for the player, if something is wrong.</summary>
        public static List<Decal> Read(object value, Design design)
        {
            var decals = new List<Decal>();
            if (value == null) return decals;
            var list = value as IList<object>;
            if (list == null) throw new FormatException("The decals of this design cannot be read.");
            if (list.Count > DecalSteps.MostDecals) throw new FormatException("This design has more than " + DecalSteps.MostDecals + " decals.");
            foreach (object item in list) decals.Add(ReadOne(item as IDictionary<string, object>, design, decals.Count + 1));
            return decals;
        }

        private static Decal ReadOne(IDictionary<string, object> decal, Design design, int number)
        {
            string which = "Decal " + number + " of this design ";
            if (decal == null) throw new FormatException(which + "cannot be read.");
            string part = DesignFile.Get(decal, "part") as string, name = DesignFile.Get(decal, "name") as string;
            if (part == null || design.Part(part) == null) throw new FormatException(which + "belongs to a part that is not there.");
            DecalSource source = SourceOf(DesignFile.Get(decal, "kind") as string, which);
            if (!IsName(source, name)) throw new FormatException(which + "has a picture or a text that this game cannot show.");
            Vec3 at = Place(decal, "at", FurthestAway, which), outward = Place(decal, "out", 2.0, which), up = Place(decal, "up", 2.0, which);
            if (outward.Length < 0.5) throw new FormatException(which + "has a wrong \"out\".");
            double size = Number(DesignFile.Get(decal, "size"), Decal.SmallestSize, Decal.LargestSize, "size", which);
            double wide = Number(DesignFile.Get(decal, "wide"), Decal.NarrowestShape, Decal.WidestShape, "wide", which);
            double turn = Number(DesignFile.Get(decal, "turn"), -360.0, 360.0, "turn", which);
            return new Decal(number, part, source, name, new DesignSpot(at, outward, up), size, wide, turn, Colour(DesignFile.Get(decal, "colour") as string, which), true.Equals(DesignFile.Get(decal, "flipped")));
        }

        private static DecalSource SourceOf(string kind, string which)
        {
            foreach (DecalSource source in new[] { DecalSource.Mark, DecalSource.Text, DecalSource.Picture }) if (source.ToString().ToLowerInvariant() == kind) return source;
            throw new FormatException(which + "is of a kind that this game does not know.");
        }

        private static bool IsName(DecalSource source, string name)
        {
            return source == DecalSource.Mark ? DecalSheet.IsMark(name) : source == DecalSource.Text ? DecalSheet.IsText(name) : DecalPictureFile.IsName(name);
        }

        private static int Colour(string text, string which)
        {
            int colour;
            if (text != null && text.Length == 7 && text[0] == '#' && int.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out colour)) return colour;
            throw new FormatException(which + "has no colour like #e9b13c.");
        }

        private static double Number(object value, double least, double most, string name, string which)
        {
            if (value is double && (double)value >= least && (double)value <= most) return (double)value;
            throw new FormatException(which + "has a wrong \"" + name + "\".");
        }

        private static List<object> Numbers(Vec3 v) { return new List<object> { Math.Round(v.X, Decimals), Math.Round(v.Y, Decimals), Math.Round(v.Z, Decimals) }; }

        private static Vec3 Place(IDictionary<string, object> decal, string name, double most, string which)
        {
            var list = DesignFile.Get(decal, name) as IList<object>;
            if (list == null || list.Count != 3) throw new FormatException(which + "has a wrong \"" + name + "\".");
            return new Vec3(Number(list[0], -most, most, name, which), Number(list[1], -most, most, name, which), Number(list[2], -most, most, name, which));
        }
    }
}
