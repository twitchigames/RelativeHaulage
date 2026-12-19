using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Puts parts anywhere on a surface, without a joint. It is made for details such as antennas and hatches, but any part with a
    /// port can stand on a surface in the same way.
    /// </summary>
    public static class DesignDetail
    {
        private const double FaceShare = 0.85;      // how much of a face a detail fills if the player has not chosen its size
        private const double ClearlyLonger = 1.2;   // a face is long if one side is this many times the other
        private const double DeepestSink = 0.07;    // in sizes of the part

        /// <summary>
        /// Where a part would stand if it is put on a place on a face, as Surface.Hit gives them. It is turned along the edges of
        /// the face. With toMiddle it stands in the middle of the face. A detail whose size is not among the options gets one
        /// that fits the face. Null if the design is full.
        /// </summary>
        public static Snap Find(Design design, string type, IReadOnlyDictionary<string, double> options, SurfaceFace face, Vec3 place, bool toMiddle = false, int extraTurn = 0)
        {
            PartType part = PartsLibrary.Find(type);
            if (part == null) throw new ArgumentException("There is no part called '" + type + "'.");
            if (design.Parts.Count >= DesignSteps.MostParts || design.Part(face.Part) == null) return null;
            return Stand(design, DesignSteps.Placements(design), part, options, face, toMiddle ? face.Centre : place, UpAlong(face, part.Keeps), extraTurn, null);
        }

        /// <summary>
        /// The same part on the other faces, for example all faces of Surface.Whole, so that one click puts radiators all along a
        /// beam. Each stands at the same place on its face as the first one does, or in the middle if that place is not on it.
        /// Faces where it would run into something are left out, and so is the rest once the design is full.
        /// </summary>
        public static List<Snap> Fill(Design design, string type, Snap first, SurfaceFace face, IEnumerable<SurfaceFace> others)
        {
            var found = new List<Snap>();
            PartType part = PartsLibrary.Find(type);
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            DesignSpot spot = first.Joint.Spot.Seen(places[first.Joint.Part]);
            Vec3 up = UpAlong(face, part.Keeps), offset = spot.At - face.Centre;
            double along = offset.Dot(up), aside = offset.Dot(Geometry.Cross(up, face.Normal));
            PartShape shape = part.Shape(first.Options, PartsLibrary.Levels - 1);
            foreach (SurfaceFace other in others)
            {
                if (other == face || design.Parts.Count + 1 + found.Count >= DesignSteps.MostParts) continue;
                Vec3 otherUp = UpAlong(other, part.Keeps), at = other.Centre + otherUp * along + Geometry.Cross(otherUp, other.Normal) * aside;
                Snap snap = Stand(design, places, part, first.Options, other, other.Holds(at) ? at : other.Centre, otherUp, first.Joint.Turn, first.Joint.Shift);
                bool clear = !snap.Collides && !Touches(shape, snap, first);
                foreach (Snap made in found) clear = clear && !Touches(shape, snap, made);
                if (clear) found.Add(snap);
            }
            return found;
        }

        private static bool Touches(PartShape shape, Snap a, Snap b) { return DesignSteps.Overlap(shape, a.Placement, shape, b.Placement); }

        private static Snap Stand(Design design, Dictionary<string, DesignPlacement> places, PartType part, IReadOnlyDictionary<string, double> options, SurfaceFace face, Vec3 at, Vec3 up, int extraTurn, DesignShift shift)
        {
            DesignPlacement host = places[face.Part], toHost = host.Inverse();
            at += face.Normal * (face.Centre - at).Dot(face.Normal);   // a ray that hit the side of a plate means the plate
            var spot = new DesignSpot(at, face.Normal, up);
            if (face.IsFloor) spot = spot.Seen(toHost).Lifted(DesignSteps.ShapeOf(design.Part(face.Part), 0)).Seen(host);
            Dictionary<string, double> chosen = part.IsDetail && (options == null || !options.ContainsKey(part.FitOption)) ? Fitting(part, options, face, up) : part.Complete(options);
            PartShape shape = part.Shape(chosen, PartsLibrary.Levels - 1);
            int turn = DesignSteps.InRange(extraTurn, DesignSteps.SpotTurns);
            PartSocket own = part.IsDetail ? null : BestOwn(part, shape, spot, ref turn);
            if (part.IsDetail) spot = new DesignSpot(spot.At, spot.Out, spot.Up, SinkFor(DesignSteps.ShapeOf(design.Part(face.Part), 0), spot.Seen(toHost), shape.Blocks[0], turn));
            DesignPlacement place = DesignSteps.Standing(spot.Placement, own, turn);
            var joint = new DesignJoint(face.Part, spot.Seen(toHost), own != null ? own.Name : null, turn).WithShift(shift);
            if (shift != null) place = shift.On(place, shape.Centre);
            return new Snap(joint, chosen, place, DesignSnap.Collides(design, places, shape, place, face.Part), 0.0);
        }

        // ---- Turning ----

        /// <summary>
        /// The direction on a face that the top of a part points to: along an edge or straight across one, whichever goes up the
        /// most. On a floor, forward counts as up. A part that lies lengthwise follows the long side of a long face.
        /// </summary>
        private static Vec3 UpAlong(SurfaceFace face, PartKeeps keeps)
        {
            var wanted = new Vec3(0.01, 1.0, 0.1);
            double longest = 0.0, shortest = double.PositiveInfinity;
            for (int i = 0; i < face.Corners.Length; i++)
            {
                double length = Geometry.Distance(face.Corner(i), face.Corner(i + 1));
                longest = Math.Max(longest, length);
                shortest = Math.Min(shortest, length);
            }
            bool followsLength = keeps == PartKeeps.Lengthwise && face.Kind == FaceKind.Panel && longest > shortest * ClearlyLonger;
            Vec3 best = Vec3.Zero;
            double highest = double.NegativeInfinity;
            for (int i = 0; i < face.Corners.Length; i++)
            {
                Vec3 edge = face.Corner(i + 1) - face.Corner(i), along = edge.Normalized(), across = Geometry.Cross(face.Normal, along);
                if (followsLength && edge.Length < longest * (1.0 - 1e-6)) continue;
                foreach (Vec3 way in followsLength ? new[] { along, -along } : new[] { along, -along, across, -across })
                    if (way.Dot(wanted) > highest + 1e-6) { highest = way.Dot(wanted); best = way; }
            }
            return best;
        }

        /// <summary>For a part with sockets: the one to stand on, and the turn, that keep the part most upright. turn holds the extra steps when this is called.</summary>
        private static PartSocket BestOwn(PartType part, PartShape shape, DesignSpot spot, ref int turn)
        {
            PartSocket best = null;
            int bestTurn = 0;
            double highest = double.NegativeInfinity;
            foreach (PartSocket own in shape.Sockets)
                for (int t = 0; t < DesignSteps.SpotTurns && !own.OnlyCarries; t++)
                {
                    double score = DesignSnap.Score(part.Keeps, DesignSteps.Standing(spot.Placement, own, t));
                    if (score > highest + 1e-9) { highest = score; best = own; bestTurn = t; }
                }
            turn = DesignSteps.InRange(bestTurn + turn, DesignSteps.SpotTurns);
            return best;
        }

        // ---- Size and depth ----

        /// <summary>The options with a size that fits the face, but never larger than the size the part starts with.</summary>
        private static Dictionary<string, double> Fitting(PartType part, IReadOnlyDictionary<string, double> options, SurfaceFace face, Vec3 up)
        {
            Dictionary<string, double> chosen = part.Complete(options);
            Vec3 foot = part.Shape(chosen, PartsLibrary.Levels - 1).Blocks[0].Half, aside = Geometry.Cross(up, face.Normal);
            double room = Math.Min(Math.Min(RoomTowards(face, aside), RoomTowards(face, -aside)) / foot.X, Math.Min(RoomTowards(face, up), RoomTowards(face, -up)) / foot.Y);
            foreach (PartOption o in part.Options)
                if (o.Key == part.FitOption) chosen[o.Key] = o.Nearest(o.Start * Math.Min(1.0, room * FaceShare));
            return chosen;
        }

        /// <summary>How far it is from the middle of a face to its edge in a direction.</summary>
        private static double RoomTowards(SurfaceFace face, Vec3 way)
        {
            double room = double.PositiveInfinity;
            for (int i = 0; i < face.Corners.Length; i++)
            {
                Vec3 outward = Geometry.Cross(face.Corner(i + 1) - face.Corner(i), face.Normal).Normalized();
                double towards = way.Dot(outward);
                if (towards > 1e-9) room = Math.Min(room, (face.Corner(i) - face.Centre).Dot(outward) / towards);
            }
            return room;
        }

        /// <summary>
        /// How deep a detail has to go into the surface so that no corner of its foot floats, for example on a ball. Where the
        /// surface ends or drops away steeply, that corner does not count.
        /// </summary>
        private static double SinkFor(PartShape host, DesignSpot spot, PartBlock foot, int turn)
        {
            DesignPlacement place = DesignSteps.Standing(spot.Placement, null, turn);
            double size = 2.0 * Math.Max(foot.Half.X, foot.Half.Y), deepest = 0.0;
            foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 })
                {
                    double drop = DropTo(host, place.Point(new Vec3(x * foot.Half.X, y * foot.Half.Y, size)), -spot.Out) - size;
                    if (drop < size * DeepestSink * 2.0) deepest = Math.Max(deepest, drop);
                }
            return Math.Min(Math.Max(0.0, deepest - size * PartsDetails.Skirt), size * DeepestSink);
        }

        private static double DropTo(PartShape host, Vec3 from, Vec3 way)
        {
            double closest = double.PositiveInfinity;
            foreach (PartFace f in host.Faces)
            {
                double towards = f.Normal.Dot(way);
                if (f.Role == PartFaceRole.Side || towards > -0.2) continue;
                double at = (f.Corners[0] - from).Dot(f.Normal) / towards;
                if (at > 0.0 && at < closest && Geometry.Distance(DesignSpot.ClosestOn(f.Corners, from + way * at), from + way * at) < 1e-6) closest = at;
            }
            return closest;
        }
    }
}
