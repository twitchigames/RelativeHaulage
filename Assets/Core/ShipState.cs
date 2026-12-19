using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The ship, stored as a Lorentz frame and stepped in the ship's own proper time.
    ///
    /// Conventions
    ///   Units: c = 1, light-years, years (see <see cref="Units"/>).
    ///   Metric signature (+, -, -, -).
    ///   The galaxy frame is the one shared inertial frame in which every star moves in a straight line.
    ///
    /// State
    ///   Time, Position: the ship's current event in the galaxy frame (coordinate time and place).
    ///   ProperTime:     time elapsed on the ship's own clock.
    ///   Lambda (4x4):   maps ship-frame coordinates to galaxy-frame coordinates.
    ///                   Column 0 is the 4-velocity (gamma, gamma*beta).
    ///                   Columns 1..3 are the ship's x, y, z axes as seen from the galaxy frame.
    ///
    /// Each step is: rotate half, thrust, rotate half.
    ///   Rotation happens in the ship's own frame and changes the nose but never the velocity.
    ///   Thrust is a boost in the ship's frame with constant proper acceleration, which is exact for
    ///   that step (hyperbolic motion), so there is no integration error from the thrust itself.
    ///   Because the axes ride along inside Lambda, Thomas-Wigner rotation comes out of the maths by itself.
    /// </summary>
    public sealed class ShipState
    {
        /// <summary>How many steps pass between automatic re-orthonormalisations.</summary>
        public const int CleanupInterval = 256;

        private double[,] _lambda = new double[4, 4];
        private double[,] _scratch = new double[4, 4];
        private readonly double[,] _operator = new double[4, 4];
        private int _stepsSinceCleanup;

        /// <summary>Coordinate (galaxy) time of the ship's current event, in years.</summary>
        public double Time { get; private set; }

        /// <summary>
        /// Position of the ship in the galaxy frame, in light-years, to the nearest double. Far from Sol that is coarse: at 11 ly
        /// a double steps by about 20 metres. The true position is this plus <see cref="PositionResidual"/>, so for anything
        /// measured against something nearby use <see cref="VectorTo(Vec3)"/> and not a subtraction of two positions.
        /// </summary>
        public Vec3 Position { get; private set; }

        /// <summary>
        /// What <see cref="Position"/> has rounded away. The ship's true position is the sum of the two, which is as if
        /// the origin were carried along with the ship: small steps are kept however far the ship is from Sol.
        /// </summary>
        public Vec3 PositionResidual { get; private set; }

        /// <summary>The straight line from the ship to a fixed point, to a precision that does not depend on how far out the ship is.</summary>
        public Vec3 VectorTo(Vec3 point)
        {
            return (point - Position) - PositionResidual;
        }

        /// <summary>
        /// The straight line from the ship to a body that moves in a straight line, where it is at the given time: its
        /// position at time zero plus its velocity times the time. The two parts are kept apart until the end for the same reason.
        /// </summary>
        public Vec3 VectorTo(Vec3 positionAtZero, Vec3 velocity, double time)
        {
            return ((positionAtZero - Position) + velocity * time) - PositionResidual;
        }

        private static void Accumulate(double hi, double lo, double add, out double newHi, out double newLo)
        {
            double s = hi + add;
            double b = s - hi;
            double err = (hi - (s - b)) + (add - b);   // exactly what the addition lost
            double low = lo + err;
            double t = s + low;
            newLo = low - (t - s);
            newHi = t;
        }

        /// <summary>Time elapsed on the ship's own clock, in years.</summary>
        public double ProperTime { get; private set; }

        public ShipState() : this(Vec3.Zero, 0.0, Vec3.Zero) { }

        public ShipState(Vec3 position, double time) : this(position, time, Vec3.Zero) { }

        /// <summary>
        /// Start at the given event with the given velocity (a fraction of c, magnitude below 1).
        /// The ship's axes start as the pure boost of the galaxy axes.
        /// </summary>
        public ShipState(Vec3 position, double time, Vec3 velocity)
        {
            double beta2 = velocity.SqrLength;
            if (beta2 >= 1.0)
                throw new ArgumentException("Speed must be below the speed of light (|velocity| < 1).", "velocity");

            Position = position;
            Time = time;

            double gamma = 1.0 / Math.Sqrt(1.0 - beta2);
            double k = gamma * gamma / (1.0 + gamma);
            double[] b = { velocity.X, velocity.Y, velocity.Z };

            _lambda[0, 0] = gamma;
            for (int i = 0; i < 3; i++)
            {
                _lambda[0, i + 1] = gamma * b[i];
                _lambda[i + 1, 0] = gamma * b[i];
                for (int j = 0; j < 3; j++)
                    _lambda[i + 1, j + 1] = (i == j ? 1.0 : 0.0) + k * b[i] * b[j];
            }
        }

        // ------------------------------------------------------------------
        // Read-outs
        // ------------------------------------------------------------------

        public double Gamma { get { return _lambda[0, 0]; } }

        /// <summary>Velocity in the galaxy frame as a fraction of c.</summary>
        public Vec3 Velocity
        {
            get
            {
                double g = _lambda[0, 0];
                return new Vec3(_lambda[1, 0] / g, _lambda[2, 0] / g, _lambda[3, 0] / g);
            }
        }

        public double Speed { get { return Velocity.Length; } }

        /// <summary>Rapidity of the ship in the galaxy frame (asinh of gamma*beta).</summary>
        public double Rapidity
        {
            get
            {
                double ux = _lambda[1, 0], uy = _lambda[2, 0], uz = _lambda[3, 0];
                return Asinh(Math.Sqrt(ux * ux + uy * uy + uz * uz));
            }
        }

        /// <summary>The ship's 4-velocity (gamma, gamma*beta).</summary>
        public Vec4 FourVelocity { get { return Column(0); } }

        /// <summary>One of the ship's axes (0 = x, 1 = y, 2 = z) as a 4-vector in the galaxy frame.</summary>
        public Vec4 Axis(int index)
        {
            if (index < 0 || index > 2) throw new ArgumentOutOfRangeException("index");
            return Column(index + 1);
        }

        /// <summary>Convert a 4-vector given in ship coordinates to galaxy coordinates.</summary>
        public Vec4 ToGalaxyFrame(Vec4 v)
        {
            double[,] l = _lambda;
            return new Vec4(
                l[0, 0] * v.T + l[0, 1] * v.X + l[0, 2] * v.Y + l[0, 3] * v.Z,
                l[1, 0] * v.T + l[1, 1] * v.X + l[1, 2] * v.Y + l[1, 3] * v.Z,
                l[2, 0] * v.T + l[2, 1] * v.X + l[2, 2] * v.Y + l[2, 3] * v.Z,
                l[3, 0] * v.T + l[3, 1] * v.X + l[3, 2] * v.Y + l[3, 3] * v.Z);
        }

        /// <summary>
        /// Convert a 4-vector given in galaxy coordinates to ship coordinates.
        /// The inverse of a Lorentz matrix is eta * Lambda^T * eta, so no matrix inversion is needed.
        /// This is what the star shader will use to turn a photon's direction into what the ship sees.
        /// </summary>
        public Vec4 ToShipFrame(Vec4 v)
        {
            double[,] l = _lambda;
            double w0 = v.T, w1 = -v.X, w2 = -v.Y, w3 = -v.Z;
            double y0 = l[0, 0] * w0 + l[1, 0] * w1 + l[2, 0] * w2 + l[3, 0] * w3;
            double y1 = l[0, 1] * w0 + l[1, 1] * w1 + l[2, 1] * w2 + l[3, 1] * w3;
            double y2 = l[0, 2] * w0 + l[1, 2] * w1 + l[2, 2] * w2 + l[3, 2] * w3;
            double y3 = l[0, 3] * w0 + l[1, 3] * w1 + l[2, 3] * w2 + l[3, 3] * w3;
            return new Vec4(y0, -y1, -y2, -y3);
        }

        // ------------------------------------------------------------------
        // Stepping
        // ------------------------------------------------------------------

        /// <summary>
        /// Turn a ship that is at rest so its nose (forward is -z in the ship's axes) points along a direction in the galaxy frame,
        /// by the shortest turn. The turn is about an axis at right angles to both, so the roll is not otherwise changed.
        /// Meant for setting up a start: a moving ship's axes mix space and time, so it is refused.
        /// </summary>
        public void FaceAtRest(Vec3 direction)
        {
            if (Speed > 1e-9) throw new InvalidOperationException("The ship must be at rest to be turned to face a direction.");
            Vec3 d = direction.Normalized();
            if (d.SqrLength == 0.0) return;

            // The direction in the ship's own axes. At rest each axis is a plain space vector.
            Vec4 ax = Axis(0), ay = Axis(1), az = Axis(2);
            double dx = d.X * ax.X + d.Y * ax.Y + d.Z * ax.Z;
            double dy = d.X * ay.X + d.Y * ay.Y + d.Z * ay.Z;
            double dz = d.X * az.X + d.Y * az.Y + d.Z * az.Z;

            // The nose is (0, 0, -1). Its dot product with the direction is -dz and its cross product is (dy, -dx, 0).
            double dot = -dz;
            double sine = Math.Sqrt(dx * dx + dy * dy);
            if (sine < 1e-12)
            {
                if (dot > 0.0) return;                              // already facing it
                RotateBody(new Vec3(0.0, 1.0, 0.0), Math.PI);       // facing directly away: half a turn about the up axis
                return;
            }
            RotateBody(new Vec3(dy / sine, -dx / sine, 0.0), Math.Atan2(sine, dot));
        }

        /// <summary>
        /// Advance by dTau of ship proper time.
        /// </summary>
        /// <param name="properAcceleration">Thrust in the ship's own axes, in ly/yr^2 (see Units.OneG). Held constant for the step.</param>
        /// <param name="angularVelocity">Rotation rate about the ship's own axes, in radians per year of proper time.</param>
        /// <param name="dTau">Proper-time step in years. Must not be negative.</param>
        public void Step(Vec3 properAcceleration, Vec3 angularVelocity, double dTau)
        {
            if (dTau < 0.0)
                throw new ArgumentOutOfRangeException("dTau", "The proper-time step must not be negative.");
            if (dTau == 0.0) return;

            RotateBody(angularVelocity, 0.5 * dTau);
            ApplyThrust(properAcceleration, dTau);
            RotateBody(angularVelocity, 0.5 * dTau);

            ProperTime += dTau;

            if (++_stepsSinceCleanup >= CleanupInterval)
                Reorthonormalise();
        }

        /// <summary>Coast (no thrust, no rotation) for dTau of proper time.</summary>
        public void Coast(double dTau)
        {
            Step(Vec3.Zero, Vec3.Zero, dTau);
        }

        /// <summary>
        /// Remove floating-point drift so Lambda is a proper Lorentz transformation again.
        /// Gram-Schmidt in the Minkowski metric, keeping the 4-velocity (column 0) as the anchor.
        /// Called automatically every <see cref="CleanupInterval"/> steps.
        /// </summary>
        public void Reorthonormalise()
        {
            double[][] c = new double[4][];
            for (int j = 0; j < 4; j++)
            {
                c[j] = new double[4];
                for (int r = 0; r < 4; r++) c[j][r] = _lambda[r, j];
            }

            Scale(c[0], 1.0 / Math.Sqrt(Mink(c[0], c[0])));

            for (int i = 1; i < 4; i++)
            {
                Axpy(c[i], -Mink(c[i], c[0]), c[0]);
                for (int j = 1; j < i; j++)
                    Axpy(c[i], Mink(c[i], c[j]), c[j]);
                Scale(c[i], 1.0 / Math.Sqrt(-Mink(c[i], c[i])));
            }

            for (int j = 0; j < 4; j++)
                for (int r = 0; r < 4; r++)
                    _lambda[r, j] = c[j][r];

            _stepsSinceCleanup = 0;
        }

        /// <summary>
        /// How far Lambda is from being a Lorentz transformation: the largest entry of
        /// Lambda^T * eta * Lambda - eta. Zero for a perfect transformation. Useful in tests and debug displays.
        /// </summary>
        public double LorentzError()
        {
            double max = 0.0;
            for (int a = 0; a < 4; a++)
            {
                for (int b = 0; b < 4; b++)
                {
                    double s = 0.0;
                    for (int k = 0; k < 4; k++)
                        s += Eta(k) * _lambda[k, a] * _lambda[k, b];
                    double expected = (a == b) ? Eta(a) : 0.0;
                    max = Math.Max(max, Math.Abs(s - expected));
                }
            }
            return max;
        }

        /// <summary>An independent copy, for predictions ("where would I be if I braked now?").</summary>
        public ShipState Clone()
        {
            ShipState c = new ShipState();
            Array.Copy(_lambda, c._lambda, 16);
            c.Time = Time;
            c.Position = Position;
            c.PositionResidual = PositionResidual;
            c.ProperTime = ProperTime;
            c._stepsSinceCleanup = _stepsSinceCleanup;
            return c;
        }

        // ------------------------------------------------------------------
        // Internals
        // ------------------------------------------------------------------

        private Vec4 Column(int c)
        {
            return new Vec4(_lambda[0, c], _lambda[1, c], _lambda[2, c], _lambda[3, c]);
        }

        /// <summary>Rotate the ship's axes about its own axes. Velocity is untouched.</summary>
        private void RotateBody(Vec3 w, double dt)
        {
            double mag = w.Length;
            if (mag == 0.0) return;

            double theta = mag * dt;
            double nx = w.X / mag, ny = w.Y / mag, nz = w.Z / mag;
            double c = Math.Cos(theta), s = Math.Sin(theta), omc = 1.0 - c;

            Array.Clear(_operator, 0, 16);
            _operator[0, 0] = 1.0;

            // Rodrigues rotation matrix in the spatial block.
            _operator[1, 1] = c + omc * nx * nx;
            _operator[1, 2] = omc * nx * ny - s * nz;
            _operator[1, 3] = omc * nx * nz + s * ny;
            _operator[2, 1] = omc * ny * nx + s * nz;
            _operator[2, 2] = c + omc * ny * ny;
            _operator[2, 3] = omc * ny * nz - s * nx;
            _operator[3, 1] = omc * nz * nx - s * ny;
            _operator[3, 2] = omc * nz * ny + s * nx;
            _operator[3, 3] = c + omc * nz * nz;

            ApplyOperator();
        }

        /// <summary>
        /// Constant proper acceleration for dTau: advance the ship's event with the exact
        /// hyperbolic-motion displacement, then boost the frame by rapidity |a| * dTau.
        /// </summary>
        private void ApplyThrust(Vec3 a, double dTau)
        {
            double mag = a.Length;

            // Displacement of the ship in its own frame at the start of the step.
            double dt, dx = 0.0, dy = 0.0, dz = 0.0;
            double nx = 0.0, ny = 0.0, nz = 0.0, phi = 0.0;

            if (mag == 0.0)
            {
                dt = dTau;
            }
            else
            {
                nx = a.X / mag; ny = a.Y / mag; nz = a.Z / mag;
                phi = mag * dTau;
                dt = dTau * SinhOverX(phi);              // sinh(phi) / |a|
                double ds = dTau * CoshMinusOneOverX(phi); // (cosh(phi) - 1) / |a|
                dx = nx * ds; dy = ny * ds; dz = nz * ds;
            }

            // Carry that displacement into the galaxy frame.
            double[,] l = _lambda;
            double gt = l[0, 0] * dt + l[0, 1] * dx + l[0, 2] * dy + l[0, 3] * dz;
            double gx = l[1, 0] * dt + l[1, 1] * dx + l[1, 2] * dy + l[1, 3] * dz;
            double gy = l[2, 0] * dt + l[2, 1] * dx + l[2, 2] * dy + l[2, 3] * dz;
            double gz = l[3, 0] * dt + l[3, 1] * dx + l[3, 2] * dy + l[3, 3] * dz;

            Time += gt;
            double hx, hy, hz, lx, ly, lz;
            Accumulate(Position.X, PositionResidual.X, gx, out hx, out lx);
            Accumulate(Position.Y, PositionResidual.Y, gy, out hy, out ly);
            Accumulate(Position.Z, PositionResidual.Z, gz, out hz, out lz);
            Position = new Vec3(hx, hy, hz);
            PositionResidual = new Vec3(lx, ly, lz);

            if (mag == 0.0) return;

            // Boost the frame: pure boost along n by rapidity phi, in the ship's own frame.
            double ch = Math.Cosh(phi), sh = Math.Sinh(phi);
            double[] n = { nx, ny, nz };

            Array.Clear(_operator, 0, 16);
            _operator[0, 0] = ch;
            for (int i = 0; i < 3; i++)
            {
                _operator[0, i + 1] = sh * n[i];
                _operator[i + 1, 0] = sh * n[i];
                for (int j = 0; j < 3; j++)
                    _operator[i + 1, j + 1] = (i == j ? 1.0 : 0.0) + (ch - 1.0) * n[i] * n[j];
            }

            ApplyOperator();
        }

        /// <summary>Lambda = Lambda * operator (the operator acts in the ship's own frame).</summary>
        private void ApplyOperator()
        {
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    double s = 0.0;
                    for (int k = 0; k < 4; k++) s += _lambda[r, k] * _operator[k, c];
                    _scratch[r, c] = s;
                }
            }
            double[,] t = _lambda;
            _lambda = _scratch;
            _scratch = t;
        }

        private static double Eta(int k) { return k == 0 ? 1.0 : -1.0; }

        private static double Mink(double[] a, double[] b)
        {
            return a[0] * b[0] - a[1] * b[1] - a[2] * b[2] - a[3] * b[3];
        }

        private static void Scale(double[] v, double s)
        {
            for (int i = 0; i < 4; i++) v[i] *= s;
        }

        /// <summary>y += s * x</summary>
        private static void Axpy(double[] y, double s, double[] x)
        {
            for (int i = 0; i < 4; i++) y[i] += s * x[i];
        }

        /// <summary>sinh(x) / x, safe at zero.</summary>
        private static double SinhOverX(double x)
        {
            if (Math.Abs(x) < 1e-8) return 1.0 + x * x / 6.0;
            return Math.Sinh(x) / x;
        }

        /// <summary>(cosh(x) - 1) / x, safe at zero and without cancellation for small x.</summary>
        private static double CoshMinusOneOverX(double x)
        {
            if (Math.Abs(x) < 1e-8) return 0.5 * x;
            double h = Math.Sinh(0.5 * x);
            return 2.0 * h * h / x;
        }

        /// <summary>asinh for x >= 0, accurate for small x.</summary>
        private static double Asinh(double x)
        {
            if (x < 1e-5) return x - x * x * x / 6.0;
            return Math.Log(x + Math.Sqrt(x * x + 1.0));
        }
    }
}
