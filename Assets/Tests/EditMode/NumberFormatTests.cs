using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class NumberFormatTests
    {
        [Test]
        public void SixFiguresArePlainWithSeparators()
        {
            Assert.That(NumberFormat.Plain(123456.0, 3), Is.EqualTo("123,456"));
            Assert.That(NumberFormat.Plain(10090.0, 4), Is.EqualTo("10,090"));
            Assert.That(NumberFormat.Plain(999999.0, 3), Is.EqualTo("999,999"));
        }

        [Test]
        public void AMillionAndOverUsesScientificNotation()
        {
            Assert.That(NumberFormat.Plain(1.0e6, 3), Does.Contain("E+"));
            Assert.That(NumberFormat.Plain(2.5e9, 3), Does.Contain("E+"));
        }

        [Test]
        public void SmallerNumbersKeepTheirSignificantFiguresAndDropTrailingZeros()
        {
            Assert.That(NumberFormat.Plain(1234.5678, 5), Is.EqualTo("1,234.6"));
            Assert.That(NumberFormat.Plain(12.345, 3), Is.EqualTo("12.3"));
            Assert.That(NumberFormat.Plain(1.5, 3), Is.EqualTo("1.5"));
            Assert.That(NumberFormat.Plain(2.0, 3), Is.EqualTo("2"));
            Assert.That(NumberFormat.Plain(0.00123, 3), Is.EqualTo("0.00123"));
        }

        [Test]
        public void ZeroNegativesAndOddValues()
        {
            Assert.That(NumberFormat.Plain(0.0, 3), Is.EqualTo("0"));
            Assert.That(NumberFormat.Plain(-1234.0, 3), Is.EqualTo("-1,234"));
            Assert.That(NumberFormat.Plain(double.NaN, 3), Is.EqualTo("NaN"));
        }

        [Test]
        public void TheCasesThatShowedAnExponentBefore()
        {
            Assert.That(NumberFormat.Plain(1230.0, 3), Is.EqualTo("1,230"));          // days: was 1.23E+03
            Assert.That(NumberFormat.Plain(2110.0, 3), Is.EqualTo("2,110"));          // luminosity: was 2.11E+03
            Assert.That(NumberFormat.Plain(10090.2, 4), Is.EqualTo("10,090"));        // gamma: was 1.009E+04
        }
    }
}
