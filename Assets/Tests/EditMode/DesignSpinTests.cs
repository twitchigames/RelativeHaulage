using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DesignSpinTests
    {
        private static DesignSpin SpinOf(string type, double size)
        {
            var design = DesignSteps.Add(new Design("Test", DesignKind.Station), type, new Dictionary<string, double> { { "size", size } }, null);
            return DesignSpin.Of(DesignSteps.Build(design, 2).Single());
        }

        [Test]
        public void ALargeWheelTurnsAboutOnceAMinute()
        {
            // A radius of 894 m gives Earth gravity at one turn a minute, the known figure for space habitats.
            Assert.AreEqual(1.0, DesignSpin.SpeedFor(894.0) * 60.0 / (2.0 * Math.PI), 0.01);
        }

        [Test]
        public void OnlyTheLivingPartsSpin()
        {
            Assert.IsNotNull(SpinOf("ring", 360));
            Assert.IsNotNull(SpinOf("drum", 180));
            Assert.IsNull(SpinOf("ball", 200));
        }

        [Test]
        public void ALargerRingTurnsSlower() { Assert.Less(SpinOf("ring", 1200).RadiansPerSecond, SpinOf("ring", 360).RadiansPerSecond); }

        [Test]
        public void ARingTurnsRoundItsUprightAxis() { Assert.AreEqual(1.0, SpinOf("ring", 360).Axis.Y, 1e-9); }
    }
}
