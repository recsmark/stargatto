//inspired from Khalid Abuhakmeh's work
//https://khalidabuhakmeh.com/posts/calculate-moon-phase-with-csharp/

using System;
using System.Collections.Generic;
using System.Linq;

namespace MoonPhaseCalc
{
    public enum HemisphereSide
    {
        Northern,
        Southern
    }

    public enum MoonPhaseType
    {
        NewMoon = 0,
        WaxingCrescent = 1,
        FirstQuarter = 2,
        WaxingGibbous = 3,
        FullMoon = 4,
        WaningGibbous = 5,
        ThirdQuarter = 6,
        WaningCrescent = 7
    }

    public static class MoonPhase
    {
        //J2000 = 1 Jan 2000, 12:00:00 TT/UTC
        public const double J2000JulianDate = 2451545.0;

        // New moon as reference (6 Jan 2000, ~18:14 UTC)
        private const double ReferenceNewMoonJD = 2451550.097;

        // Moon cycle [days]
        public const double TotalLengthOfCycle = 29.53058867;
        public const double Perc1DayOfCycle = 1 / TotalLengthOfCycle; //addition

        // nice addition from Khalid Abuhakmeh!
        private static readonly IReadOnlyList<string> NorthernEmojis = new List<string>
        {
            "🌑", "🌒", "🌓", "🌔", "🌕", "🌖", "🌗", "🌘"
        };

        private static readonly IReadOnlyList<string> SouthernEmojis = new List<string>
        {
            "🌑", "🌘", "🌗", "🌖", "🌕", "🌔", "🌓", "🌒"
        };

        private static readonly List<PhaseDefinition> AllPhases;

        static MoonPhase()
        {
            var types = (MoonPhaseType[])Enum.GetValues(typeof(MoonPhaseType));
            double period = TotalLengthOfCycle / types.Length;

            AllPhases = types
                .Select((type, i) => new PhaseDefinition(type, FormatPhaseName(type), period * i, period * (i + 1)))
                .ToList();
        }

        public static int MoonPhaseInt(MoonPhaseType type) //added
        {
            return (int)type;
        }

        // phase from dateTime
        public static PhaseResult CalculateFromJ2000Days(
            double daysFromJ2000,
            HemisphereSide hemisphere = HemisphereSide.Northern,
            DateTime? referenceMomentUtc = null)
        {
            double julianDate = J2000JulianDate + daysFromJ2000;
            double cyclesSinceRef = (julianDate - ReferenceNewMoonJD) / TotalLengthOfCycle;
            double fraction = cyclesSinceRef - Math.Floor(cyclesSinceRef);
            double daysIntoCycle = fraction * TotalLengthOfCycle;

            // fix
            if (daysIntoCycle >= TotalLengthOfCycle)
                daysIntoCycle = 0.0;

            int phaseIndex = AllPhases.FindIndex(p => daysIntoCycle >= p.Start && daysIntoCycle < p.End);
            if (phaseIndex < 0)
                phaseIndex = AllPhases.Count - 1;
            //fix 1: only one day of New Moon
            if (phaseIndex == 0 && daysIntoCycle > 1)
                ++phaseIndex;
            //fix 2: only one day of Full Moon
            else if (phaseIndex == MoonPhaseInt(MoonPhaseType.FullMoon) && fraction >= (0.5 + Perc1DayOfCycle))
                ++phaseIndex;
            else if (phaseIndex == MoonPhaseInt(MoonPhaseType.FullMoon) && fraction < (0.5 - Perc1DayOfCycle))
                --phaseIndex;

            PhaseDefinition matched = AllPhases[phaseIndex];
            string emoji = hemisphere == HemisphereSide.Northern
                ? NorthernEmojis[phaseIndex]
                : SouthernEmojis[phaseIndex];

            DateTime moment = referenceMomentUtc ?? J2000ToUtcDateTime(daysFromJ2000);

            return new PhaseResult(
                phaseType: matched.Type,
                phaseIndex: phaseIndex,
                name: matched.Name,
                emoji: emoji,
                daysIntoCycle: Math.Round(daysIntoCycle, 2),
                daysFromJ2000: daysFromJ2000,
                hemisphere: hemisphere,
                momentUtc: moment
            );
        }

        public static PhaseResult Calculate(
            DateTime utcDateTime,
            HemisphereSide hemisphere = HemisphereSide.Northern)
        {
            DateTime utc = utcDateTime.Kind == DateTimeKind.Utc
                ? utcDateTime
                : utcDateTime.ToUniversalTime();

            double julianDate = ToJulianDate(utc);
            double daysFromJ2000 = julianDate - J2000JulianDate;

            return CalculateFromJ2000Days(daysFromJ2000, hemisphere, utc);
        }

        public static PhaseResult UtcNow(HemisphereSide hemisphere = HemisphereSide.Northern)
        {
            return Calculate(DateTime.UtcNow, hemisphere);
        }

        public static double ToJulianDate(DateTime utcDateTime)
        {
            // Formula standard del Giorno Giuliano (valida anche per date passate)
            DateTime dt = utcDateTime.Kind == DateTimeKind.Utc
                ? utcDateTime
                : utcDateTime.ToUniversalTime();

            int year = dt.Year;
            int month = dt.Month;
            double day = dt.Day + (dt.Hour + (dt.Minute + (dt.Second + dt.Millisecond / 1000.0) / 60.0) / 60.0) / 24.0;

            if (month <= 2)
            {
                year -= 1;
                month += 12;
            }

            int a = year / 100;
            int b = 2 - a + (a / 4);

            return Math.Floor(365.25 * (year + 4716))
                   + Math.Floor(30.6001 * (month + 1))
                   + day + b - 1524.5;
        }

        public static DateTime J2000ToUtcDateTime(double daysFromJ2000)
        {
            DateTime j2000Epoch = new (2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            return j2000Epoch.AddDays(daysFromJ2000);
        }

        public static string FormatPhaseName(MoonPhaseType type)
        {
#if UNITY_5_3_OR_NEWER
            bool ita = UIManager.Instance == null || (UIManager.Instance.CurrentLanguage == AppLanguage.Italian);
            if (ita)
                return FormatPhaseNameIta(type);
            else
                return FormatPhaseNameEng(type);
#else
            //Side project
            return FormatPhaseNameIta(type);
#endif
        }

        private static string FormatPhaseNameIta(MoonPhaseType type) => type switch
        {
            MoonPhaseType.NewMoon => "Luna Nuova",
            MoonPhaseType.WaxingCrescent => "Falce Crescente",
            MoonPhaseType.FirstQuarter => "Primo Quarto",
            MoonPhaseType.WaxingGibbous => "Gibbosa Crescente",
            MoonPhaseType.FullMoon => "Luna Piena",
            MoonPhaseType.WaningGibbous => "Gibbosa Calante",
            MoonPhaseType.ThirdQuarter => "Ultimo Quarto",
            MoonPhaseType.WaningCrescent => "Falce Calante",
            _ => type.ToString()
        };

        private static string FormatPhaseNameEng(MoonPhaseType type) => type switch
        {
            MoonPhaseType.NewMoon => "New Moon",
            MoonPhaseType.WaxingCrescent => "Waxing Crescent",
            MoonPhaseType.FirstQuarter => "First Quarter",
            MoonPhaseType.WaxingGibbous => "Waxing Gibbous",
            MoonPhaseType.FullMoon => "Full Moon",
            MoonPhaseType.WaningGibbous => "Waning Gibbous",
            MoonPhaseType.ThirdQuarter => "Third Quarter",
            MoonPhaseType.WaningCrescent => "Waning Crescent",
            _ => type.ToString()
        };

        public sealed class PhaseResult
        {
            public PhaseResult(
                MoonPhaseType phaseType,
                int phaseIndex,
                string name,
                string emoji,
                double daysIntoCycle,
                double daysFromJ2000,
                HemisphereSide hemisphere,
                DateTime momentUtc)
            {
                PhaseType = phaseType;
                PhaseIndex = phaseIndex;
                Name = name;
                Emoji = emoji;
                DaysIntoCycle = daysIntoCycle;
                DaysFromJ2000 = daysFromJ2000;
                Hemisphere = hemisphere;
                MomentUtc = momentUtc;
            }

            public MoonPhaseType PhaseType { get; }
            public int PhaseIndex { get; }
            public string Name { get; }
            public string Emoji { get; }
            public double DaysIntoCycle { get; }
            public double DaysFromJ2000 { get; }
            public HemisphereSide Hemisphere { get; }
            public DateTime MomentUtc { get; }

            // unused function from the original developer
            // got % of visibility
            public double Visibility
            {
                get //TBD effective % of visibility, not % of cycle
                {
                    double halfCycle = TotalLengthOfCycle / 2.0;
                    double normalized = DaysIntoCycle % TotalLengthOfCycle;
                    double distanceFromNewMoon = normalized <= halfCycle
                        ? normalized
                        : TotalLengthOfCycle - normalized;

                    return (distanceFromNewMoon / halfCycle) * 100.0;
                }
            }

            public override string ToString()
            {
                double percent = Math.Round(Visibility, 2);
                return $"{Name} ({percent}% visibility, day {DaysIntoCycle} of {TotalLengthOfCycle:F2}, J2000 {DaysFromJ2000:+0.##;-0.##;0})";
            }
        }

        private sealed class PhaseDefinition
        {
            public PhaseDefinition(MoonPhaseType type, string name, double start, double end)
            {
                Type = type;
                Name = name;
                Start = start;
                End = end;
            }

            public MoonPhaseType Type { get; }
            public string Name { get; }
            public double Start { get; }
            public double End { get; }
        }
    }
}