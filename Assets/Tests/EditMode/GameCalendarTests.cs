using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class GameCalendarTests
    {
        private const long Day = 86400;

        private static void AssertDate(CalendarDate d, long year, int month, int day, int h, int m, int s)
        {
            Assert.That(d.Year, Is.EqualTo(year));
            Assert.That(d.Month, Is.EqualTo(month));
            Assert.That(d.Day, Is.EqualTo(day));
            Assert.That(d.Hour, Is.EqualTo(h));
            Assert.That(d.Minute, Is.EqualTo(m));
            Assert.That(d.Second, Is.EqualTo(s));
        }

        [Test]
        public void TheYearHasThirteenMonthsOfFourSevenDayWeeks()
        {
            Assert.That(GameCalendar.DaysPerMonth, Is.EqualTo(28));
            Assert.That(GameCalendar.RegularDaysPerYear, Is.EqualTo(364));
        }

        [Test]
        public void TheEpochIsTheYearDay()
        {
            CalendarDate d = GameCalendar.FromSeconds(0, 2000);
            AssertDate(d, 2000, 0, 0, 0, 0, 0);
            Assert.That(d.IsYearDay, Is.True);
            Assert.That(d.Weekday, Is.EqualTo(0));
        }

        [Test]
        public void TheMonthsStartAfterTheYearDay()
        {
            AssertDate(GameCalendar.FromSeconds(1 * Day, 2000), 2000, 1, 1, 0, 0, 0);
            AssertDate(GameCalendar.FromSeconds(28 * Day, 2000), 2000, 1, 28, 0, 0, 0);
            AssertDate(GameCalendar.FromSeconds(28 * Day + 86399, 2000), 2000, 1, 28, 23, 59, 59);
            AssertDate(GameCalendar.FromSeconds(29 * Day, 2000), 2000, 2, 1, 0, 0, 0);
        }

        [Test]
        public void TheYearEndsOnTheLastDayOfTheThirteenthMonth()
        {
            AssertDate(GameCalendar.FromSeconds(364 * Day, 2000), 2000, 13, 28, 0, 0, 0);
            AssertDate(GameCalendar.FromSeconds(365 * Day, 2000), 2001, 0, 0, 0, 0, 0);
        }

        [Test]
        public void EveryFourthYearHasALeapDayAfterTheYearDay()
        {
            long startOfFourthYear = 365 * 3;
            AssertDate(GameCalendar.FromSeconds(startOfFourthYear * Day, 2000), 2003, 0, 0, 0, 0, 0);             // Year Day
            CalendarDate leap = GameCalendar.FromSeconds((startOfFourthYear + 1) * Day, 2000);
            AssertDate(leap, 2003, 0, 1, 0, 0, 0);                                                              // Leap Day
            Assert.That(leap.IsLeapDay, Is.True);
            AssertDate(GameCalendar.FromSeconds((startOfFourthYear + 2) * Day, 2000), 2003, 1, 1, 0, 0, 0);     // first day of month 1
            AssertDate(GameCalendar.FromSeconds((startOfFourthYear + 365) * Day, 2000), 2003, 13, 28, 0, 0, 0); // last day of the year
            AssertDate(GameCalendar.FromSeconds(1461 * Day, 2000), 2004, 0, 0, 0, 0, 0);
        }

        [Test]
        public void TheAverageYearMatchesTheGamesYear()
        {
            // 400 game years are exactly 100 four-year cycles.
            AssertDate(GameCalendar.FromYears(400.0, 2000), 2400, 0, 0, 0, 0, 0);
        }

        [Test]
        public void EveryMonthStartsOnTheSameWeekday()
        {
            Assert.That(GameCalendar.FromSeconds(1 * Day, 2000).Weekday, Is.EqualTo(1));    // month 1, day 1
            Assert.That(GameCalendar.FromSeconds(7 * Day, 2000).Weekday, Is.EqualTo(7));    // month 1, day 7
            Assert.That(GameCalendar.FromSeconds(8 * Day, 2000).Weekday, Is.EqualTo(1));    // month 1, day 8
            Assert.That(GameCalendar.FromSeconds(29 * Day, 2000).Weekday, Is.EqualTo(1));   // month 2, day 1
        }

        [Test]
        public void DatesAreFormattedAsYearMonthDayHourMinuteSecond()
        {
            Assert.That(GameCalendar.FormatDate(GameCalendar.FromSeconds(0, 2000)), Is.EqualTo("2000:00:00:00:00:00"));
            Assert.That(GameCalendar.FormatDate(GameCalendar.FromSeconds(Day + 3661, 2000)), Is.EqualTo("2000:01:01:01:01:01"));
            Assert.That(GameCalendar.FormatDate(GameCalendar.FromSeconds((365 * 3 + 1) * Day, 2000)), Is.EqualTo("2003:00:01:00:00:00"));
        }

        [Test]
        public void TwoClocksThatStartTogetherReadTheSameAtTheStart()
        {
            // The ship clock and the galaxy date are both shown as dates, and both begin on the Year Day.
            string ship = GameCalendar.FormatDate(GameCalendar.FromYears(0.0, 2000));
            string galaxy = GameCalendar.FormatDate(GameCalendar.FromYears(0.0, 2000));
            Assert.That(ship, Is.EqualTo(galaxy));
            Assert.That(ship, Is.EqualTo("2000:00:00:00:00:00"));
        }

        [Test]
        public void DurationsCountFromZero()
        {
            Assert.That(GameCalendar.FormatDuration(0.0), Is.EqualTo("00:00:00:00:00:00"));
            Assert.That(GameCalendar.FormatDuration(1.0), Is.EqualTo("01:00:00:00:00:00"));
            Assert.That(GameCalendar.FormatDuration(28.0 / 365.25), Is.EqualTo("00:01:00:00:00:00"));      // exactly one month
            Assert.That(GameCalendar.FormatDuration(1.5 / 365.25), Is.EqualTo("00:00:01:12:00:00"));       // a day and a half
        }

        [Test]
        public void NegativeDurationShowsAsZero()
        {
            Assert.That(GameCalendar.FormatDuration(-1e-12), Is.EqualTo("00:00:00:00:00:00"));
        }
    }
}
