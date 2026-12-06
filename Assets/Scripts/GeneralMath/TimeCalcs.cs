using System;
using UnityEngine;

public class SiderealTimes
{
    public double JD2000; // days since J2000
    public float LST;     // Local sidereal time

    public SiderealTimes(double jd, double lst)
    {
        JD2000 = jd;
        LST = (float)lst;
    }
}

public static class SiderealMath
{
    public static SiderealTimes CalculateLocalSiderealAngle(float longitude, DateTime refUtcDate, bool completeTime)
    {
        // 1. Add UTC time to ref date from UI input
        TimeSpan localTime = DateTime.UtcNow.TimeOfDay;
        if (completeTime)
        {
            localTime = refUtcDate.TimeOfDay;
        }
            
        DateTime utcTime = refUtcDate.Date + localTime;

        // 2. Calc days from J2000 Epoch
        double daysSinceJ2000 = GetDaysSinceJ2000(utcTime);

        // 3. GMST = LST at Greenwich
        double gmst = CalculateGMST(daysSinceJ2000); // [deg]

        // 4. Apply longitude correction
        double lst = (gmst + longitude) / 360.0 * 24.0;

        // 5. Normalize in range 0..24h
        lst %= 24.0;
        if (lst < 0)
            lst += 24.0;

        return new SiderealTimes(daysSinceJ2000, lst);
    }

    private static double GetDaysSinceJ2000(DateTime utcNow)
    {
        // Epoch J2000: 1 Jan 2000, h 12:00:00 UTC
        DateTime j2000 = new(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        return (utcNow - j2000).TotalDays;
    }

    private static double CalculateGMST(double daysSinceJ2000)
    {
        //in C# i can apply % operator between floats
        //z is the result of x % y and is computed where
        //the module is |x| - n * |y|, where n is the largest possible integer that is less than or equal to |x|/|y|.
        //the sign matches the sign of x

        // Simplified formula from https://aa.usno.navy.mil/faq/GAST
        double gmstHours = 18.697375 + 24.065709824279 * daysSinceJ2000;
#if EXTREME_PRECISION_CLOCK 
        //the following formulas are not needed for this purpopse, but let's have them implemented for completeness
        //since, as reported, max eqeq value is 1.1 [s]
        const double deg2Rad = Math.PI / 180.0;
        double omega = 125.04 - 0.052954 * daysSinceJ2000; //longitude of ascending node of Moon [deg]
        double L = 280.47 + 0.98565 * daysSinceJ2000; // Mean Longitude of Sun [deg]
        double deltaPsi = -0.000319 * Math.Cos(omega*deg2Rad) - 0.000024 * Math.Sin(2 * L* deg2Rad); //nutation in longitude, [h]
        double epsilon = 23.4393 - 0.0000004 * daysSinceJ2000; //obliquity [deg]
        double eqeq = deltaPsi * Math.Cos(epsilon * deg2Rad);
        gmstHours += eqeq;
#endif
        gmstHours %= 24.0;
        double gmst = (gmstHours * 360.0) / 24.0;

        while (gmst < 0)
            gmst += 360.0;

        return gmst;
    }
}

public class TimeCalcs
{
    public const float SkyRotationSpeed = 15f; // [deg/hour]
    //Lat/Lon of Costigiola https://costigiola.it/dove-siamo/
    public const float InitLatitude = 45.6f;   // [deg] Costigiola
    public const float InitLongitude = 14.6f;  // [deg]

    private float _LST_hour = 0f;
    private float _UTC_rotated = 0f;
    private double _JDate = 0d;
    private float _initialRotationHour = 0f;

    public float CurrLatitude { get; set; } = InitLatitude;
    public float CurrLongitude { get; set; } = InitLongitude;
    public bool RotationEnabled { get; set; } = true;

    public float SkyRotationLST => _LST_hour;
    public float SkyRotationUTC => _UTC_rotated;
    public double SkyJDate => _JDate;
    public float CurrentRotationAngleZ { get; private set; } = 0f;

    public void EnableRotationFromProjection(bool alternativeProj, DateTime dateRef)
    {
        RotationEnabled = !alternativeProj;
        Apply(dateRef, true);
        _LST_hour = _initialRotationHour;
        _UTC_rotated = 0f;
    }

    public void Apply(DateTime dateRef, bool absolute, bool completeTime = false)
    {
        // The sign of LST is inverted for the Southern Hemisphere to account for the mirrored stereographic projection.
        SiderealTimes output = SiderealMath.CalculateLocalSiderealAngle(CurrLongitude, dateRef, completeTime);
        float latSign = Mathf.Sign(CurrLatitude);

        _initialRotationHour = latSign * output.LST;
        _JDate = output.JD2000;
        _UTC_rotated -= _initialRotationHour;

        //modifier correction
        // Adds a 90 deg offset
        // This aligns the Cartesian mathematical zero (X-axis) with the astrolabe's visual local meridian (Y-axis).
        // e.g. 0 deg is on the right side on the Cartesian plane, but astronomical zero is Noon (upper side)!
        // The sign is inverted for the Southern Hemisphere to account for the mirrored stereographic projection.
        float modifier = (latSign * 90f) / SkyRotationSpeed;

        ApplyRotation(_initialRotationHour + modifier, absolute);
    }

    public void ApplyRotation(float deltaTime, bool absolute, float speed = SkyRotationSpeed)
    {
        if (!RotationEnabled)
        {
            CurrentRotationAngleZ = 0f;
            return; //azimuthal projection can't rotate around polaris
        }

        if (absolute) //reset scene user input
        {
            //here speed must be the constant of conversion 15 [deg/h]
            CurrentRotationAngleZ = SkyRotationSpeed * deltaTime;
            _LST_hour = deltaTime % 24f;
            _UTC_rotated = deltaTime % 24f;
        }
        else //with user input
        {
            CurrentRotationAngleZ += speed * deltaTime;
            _LST_hour = (_LST_hour + deltaTime) % 24f;
            _UTC_rotated = (_UTC_rotated + deltaTime) % 24f;
        }
    }
}