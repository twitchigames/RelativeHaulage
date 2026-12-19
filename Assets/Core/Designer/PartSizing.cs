using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Makes a part larger or smaller in steps that feel the same at every size, so one ring can grow from small to huge.</summary>
    public static class PartSizing
    {
        private const double StepShare = 0.15;    // of the present size
        private const string LengthKey = "length";

        /// <summary>The next value up (steps above 0) or down. It stays within what the option allows.</summary>
        public static double Next(PartOption option, double value, int steps)
        {
            for (int i = 0; i < Math.Abs(steps); i++)
                value = option.Nearest(value + Math.Sign(steps) * Math.Max(option.Step, value * StepShare));
            return value;
        }

        public static bool CanGrow(PartOption option, double value) { return value < option.Max; }
        public static bool CanShrink(PartOption option, double value) { return value > option.Min; }

        /// <summary>The option that makes a part longer between its two ends, or null if it has none.</summary>
        public static PartOption LengthOf(PartType type)
        {
            foreach (PartOption option in type.Options) if (option.Key == LengthKey) return option;
            return null;
        }

        /// <summary>The two sockets at the ends of a long part, which look away from each other. False if there are no such two.</summary>
        public static bool TryGetEnds(PartShape shape, out PartSocket one, out PartSocket other)
        {
            one = other = null;
            double furthest = 0.0;
            IReadOnlyList<PartSocket> sockets = shape.Sockets;
            for (int i = 0; i < sockets.Count; i++)
                for (int j = i + 1; j < sockets.Count; j++)
                {
                    double apart = Geometry.Distance(sockets[i].At, sockets[j].At);
                    if (sockets[i].Out.Dot(sockets[j].Out) > -0.99 || apart <= furthest) continue;
                    furthest = apart;
                    one = sockets[i];
                    other = sockets[j];
                }
            return one != null;
        }
    }
}
