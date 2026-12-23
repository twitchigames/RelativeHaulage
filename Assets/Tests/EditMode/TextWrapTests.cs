using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class TextWrapTests
    {
        [Test]
        public void AShortTextIsOneLine()
        {
            Assert.That(TextWrap.Lines("  Mind the step.  ", 38), Is.EqualTo(new[] { "Mind the step." }));
            Assert.That(TextWrap.Lines(null, 38), Is.EqualTo(new[] { "" }));
        }

        [Test]
        public void ALongTextBreaksAtSpacesAndLosesNothing()
        {
            const string text = "This is Jovian Shipyard, in the Sol system, run by Federation Earth.";
            var lines = TextWrap.Lines(text, 38);
            Assert.That(lines.Count, Is.EqualTo(2));
            foreach (string line in lines) Assert.That(line.Length, Is.LessThanOrEqualTo(38));
            Assert.That(string.Join(" ", lines.ToArray()), Is.EqualTo(text));
        }

        [Test]
        public void ALineMayBeExactlyAsLongAsTheWidth()
        {
            Assert.That(TextWrap.Lines("abcd efgh", 4), Is.EqualTo(new[] { "abcd", "efgh" }));
            Assert.That(TextWrap.Lines("abcd efgh", 9), Is.EqualTo(new[] { "abcd efgh" }));
        }

        [Test]
        public void AWordLongerThanALineIsCut()
        {
            Assert.That(TextWrap.Lines("abcdefgh", 3), Is.EqualTo(new[] { "abc", "def", "gh" }));
        }

        [Test]
        public void ANewlineStartsANewLine()
        {
            Assert.That(TextWrap.Lines("one\ntwo", 38), Is.EqualTo(new[] { "one", "two" }));
        }
    }
}
