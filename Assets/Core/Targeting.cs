namespace RelativisticTrader.Core
{
    /// <summary>
    /// How the ship stands relative to a targeted star, measured in the galaxy frame.
    /// Pure maths with no Unity code, so it can be tested.
    /// </summary>
    public static class Targeting
    {
        /// <summary>
        /// Distance in light-years from the ship to where the star is now, that is, at the ship's current galaxy time.
        /// This is not the distance the light has travelled, which is what the star's apparent position shows.
        /// </summary>
        public static double Distance(ShipState ship, Star star)
        {
            return ship.VectorTo(star.Position, star.Velocity, ship.Time).Length;
        }

        /// <summary>The four-velocity (gamma, gamma v) of something moving at a given velocity in the galaxy frame.</summary>
        public static Vec4 FourVelocity(Vec3 velocity)
        {
            double g = 1.0 / System.Math.Sqrt(1.0 - velocity.SqrLength);
            return new Vec4(g, velocity * g);
        }

        /// <summary>
        /// The velocity of something moving at v, as measured in a frame that moves at u (both in the galaxy frame, as
        /// fractions of c). It uses the full relativistic formula, so the result is always below 1 in magnitude.
        /// </summary>
        public static Vec3 RelativeVelocity(Vec3 v, Vec3 u)
        {
            double uu = u.SqrLength;
            if (uu <= 0.0) return v;

            double gu = 1.0 / System.Math.Sqrt(1.0 - uu);
            double gv = 1.0 / System.Math.Sqrt(1.0 - v.SqrLength);
            Vec3 uhat = u / System.Math.Sqrt(uu);
            Vec3 four = v * gv;                                    // spatial part of v's four-velocity
            double t = gu * (gv - u.Dot(four));
            Vec3 space = four - u * (gu * gv) + uhat * ((gu - 1.0) * four.Dot(uhat));
            return space / t;
        }

        /// <summary>
        /// How fast the ship and a reference frame are moving apart, as a fraction of c, measured in the ship's own frame.
        /// The reference is given by its four-velocity in the galaxy frame; (1, 0, 0, 0) is the galaxy itself.
        /// Well behaved at tiny speeds, unlike working it out from the gamma factor.
        /// </summary>
        public static double RelativeSpeed(ShipState ship, Vec4 referenceFourVelocity)
        {
            Vec4 r = ship.ToShipFrame(referenceFourVelocity);
            return r.Space.Length / r.T;
        }

        /// <summary>
        /// The rapidity between the ship and a reference frame, taken from gamma times beta, the space part of the reference's
        /// four-velocity in the ship's frame. Use this, not the speed, wherever the rapidity sizes a burn: at a gamma of a few
        /// hundred or more the speed is 1 minus something tiny, and a rounding error in the ship's matrix far below anything
        /// visible turns into a large error in the rapidity (a 150 light-year braking run then ended 0.008 ly late).
        /// </summary>
        public static double RelativeRapidity(ShipState ship, Vec4 referenceFourVelocity)
        {
            return Transfer.RapidityFromGammaBeta(ship.ToShipFrame(referenceFourVelocity).Space.Length);
        }

        /// <summary>
        /// The direction, in the ship's own axes, of the straight line from the ship to where the star is now in the
        /// galaxy frame. This is the true line to the target, not the aberrated direction in which its light arrives.
        /// Returns false when the ship is on top of the star.
        /// </summary>
        public static bool DirectionInShip(ShipState ship, Star star, out Vec3 direction)
        {
            Vec3 d = ship.VectorTo(star.Position, star.Velocity, ship.Time);
            Vec3 s = ship.ToShipFrame(new Vec4(0.0, d)).Space;
            double len = s.Length;
            if (len <= 0.0) { direction = Vec3.Zero; return false; }
            direction = s / len;
            return true;
        }

        /// <summary>
        /// The star's motion as the ship sees it, as fractions of c. total is the full relative speed (the same as
        /// RelativeSpeed against the star's four-velocity). closing is the part of it along the true line to the star, positive
        /// when approaching and negative when receding. sideways is the part across that line. closing squared plus sideways
        /// squared is total squared. Zero closing with a non-zero sideways means the ship is passing the star, not stopped.
        /// </summary>
        public static void RelativeMotion(ShipState ship, Star star, out double total, out double closing, out double sideways)
        {
            Vec4 r = ship.ToShipFrame(FourVelocity(star.Velocity));
            Vec3 v = r.Space / r.T;   // the star's velocity in the ship's frame
            total = v.Length;
            Vec3 dir;
            if (!DirectionInShip(ship, star, out dir))
            {
                closing = 0.0;
                sideways = total;
                return;
            }
            closing = -v.Dot(dir);
            // The part of v across the line, taken as a vector. The square root of total squared minus closing squared is the same
            // number on paper, but at a high gamma both are almost 1 and it jitters from one frame to the next.
            sideways = (v + dir * closing).Length;
        }
    }
}
