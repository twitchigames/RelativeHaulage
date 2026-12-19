using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The text of a design file:
    ///   { "version": 1, "name": "Ran Trade", "kind": "station" or "ship", "lastNumber": 2,
    ///     "parts": [ { "id": "p1", "type": "ball", "options": { "size": 200 }, "at": null },
    ///                { "id": "p2", "type": "pole", "options": {}, "at": { "part": "p1", "socket": "right", "own": "start", "turn": 0 } } ],
    ///     "paint": { }, "decals": [ ] }
    /// What is in the list of decals is told at DecalFile.
    /// A part that stands on a surface has "spot": { "at": [x, y, z], "out": [0, 1, 0], "up": [0, 0, 1], "sink": 0 } instead of
    /// "socket", in the axes of the part it stands on. If the player moved or turned a part, its "at" also has "moved": [x, y, z]
    /// and "turned": [w, x, y, z], see <see cref="DesignShift"/>.
    /// A file can come from anybody, so everything is checked. No Unity code, so it can be tested.
    /// </summary>
    public static class DesignFile
    {
        private const string StationKind = "station", ShipKind = "ship";
        // No part is larger than this, in metres, so a spot further away is a mistake or an attempt to stop the game.
        private const double FarthestSpot = 1e5;

        public static string Write(Design design)
        {
            var parts = new List<object>();
            foreach (DesignPart p in design.Parts)
            {
                var options = new Dictionary<string, object>();
                foreach (KeyValuePair<string, double> o in p.Options) options[o.Key] = o.Value;
                parts.Add(new Dictionary<string, object> { { "id", p.Id }, { "type", p.Type }, { "options", options }, { "at", WriteJoint(p.At) } });
            }
            return Json.Write(new Dictionary<string, object>
            {
                { "version", FactionFolder.DesignVersion }, { "name", design.Name }, { "kind", design.Kind == DesignKind.Ship ? ShipKind : StationKind },
                { "lastNumber", design.LastNumber }, { "parts", parts }, { "paint", design.Paint },
                { "decals", DecalFile.Write(design.Decals) }
            });
        }

        private static object WriteJoint(DesignJoint at)
        {
            if (at == null) return null;
            var joint = new Dictionary<string, object> { { "part", at.Part } };
            if (at.Spot == null) joint["socket"] = at.Socket;
            else joint["spot"] = WriteSpot(at.Spot);
            joint["own"] = at.Own;
            joint["turn"] = at.Turn;
            if (at.Shift == null) return joint;
            DesignTurn turned = at.Shift.Turn;
            joint["moved"] = WriteVector(at.Shift.Move);
            joint["turned"] = new List<object> { turned.W, turned.X, turned.Y, turned.Z };
            return joint;
        }

        private static object WriteSpot(DesignSpot spot)
        {
            return new Dictionary<string, object> { { "at", WriteVector(spot.At) }, { "out", WriteVector(spot.Out) }, { "up", WriteVector(spot.Up) }, { "sink", spot.Sink } };
        }

        private static object WriteVector(Vec3 v) { return new List<object> { v.X, v.Y, v.Z }; }

        /// <summary>Reads a design. Returns false, with a problem to show to the player, if anything in it is wrong.</summary>
        public static bool TryRead(string text, out Design design, out string problem)
        {
            design = null;
            object value;
            if (!Json.TryParse(text, out value, out problem)) return false;
            try
            {
                design = Read(value);
                return true;
            }
            catch (FormatException e)
            {
                problem = e.Message;
                return false;
            }
        }

        private static Design Read(object value)
        {
            var file = value as IDictionary<string, object>;
            if (file == null || !(Get(file, "version") is double)) throw new FormatException("This is not a design.");
            double version = (double)Get(file, "version");
            if (version > FactionFolder.DesignVersion) throw new FormatException("This design was made with a newer version of the game.");
            string kind = Get(file, "kind") as string;
            if (kind != StationKind && kind != ShipKind) throw new FormatException("This design is not a station and not a ship.");
            var list = Get(file, "parts") as IList<object>;
            if (list == null) throw new FormatException("This design has no list of parts.");
            if (list.Count > DesignSteps.MostParts) throw new FormatException("This design has more than " + DesignSteps.MostParts + " parts.");
            var parts = new List<DesignPart>();
            foreach (object item in list) parts.Add(ReadPart(item as IDictionary<string, object>));
            var design = new Design(Get(file, "name") as string ?? "", kind == ShipKind ? DesignKind.Ship : DesignKind.Station, parts, Get(file, "paint") as IDictionary<string, object>, Whole(Get(file, "lastNumber")));
            string problem = DesignSteps.ProblemWith(design);
            if (problem != null) throw new FormatException(problem);
            return design.WithDecals(DecalFile.Read(Get(file, "decals"), design));
        }

        private static DesignPart ReadPart(IDictionary<string, object> part)
        {
            if (part == null) throw new FormatException("A part of this design cannot be read.");
            string id = Get(part, "id") as string, type = Get(part, "type") as string;
            if (string.IsNullOrEmpty(id) || type == null) throw new FormatException("A part of this design has no id or no type.");
            var options = new Dictionary<string, double>();
            var given = Get(part, "options") as IDictionary<string, object>;
            if (given != null)
                foreach (KeyValuePair<string, object> o in given)
                    if (o.Value is double) options[o.Key] = (double)o.Value;
            object at = Get(part, "at");
            if (at == null) return new DesignPart(id, type, options, null);
            var joint = at as IDictionary<string, object>;
            if (joint == null) throw new FormatException("The joint of part " + id + " cannot be read.");
            return new DesignPart(id, type, options, ReadJoint(joint, id).WithShift(ReadShift(joint, id)));
        }

        private static DesignJoint ReadJoint(IDictionary<string, object> joint, string id)
        {
            string parent = Get(joint, "part") as string, own = Get(joint, "own") as string;
            int turn = Whole(Get(joint, "turn"));
            if (!joint.ContainsKey("spot")) return new DesignJoint(parent, Get(joint, "socket") as string, own, turn);
            var spot = Get(joint, "spot") as IDictionary<string, object>;
            if (spot == null) throw new FormatException("The spot of part " + id + " cannot be read.");
            Vec3 outward = ReadVector(spot, "out", id);
            if (outward.Length < 1e-6) throw new FormatException("The spot of part " + id + " looks nowhere.");
            object written = Get(spot, "sink");
            double sink = written is double ? (double)written : 0.0;
            if (!(Math.Abs(sink) <= FarthestSpot)) throw new FormatException("Part " + id + " stands too far away.");
            return new DesignJoint(parent, new DesignSpot(ReadVector(spot, "at", id), outward, ReadVector(spot, "up", id), sink), own, turn);
        }

        private static DesignShift ReadShift(IDictionary<string, object> joint, string id)
        {
            if (!joint.ContainsKey("moved") && !joint.ContainsKey("turned")) return null;
            Vec3 move = joint.ContainsKey("moved") ? ReadVector(joint, "moved", id) : Vec3.Zero;
            if (!joint.ContainsKey("turned")) return new DesignShift(move, null);
            double[] t = ReadNumbers(joint, "turned", 4, id);
            try { return new DesignShift(move, new DesignTurn(t[0], t[1], t[2], t[3])); }
            catch (ArgumentException) { throw new FormatException("The turn of part " + id + " cannot be read."); }
        }

        private static double[] ReadNumbers(IDictionary<string, object> from, string key, int count, string id)
        {
            var list = Get(from, key) as IList<object>;
            var numbers = new double[count];
            for (int i = 0; i < count; i++)
            {
                if (list == null || list.Count != count || !(list[i] is double)) throw new FormatException("The place of part " + id + " cannot be read.");
                numbers[i] = (double)list[i];
            }
            return numbers;
        }

        private static Vec3 ReadVector(IDictionary<string, object> from, string key, string id)
        {
            double[] numbers = ReadNumbers(from, key, 3, id);
            var v = new Vec3(numbers[0], numbers[1], numbers[2]);
            if (!(v.Length <= FarthestSpot)) throw new FormatException("Part " + id + " stands too far away.");
            return v;
        }

        internal static object Get(IDictionary<string, object> from, string key)
        {
            object value;
            return from.TryGetValue(key, out value) ? value : null;
        }

        private static int Whole(object value)
        {
            return value is double && Math.Abs((double)value) < 1e6 ? (int)Math.Round((double)value) : 0;
        }
    }
}
