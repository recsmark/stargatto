using System;
using System.Collections.Generic;
using UnityEngine;
using static ColorCalculator;

public static class UniversalConst
{
    //Geometry
    public const double Deg2Rad = Math.PI / 180.0;
    public const double Arcsec2Rad = Math.PI / (180.0 * 3600.0);
    public const double TwoPi = 2.0 * Math.PI;

    //Earth constants
    public const double EarthObliq = 23.43928; // [deg]
    public const double Eps0Rad = 84381.406 * Arcsec2Rad;  // Obliquity J2000.0
    public const double J2000 = 2451545.0; // [days]
    public const float yearDays = 365.25f; // [days]
    public const double earthPhaseJ2000 = 0.7790572732640; // Earth rotation @ J2000 between long 0 and X axis [rad]
    public const double starRotationRate = 1.00273781191135448; // n° of rotation of stars per days (1 + 1/yearDays) [rev/days] 
    public const float PC_TO_LYEAR = 3.26156f; //convert parsec to light years
    public static readonly float cEarthObl = (float)Math.Cos(EarthObliq * Deg2Rad);
    public static readonly float sEarthObl = (float)Math.Sin(EarthObliq * Deg2Rad);

    //Sky constants
    public const float maxNakedEyeMagTresh = 5.5f;
    public const float pollutionMagTresh = 3f; //max magnitude when treshold filter is applied

    public static double GetJ2000Cy(double JDate)
    {
        //JDate already are days from J2000
        return (JDate / (yearDays * 100f)); //centuries from J2000
        //if not, use return (JDate - J2000) / 36525f;
    }

    public static float GetJ2000FromYear(int currentYear)
    {
        int mod = currentYear > 0 ? 0 : 1; // year 0 does not exist!
        return ((currentYear - 2000 - mod) * yearDays);
    }
}

public static class GameConst
{
    //object names
    //must all terminate with "_"
    public static string prefix = "_";
    private static string AddPrefix(string name) => name.EndsWith(prefix) ? name : name + prefix;
    public static readonly string starPrefix = AddPrefix("Star_");
    public static readonly string planetPrefix = AddPrefix("Planet_");
    public static readonly string linePrefix = AddPrefix("Line_");
    public static readonly string polyPrefix = AddPrefix("Poly_");
    public static readonly string haloPrefix = AddPrefix("Halo_");

    //Labels
#if UNITY_5_3_OR_NEWER
    private static bool IsEng =>
        UIManager.Instance != null && UIManager.Instance.CurrentLanguage != AppLanguage.Italian;
#else //side project
    private const bool IsEng = false;
#endif
    // also include a leading space! "_" will become a space
    public static string LightYearLabel => IsEng ? "_ly" : "_a.l.";
    public static string ParsecLabel => "_pc";
    public static string MagLabel => "M:_";

    //Versors : avoids my confusion between Z-axis and Vector3.Up (which is Y)
    public static readonly Vector3 EquatX = new Vector3(1f, 0f, 0f); // X-Axis, toward Vernal point
    public static readonly Vector3 EquatY = new Vector3(0f, 1f, 0f); // Y-Axis
    public static readonly Vector3 PolarZ = new Vector3(0f, 0f, 1f); // Z-Axis, toward North pole
}

public enum ProjectionType : uint
{ 
    STHEREOGRAPHIC = 0, 
    EQ_AZIMUTHAL = 1 
}

public enum LinkType : uint
{
    NO_LINK_TYPE = 0,
    CONSTELLATION = 1,
    ASTERISM = 2,
    GEOMETRY = 3
}

public enum PlanetId : uint
{
    UNKNOWN = 0,
    MERCURY = 1,
    VENUS = 2,
    EARTH = 3,
    MARS = 4,
    JUPITER = 5,
    SATURN = 6,
    URANUS = 7,
    NEPTUNE = 8
}

public static class PlanetPhaseCurves
{
    // derived from https://arxiv.org/pdf/1808.01973
    // Computing Apparent Planetary Magnitudes for The Astronomical Almanac
    // A. Mallama, J. Hilton, 2018
    public static readonly Dictionary<PlanetId, PhasePolynomial> Curves = new()
    {
        //                               c0,      c1,         c2,         c3,        c4,         c5,        c6      alphaMin, alphaMax
        [PlanetId.MERCURY] = new(new[] { 0.0, 6.3280e-2, -1.6336e-3, 3.3644e-5, -3.4265e-7, 1.6893e-9, -3.0334e-12 }, 2.0, 170.0),
        [PlanetId.VENUS] = new(new[] { 0.0, -1.044e-3, 3.687e-4, -2.814e-6, 8.938e-9, 0.0, 0.0 }, 0.0, 163.7),
        [PlanetId.EARTH] = new(new[] { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 }, 0.0, 180.0),
        [PlanetId.MARS] = new(new[] { 0.0, 2.267e-2, -1.302e-4, 0.0, 0.0, 0.0, 0.0 }, 0.0, 50.0),
        [PlanetId.JUPITER] = new(new[] { 0.0, -3.7e-4, 6.16e-4, 0.0, 0.0, 0.0, 0.0 }, 0.0, 12.0),
        [PlanetId.SATURN] = new(new[] { 0.0, 2.6e-2, 0.0, 0.0, 0.0, 0.0, 0.0 }, 0.0, 6.5),
        [PlanetId.URANUS] = new(new[] { 0.0, 6.587e-3, 1.045e-4, 0.0, 0.0, 0.0, 0.0 }, 0.0, 3.1),
        [PlanetId.NEPTUNE] = new(new[] { 0.0, 7.944e-3, 9.617e-5, 0.0, 0.0, 0.0, 0.0 }, 0.0, 1.9),
    };

    // Alternative Venus formula when alpha >= 163.7° (c0 compensating absMag = -4.384)
    private static readonly PhasePolynomial VenusForwardScattering =
        new(new[] { 236.05828 + 4.384, -2.81914, 8.39034e-3, 0.0, 0.0, 0.0, 0.0 }, 163.7, 179.0);

    public static double CalcPhaseTerm(PlanetId planet, double alpha, double saturnSinBeta = 0.24)
    {
        if (planet == PlanetId.VENUS && alpha >= 163.7)
            return VenusForwardScattering.Evaluate(alpha);

        double phaseTerm = Curves[planet].Evaluate(alpha);

        if (planet == PlanetId.SATURN)
            phaseTerm += -1.825 * saturnSinBeta - 0.378 * saturnSinBeta * Math.Exp(-2.25 * alpha);

        return phaseTerm;
    }
}

public class OrbitalParam
{
    public double paramJ2000;
    public double param_dot; //rate per century
    //accuracy not taken into account

    public OrbitalParam(double p, double pDot)
    {
        paramJ2000 = p;
        param_dot = pDot;
    }

    public double Update(double T = 0) //centuries
    {
        return paramJ2000 + param_dot * T;
    }
}
