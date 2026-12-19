using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The text of a design file:
    ///   { "version": 1, "name": "Ran Trade", "kind": "station" or "ship", "lastNumber": 2,
    ///     "parts": [ { "id": "p1", "type": "ball", "options": { "size": 200 }, "at": null },
    ///                { "id": "p2", "type": "pole", "options": {}, "at": { "part": "p1", "socket": "right", "own": "start", "turn": 0 } } ],
    ///     "paint": { } }
    /// A file can come from anybody, so everything is checked. No Unity code, so it can be tested.
    /// </summary>
    public static class DesignFile
    {
        private const string StationKind = "station", ShipKind = "ship";
        // More than this is not a design but an attempt to stop the game.
        private const int MostParts = 500;

        public static string Write(Design design)
        {
            var parts = new List<object>();
            foreach (DesignPart p in design.Parts)
            {
                var options = new Dictionary<string, object>();
                foreach (KeyValuePair<string, double> o in p.Options) options[o.Key] = o.Value;
                object at = p.At == null ? null : new Dictionary<string, object>
                {
                    { "part", p.At.Part }, { "socket", p.At.Socket }, { "own", p.At.Own }, { "turn", p.At.Turn }
                };
                parts.Add(new Dictionary<string, object> { { "id", p.Id }, { "type", p.Type }, { "options", options }, { "at", at } });
            }
            return Json.Write(new Dictionary<string, object>
            {
                { "version", FactionFolder.DesignVersion }, { "name", design.Name }, { "kind", design.Kind == DesignKind.Ship ? ShipKind : StationKind },
                { "lastNumber", design.LastNumber }, { "parts", parts }, { "paint", design.Paint }
            });
        }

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
            if (list.Count > MostParts) throw new FormatException("This design has more than " + MostParts + " parts.");
            var parts = new List<DesignPart>();
            foreach (object item in list) parts.Add(ReadPart(item as IDictionary<string, object>));
            var design = new Design(Get(file, "name") as string ?? "", kind == ShipKind ? DesignKind.Ship : DesignKind.Station, parts, Get(file, "paint") as IDictionary<string, object>, Whole(Get(file, "lastNumber")));
            string problem = DesignSteps.ProblemWith(design);
            if (problem != null) throw new FormatException(problem);
            return design;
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
            return new DesignPart(id, type, options, new DesignJoint(Get(joint, "part") as string, Get(joint, "socket") as string, Get(joint, "own") as string, Whole(Get(joint, "turn"))));
        }

        private static object Get(IDictionary<string, object> from, string key)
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
