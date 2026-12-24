using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A landing pad of a station: where its middle is and which way is up from it. Both are in the galaxy's axes.</summary>
    public struct LandingPad
    {
        /// <summary>Metres from the station's middle to the pad's middle.</summary>
        public Vec3 Centre;
        /// <summary>The way up from the pad, with length 1.</summary>
        public Vec3 Up;

        public LandingPad(Vec3 centre, Vec3 up) { Centre = centre; Up = up; }
    }

    /// <summary>Gives the landing pads of a station, if its model is there. The game's station models are the source.</summary>
    public interface IPadSource
    {
        /// <summary>Fills the list with the station's pads. False if the station has no model loaded, or no pads.</summary>
        bool TryGetPads(int station, List<LandingPad> pads);
    }

    /// <summary>
    /// How strongly, how far and how fast the landing assist works. Every number is a placeholder to tune. They are in metres
    /// because the game shows stations 100 km across, so a pad is kilometres wide.
    /// </summary>
    public sealed class LandingAssistSettings
    {
        /// <summary>How far above a pad the help reaches, in metres.</summary>
        public double ColumnHeightMetres = 10000.0;
        /// <summary>The radius of the column at the pad, in metres.</summary>
        public double BaseRadiusMetres = 3000.0;
        /// <summary>How much wider the column gets for each metre of height, so it is a cone that opens upwards.</summary>
        public double FlarePerMetre = 0.5;
        /// <summary>The speed relative to the pad above which the pad gives no help, in metres per second.</summary>
        public double MaxSpeed = 200.0;
        /// <summary>The strongest pull, in g. The reaction drives give 1 g, so the player can always outpull it.</summary>
        public double MaxAccelerationG = 0.1;
        /// <summary>About how long, in seconds, the pull takes to settle a sideways error to nothing.</summary>
        public double SettleSeconds = 60.0;
    }

    /// <summary>
    /// The pull of a landing pad toward the middle of its column. It is only an assist: it pulls sideways, toward the line up from
    /// the pad's middle, and slows the sideways drift. It never touches height or the speed toward the pad, so the player still
    /// flies the landing. The station supplies it, so it costs the ship no power. It fades out at the edge of the column, at the
    /// top, and as the speed approaches the limit, so nothing jerks. No Unity code, so it can be tested.
    /// </summary>
    public static class LandingAssist
    {
        /// <summary>
        /// The pull of one pad, in metres per second squared, in the axes the arguments use. shipFromPad is where the ship is
        /// from the pad's middle, and shipVelocity is the ship's velocity relative to the pad. Strength is how much of the full
        /// pull applies, 0 to 1; it is 0 outside the column.
        /// </summary>
        public static Vec3 Pull(Vec3 shipFromPad, Vec3 padUp, Vec3 shipVelocity, LandingAssistSettings s, out double strength)
        {
            strength = 0.0;
            double upLength = padUp.Length;
            if (upLength < 1e-9 || s.ColumnHeightMetres <= 0.0 || s.BaseRadiusMetres <= 0.0 || s.MaxSpeed <= 0.0 || s.MaxAccelerationG <= 0.0)
                return Vec3.Zero;
            Vec3 up = padUp / upLength;

            double height = shipFromPad.Dot(up);
            if (height < 0.0 || height > s.ColumnHeightMetres) return Vec3.Zero;

            Vec3 sideways = shipFromPad - up * height;
            double radius = s.BaseRadiusMetres + Math.Max(0.0, s.FlarePerMetre) * height;
            double miss = sideways.Length;
            if (miss >= radius) return Vec3.Zero;

            double speed = shipVelocity.Length;
            if (speed >= s.MaxSpeed) return Vec3.Zero;

            // Each fade runs from 1 to 0, so the pull is continuous where it ends.
            double fadeEdge = Smooth(Clamp01((radius - miss) / (0.25 * radius)));
            double fadeTop = Smooth(Clamp01(1.0 - height / s.ColumnHeightMetres));
            double fadeSpeed = Smooth(Clamp01((s.MaxSpeed - speed) / (0.5 * s.MaxSpeed)));
            strength = fadeEdge * fadeTop * fadeSpeed;
            if (strength <= 0.0) return Vec3.Zero;

            // A critically damped spring on the sideways error and the sideways speed: it settles in about SettleSeconds.
            double omega = 4.0 / Math.Max(1.0, s.SettleSeconds);
            Vec3 drift = shipVelocity - up * shipVelocity.Dot(up);
            Vec3 wanted = sideways * (-omega * omega) - drift * (2.0 * omega);
            Vec3 pull = wanted * strength;

            double limit = s.MaxAccelerationG * Units.StandardGravity;
            double size = pull.Length;
            return size > limit ? pull * (limit / size) : pull;
        }

        /// <summary>
        /// The pull of the station's pads: the strongest one. shipFromStation is where the ship is from the station's middle, and
        /// shipVelocity its velocity relative to the station, in metres and metres per second in the pads' axes.
        /// </summary>
        public static Vec3 PullFromPads(IList<LandingPad> pads, Vec3 shipFromStation, Vec3 shipVelocity, LandingAssistSettings s, out double strength)
        {
            strength = 0.0;
            Vec3 best = Vec3.Zero;
            for (int i = 0; i < pads.Count; i++)
            {
                double each;
                Vec3 pull = Pull(shipFromStation - pads[i].Centre, pads[i].Up, shipVelocity, s, out each);
                if (each > strength) { strength = each; best = pull; }
            }
            return best;
        }

        private static double Clamp01(double v) { return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v); }

        // 0 at 0 and 1 at 1, flat at both ends.
        private static double Smooth(double t) { return t * t * (3.0 - 2.0 * t); }
    }
}
