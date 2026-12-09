using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CmbTests
    {
        [Test]
        public void AtRestAtThePeak_TheReferenceIsZero()
        {
            var nu = new[] { Spectrum.CmbReferenceFrequencyHz };
            var result = new double[1];
            Spectrum.LogCmbBins(nu, 1.0, result);
            Assert.That(result[0], Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void BlueshiftBrightensTheVisibleSkyEnormously()
        {
            double visible = 5.45e14;
            var result = new double[1];
            Spectrum.LogCmbBins(new[] { visible }, 1.0, result);
            double atRest = result[0];
            Spectrum.LogCmbBins(new[] { visible }, 1000.0, result);
            Assert.That(result[0], Is.GreaterThan(atRest + 100.0));   // in natural-log units
        }

        [Test]
        public void TheSkyAtRestIsInvisibleInVisibleLight()
        {
            var result = new double[1];
            Spectrum.LogCmbBins(new[] { 5.45e14 }, 1.0, result);
            Assert.That(result[0] / System.Math.Log(10.0), Is.LessThan(-30.0));
        }

        [Test]
        public void RedshiftDimsTheMicrowaveSky()
        {
            var result = new double[1];
            Spectrum.LogCmbBins(new[] { Spectrum.CmbReferenceFrequencyHz }, 1.0, result);
            double atRest = result[0];
            Spectrum.LogCmbBins(new[] { Spectrum.CmbReferenceFrequencyHz }, 0.5, result);
            Assert.That(result[0], Is.LessThan(atRest));
        }
    }
}
