using System;

namespace RelativisticTrader.Core
{
    /// <summary>A date and time of day in the game calendar.</summary>
    public readonly struct CalendarDate
    {
        public readonly long Year;
        /// <summary>0 for the Year Day and the Leap Day, which come first in the year. 1 to 13 for the months.</summary>
        public readonly int Month;
        /// <summary>1 to 28 within a month. In month 0, day 0 is the Year Day and day 1 is the Leap Day.</summary>
        public readonly int Day;
        public readonly int Hour;
        public readonly int Minute;
        public readonly int Second;

        public CalendarDate(long year, int month, int day, int hour, int minute, int second)
        {
            Year = year; Month = month; Day = day; Hour = hour; Minute = minute; Second = second;
        }

        public bool IsYearDay { get { return Month == 0 && Day == 0; } }
        public bool IsLeapDay { get { return Month == 0 && Day == 1; } }

        /// <summary>Day of the week, 1 to 7. The Year Day and Leap Day belong to no week and give 0.</summary>
        public int Weekday { get { return Month == 0 ? 0 : (Day - 1) % GameCalendar.DaysPerWeek + 1; } }
    }

    /// <summary>
    /// The game calendar.
    ///   13 months of 4 weeks of 7 days: 28-day months and 364 regular days.
    ///   Every year starts with the Year Day, which is month 0, day 0.
    ///   Every fourth year also has a Leap Day (month 0, day 1) straight after the Year Day.
    ///   The months then follow, counted from 1, each with days 1 to 28.
    ///   Four years are therefore 1461 days, so the average year is exactly 365.25 days,
    ///   the same year the rest of the game uses (see Units.SecondsPerYear).
    ///   Every month starts on the same weekday.
    /// Time zero is the first second of the Year Day of the epoch year, so a clock that starts at zero reads 0:0.
    /// </summary>
    public static class GameCalendar
    {
        public const int DaysPerWeek = 7;
        public const int WeeksPerMonth = 4;
        public const int MonthsPerYear = 13;
        public const int DaysPerMonth = DaysPerWeek * WeeksPerMonth;          // 28
        public const int RegularDaysPerYear = DaysPerMonth * MonthsPerYear;   // 364

        private const long SecondsPerDay = 86400;
        private const long SecondsPerYear = 31557600;                         // 365.25 days
        private const int DaysPerFourYears = 365 * 4 + 1;                     // 1461

        /// <summary>The date after the given number of years (the game's 365.25-day years) from the start of epochYear.</summary>
        public static CalendarDate FromYears(double years, long epochYear)
        {
            // The tiny nudge stops a value like 2419199.9999999995 seconds from showing as one second early.
            long seconds = (long)Math.Floor(years * Units.SecondsPerYear + 1e-6);
            return FromSeconds(seconds, epochYear);
        }

        /// <summary>
        /// The reverse of <see cref="FromYears"/> for a date counted from the start: years (whole years since the start), month
        /// and day as the calendar writes them. Month 0 day 0 is the Year Day and month 0 day 1 the Leap Day (every fourth year).
        /// False if the date does not exist.
        /// </summary>
        public static bool ToYears(long year, int month, int day, out double years)
        {
            years = 0.0;
            if (year < 0 || month < 0 || month > MonthsPerYear) return false;
            long cycle = year / 4;
            int yearInCycle = (int)(year % 4);
            bool leapYear = yearInCycle == 3;
            int dayOfYear;
            if (month == 0)
            {
                if (day == 0) dayOfYear = 0;
                else if (day == 1 && leapYear) dayOfYear = 1;
                else return false;
            }
            else
            {
                if (day < 1 || day > DaysPerMonth) return false;
                dayOfYear = (month - 1) * DaysPerMonth + (day - 1) + (leapYear ? 2 : 1);
            }
            long days = cycle * DaysPerFourYears + yearInCycle * 365 + dayOfYear;
            years = days * (double)SecondsPerDay / SecondsPerYear;
            return true;
        }

        /// <summary>The date after the given whole number of seconds from the start of epochYear.</summary>
        public static CalendarDate FromSeconds(long seconds, long epochYear)
        {
            long days = FloorDiv(seconds, SecondsPerDay);
            int secondOfDay = (int)FloorMod(seconds, SecondsPerDay);

            long cycle = FloorDiv(days, DaysPerFourYears);
            int r = (int)FloorMod(days, DaysPerFourYears);

            int yearInCycle, dayOfYear;
            if (r < 365) { yearInCycle = 0; dayOfYear = r; }
            else if (r < 730) { yearInCycle = 1; dayOfYear = r - 365; }
            else if (r < 1095) { yearInCycle = 2; dayOfYear = r - 730; }
            else { yearInCycle = 3; dayOfYear = r - 1095; }   // the leap year has 366 days

            bool leapYear = yearInCycle == 3;
            long year = epochYear + cycle * 4 + yearInCycle;

            int month, day;
            if (dayOfYear == 0)
            {
                month = 0; day = 0;                           // the Year Day
            }
            else if (leapYear && dayOfYear == 1)
            {
                month = 0; day = 1;                           // the Leap Day
            }
            else
            {
                int k = dayOfYear - (leapYear ? 2 : 1);       // days into the 13 months, from 0
                month = k / DaysPerMonth + 1;
                day = k % DaysPerMonth + 1;
            }

            return new CalendarDate(year, month, day,
                secondOfDay / 3600, (secondOfDay % 3600) / 60, secondOfDay % 60);
        }

        /// <summary>A date as year:month:day:hour:minute:second, for example 2031:05:12:14:03:22.</summary>
        public static string FormatDate(CalendarDate d)
        {
            return d.Year.ToString("D4") + ":" + d.Month.ToString("D2") + ":" + d.Day.ToString("D2") + ":" + TimeOfDay(d);
        }

        /// <summary>
        /// A length of time as years:months:days:hours:minutes:seconds, for example 00:03:12:14:03:22 is
        /// 3 months, 12 days and 14:03:22. A year is 365.25 days and a month is 28 days.
        /// This is for gaps and durations. Clocks that start at zero use FormatDate instead.
        /// </summary>
        public static string FormatDuration(double years)
        {
            if (years < 0.0) years = 0.0;
            long total = (long)Math.Floor(years * Units.SecondsPerYear + 1e-6);

            long y = total / SecondsPerYear;
            total %= SecondsPerYear;
            long months = total / (DaysPerMonth * SecondsPerDay);
            total %= DaysPerMonth * SecondsPerDay;
            long days = total / SecondsPerDay;
            total %= SecondsPerDay;

            return y.ToString("D2") + ":" + months.ToString("D2") + ":" + days.ToString("D2") + ":" +
                   (total / 3600).ToString("D2") + ":" + ((total % 3600) / 60).ToString("D2") + ":" + (total % 60).ToString("D2");
        }

        private static string TimeOfDay(CalendarDate d)
        {
            return d.Hour.ToString("D2") + ":" + d.Minute.ToString("D2") + ":" + d.Second.ToString("D2");
        }

        private static long FloorDiv(long a, long b)
        {
            long q = a / b;
            if (a % b != 0 && ((a < 0) != (b < 0))) q--;
            return q;
        }

        private static long FloorMod(long a, long b)
        {
            long m = a % b;
            if (m != 0 && ((m < 0) != (b < 0))) m += b;
            return m;
        }
    }
}
