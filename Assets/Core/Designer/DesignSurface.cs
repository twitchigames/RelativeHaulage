using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>Collects the faces of all placed parts of a design into one surface that can be painted.</summary>
    public static class DesignSurface
    {
        private const double KeyStep = 0.1;      // metres. Faces of a part made very small can lie closer together
        private const double NormalStep = 0.2;

        // The designs on the sheets are fitted to about this size, so that panels keep their scale while a design grows.
        private const double StationSize = 2000.0, ShipSize = 250.0;

        /// <summary>How large designs of this kind usually are, in metres. It sets how fine the painted detail is.</summary>
        public static double UsualSize(DesignKind kind) { return kind == DesignKind.Ship ? ShipSize : StationSize; }

        /// <summary>The surface of a design. Give the one from before a change, and every part that stayed as it was keeps its faces.</summary>
        public static Surface Of(IEnumerable<PlacedPart> parts, Surface before = null)
        {
            var known = new Dictionary<string, SurfacePart>();
            if (before != null) foreach (SurfacePart part in before.Parts) known[part.Id] = part;
            var made = new List<SurfacePart>();
            foreach (PlacedPart part in parts)
            {
                FacePattern pattern = PatternOf(part);
                SurfacePart old;
                bool isSame = known.TryGetValue(part.Part.Id, out old) && old.Pattern == pattern && old.Placement.Equals(part.Placement);
                made.Add(isSame ? old : new SurfacePart(part.Part.Id, pattern, part.Placement));
            }
            return new Surface(made);
        }

        // Finding the neighbours of every face is by far the most work, and it is the same wherever a part stands. So it is done
        // once for every shape, and forgotten together with the shape. The text tells which sockets are covered.
        private static readonly ConditionalWeakTable<PartShape, Dictionary<string, FacePattern>> Patterns = new ConditionalWeakTable<PartShape, Dictionary<string, FacePattern>>();

        private static FacePattern PatternOf(PlacedPart part)
        {
            var open = new StringBuilder();
            foreach (PartFace face in part.Faces) if (face.Socket != null) open.Append(face.Socket).Append('|');
            Dictionary<string, FacePattern> patterns = Patterns.GetOrCreateValue(part.Shape);
            lock (patterns)
            {
                FacePattern pattern;
                string key = open.ToString();
                if (!patterns.TryGetValue(key, out pattern)) patterns[key] = pattern = new FacePattern(FacesOf(part.Faces));
                return pattern;
            }
        }

        /// <summary>The faces of a part in its own axes, with keys that do not name the part yet.</summary>
        private static List<SurfaceFace> FacesOf(IReadOnlyList<PartFace> faces)
        {
            string[] keys = KeysOf(faces);
            var made = new SurfaceFace[faces.Count];
            var order = new List<SurfaceFace>(faces.Count);
            for (int pass = 0; pass < 2; pass++)   // plates first, because their sides point to them
                for (int i = 0; i < made.Length; i++)
                {
                    PartFace face = faces[i];
                    bool isSide = face.Role == PartFaceRole.Side;
                    if (isSide != (pass == 1)) continue;
                    made[i] = new SurfaceFace(order.Count, "", face.Material, face.Corners, keys[i], isSide && face.Owner >= 0 ? made[face.Owner] : null, face.Role == PartFaceRole.Floor);
                    order.Add(made[i]);
                }
            return order;
        }

        /// <summary>
        /// A key for every face, and no key twice. Most faces are named by their place alone. Where faces lie so close together
        /// that they share that name, the first one a player can paint keeps it, and the others also get a number.
        /// </summary>
        private static string[] KeysOf(IReadOnlyList<PartFace> faces)
        {
            var keys = new string[faces.Count];
            var uses = new Dictionary<string, int>(faces.Count);
            for (int pass = 0; pass < 2; pass++)   // the faces to paint first, then the sides and floors
                for (int i = 0; i < keys.Length; i++)
                {
                    if ((faces[i].Role == PartFaceRole.Surface) != (pass == 0)) continue;
                    string place = PlaceOf(faces[i]);
                    int before;
                    uses.TryGetValue(place, out before);
                    uses[place] = before + 1;
                    keys[i] = before == 0 ? place : place + "|" + Whole(before + 1);
                }
            return keys;
        }

        private static string PlaceOf(PartFace face)
        {
            Vec3 c = face.Centre / KeyStep, n = face.Normal / NormalStep;
            return string.Join("|", "", Whole(face.Corners.Length), Whole(c.X), Whole(c.Y), Whole(c.Z), Whole(n.X), Whole(n.Y), Whole(n.Z));
        }

        private static string Whole(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
    }
}
