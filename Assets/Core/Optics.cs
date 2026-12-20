using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What the ship sees of a star: where it appears in the sky and how its light is shifted.
    /// Pure physics with no Unity code, so it can be tested.
    /// </summary>
    public static class Optics
    {
        /// <summary>
        /// Stars closer than this (in light-years, about 9.5 metres) are skipped to avoid dividing by zero.
        /// It is far smaller than any star's radius, so a ship can fly right up to a star's surface, and small enough
        /// that a ship can fly about inside a station.
        /// </summary>
        public const double MinDistance = 1e-15;

        /// <summary>The Sun's radius in light-years (695,700 km).</summary>
        public const double SolarRadiusLy = 7.353554802309249e-8;

        /// <summary>No star is given a radius below this fraction of the Sun's, so dim red dwarfs do not shrink to nothing.</summary>
        public const double MinStellarRadiusSolar = 0.08;

        /// <summary>Effective temperature in kelvin from a B-V colour index (Ballesteros' formula).</summary>
        public static double EffectiveTemperature(double colourIndex)
        {
            double c = Math.Max(-0.4, Math.Min(2.0, colourIndex));
            return 4600.0 * (1.0 / (0.92 * c + 1.7) + 1.0 / (0.92 * c + 0.62));
        }

        /// <summary>
        /// How much brighter (or fainter) a star looks in visible light because the ship is moving, as a flux ratio
        /// against how it would look to a ship at rest. Above 1 is brighter.
        ///
        /// Treats the star as a blackbody. A Doppler shift keeps a blackbody a blackbody, only at temperature D times T,
        /// and the surface brightness at a given frequency becomes B(D T). The star's apparent solid angle shrinks by D squared.
        /// So the flux in a fixed visual band changes by [B(D T) / B(T)] / D^2, where B is the Planck function at 550 nm.
        /// In the red-giant limit (hot star, long wavelength) this is 1/D, in the Wien limit (cool star) it grows
        /// exponentially with D, which is why cool stars flare up ahead and vanish behind.
        /// </summary>
        public static double ObservedFluxFactor(double dopplerFactor, double temperatureK)
        {
            double d = Math.Max(1e-6, Math.Min(1e6, dopplerFactor));
            double t = Math.Max(500.0, temperatureK);

            double a = VisualBandConstantKelvin / t;   // h nu / (k T) at the rest temperature
            double b = a / d;                          // and at the shifted temperature D T
            // (e^a - 1) / (e^b - 1), written so that large exponents cannot overflow.
            double planckRatio = Math.Exp(a - b) * (1.0 - Math.Exp(-a)) / (1.0 - Math.Exp(-b));
            return planckRatio / (d * d);
        }

        /// <summary>h c / (k lambda) for lambda = 550 nm, in kelvin (c2 = 14387.77 micron kelvin).</summary>
        private const double VisualBandConstantKelvin = 14387.77 / 0.55;

        /// <summary>
        /// How far from a star's centre to stop so as to be a given clearance outside its surface, in light-years.
        /// The surface radius is the rough one from <see cref="StellarRadius"/>, so a giant is stood off by its whole size and
        /// a small star by little more than the clearance.
        /// </summary>
        public static double StandoffFromSurface(double absoluteMagnitude, double colourIndex, double clearanceLy)
        {
            return StellarRadius(absoluteMagnitude, colourIndex) + clearanceLy;
        }

        /// <summary>
        /// A rough radius in light-years, from absolute magnitude and colour (L = 4 pi R^2 sigma T^4).
        /// Good to a few tens of percent for Sun-like stars. It is cruder for red dwarfs, giants and white dwarfs,
        /// because it ignores bolometric corrections, so it is only meant for drawing how big a star looks.
        /// </summary>
        public static double StellarRadius(double absoluteMagnitude, double colourIndex)
        {
            double luminosity = Math.Pow(10.0, -0.4 * (absoluteMagnitude - 4.83));   // in solar units
            double ratio = 5772.0 / EffectiveTemperature(colourIndex);
            double radiusSolar = Math.Sqrt(luminosity) * ratio * ratio;
            return Math.Max(radiusSolar, MinStellarRadiusSolar) * SolarRadiusLy;
        }

        /// <summary>
        /// Work out how a star looks to the ship right now.
        /// The star is placed where it was when the light now arriving left it (the retarded position),
        /// the light is treated as a photon 4-vector, and that photon is carried into the ship's own frame.
        /// That one step produces aberration and the Doppler shift together.
        /// </summary>
        /// <param name="direction">Unit vector toward the star, in the ship's own axes.</param>
        /// <param name="dopplerFactor">Received frequency over emitted frequency in the galaxy frame. Above 1 is blueshift.</param>
        /// <param name="distance">Distance the light travelled, in light-years.</param>
        /// <returns>False if the star is too close to the ship to give a direction.</returns>
        public static bool TryApparentView(ShipState ship, Star star,
                                           out Vec3 direction, out double dopplerFactor, out double distance)
        {
            double emissionTime = double.NaN;
            return TryApparentView(ship, star, ref emissionTime, out direction, out dopplerFactor, out distance);
        }

        /// <summary>
        /// The same, but the solve for the emission time starts from <paramref name="emissionTime"/>, and the answer is left in it.
        /// Keep the value per star from one frame to the next: it is only a little out by then, so the solve needs one or two
        /// steps instead of four or five. Start with NaN, or any value that is not a time before now, to solve from scratch.
        /// The result is the same either way, to about 1e-12 years.
        /// </summary>
        public static bool TryApparentView(ShipState ship, Star star, ref double emissionTime,
                                           out Vec3 direction, out double dopplerFactor, out double distance)
        {
            direction = Vec3.Zero;
            dopplerFactor = 1.0;
            distance = 0.0;

            double t = ship.Time;

            // Solve te = t - |p - S(te)| for the emission time by iteration (converges fast: stars are slow).
            double te = (emissionTime <= t && emissionTime > t - 1.0e9) ? emissionTime : t;   // false for NaN too
            Vec3 fromShip = ship.VectorTo(star.Position, star.Velocity, te);   // from the ship to the star, kept fine for close work
            double dist = fromShip.Length;
            for (int i = 0; i < 30; i++)
            {
                double next = t - dist;
                if (Math.Abs(next - te) < 1e-12) break;
                te = next;
                fromShip = ship.VectorTo(star.Position, star.Velocity, te);
                dist = fromShip.Length;
            }
            emissionTime = te;

            if (dist < MinDistance) return false;

            // The photon travels from the star to the ship, in the galaxy frame, with c = 1.
            Vec3 toShip = fromShip / -dist;
            Vec4 photonInShip = ship.ToShipFrame(new Vec4(1.0, toShip));

            Vec3 k = photonInShip.Space;
            double len = k.Length;
            if (len <= 0.0) return false;

            direction = k * (-1.0 / len);     // we look back along the photon's path
            dopplerFactor = photonInShip.T;   // the photon started with energy 1 in the galaxy frame
            distance = dist;
            return true;
        }
    }
}
