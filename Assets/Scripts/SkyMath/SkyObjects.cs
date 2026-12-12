using System;
using System.Collections.Generic;
using UnityEngine;
using static ColorCalculator;
using static UniversalConst;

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
        return (JDate / (yearDays*100f)); //centuries from J2000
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
    public static readonly string starPrefix = "Star_";
    public static readonly string planetPrefix = "Planet_";
    public static readonly string linePrefix = "Line_";
    public static readonly string haloPrefix = "Halo_";

    //Labels
#if UNITY_5_3_OR_NEWER
    private static bool IsEng =>
        UIManager.Instance != null && UIManager.Instance.CurrentLanguage != AppLanguage.Italian;
#else //side project
    private const bool IsEng = false;
#endif
    // also include a leading space!
    public static string LightYearLabel => IsEng ? " ly" : " a.l.";
    public static string ParsecLabel => " pc";

    //Versors : avoids my confusion between Z-axis and Vector3.Up (which is Y)
    public static readonly Vector3 EquatX = new Vector3(1f, 0f, 0f); // X-Axis, toward Vernal point
    public static readonly Vector3 EquatY = new Vector3(0f, 1f, 0f); // Y-Axis
    public static readonly Vector3 PolarZ = new Vector3(0f, 0f, 1f); // Z-Axis, toward North pole
}

public enum ProjectionType { STHEREOGRAPHIC = 0, EQ_AZIMUTHAL = 1 }

public enum LinkType
{
    NO_LINK_TYPE = 0,
    CONSTELLATION = 1,
    ASTERISM = 2,
    GEOMETRY = 3
}

public enum PlanetId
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

//[Serializable]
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

//[Serializable]
public abstract class SkyObject
{
    public uint id;
    public string name = null!;
    public string engName = null!;
    public float absMag;
    public float mag;
    public float colorIndexBV;
    public Vector3 pos = new (0f, 0f, 0f);  //Cartesian position "now" [variable]
    public float ra;  //[h]
    public float dec; //[deg]
#if USE_DB_ANGULAR_VALUES
    public float dist; // [variable]
#else //else, calc angular values from x,y,z: better to take into account speed over time
    public float dist { get => pos.magnitude; } // [variable]
#endif
    public virtual void UpdatePos(double JDate = 0)  //input argument needed for the overrided methods
    {
#if !USE_DB_ANGULAR_VALUES
        //recalc ra, dec and dist from new pos
        ra = Mathf.Atan2(pos.y, pos.x) * Mathf.Rad2Deg / 15f; //[h]
        if (ra < 0f)
        {
            ra += 24f;
        }

        float xyProj = Mathf.Sqrt(pos.x * pos.x + pos.y * pos.y);
        dec = Mathf.Atan2(pos.z, xyProj) * Mathf.Rad2Deg;
#endif
    } //must be overridded specifically in each derived class
}

//[Serializable]
public class Star : SkyObject
{
    public uint hr;
    public bool mainStar; //main Star in a binary system
    public uint binMain;
    public byte binInd;
    public uint[] idsBins = new uint[2] { 0, 0 };
    public byte binCount = 0;

    public Vector3 posJ2000 = new(0f, 0f, 0f); //Cartesian position @J2000 [pc]

    public Vector3 vel = new(0f, 0f, 0f); //Cartesian velocity [pc / cy]

#if !USE_DB_ANGULAR_VALUES
    public override void UpdatePos(double JDate = 0)
    {
        double T = GetJ2000Cy(JDate);
        pos = posJ2000 + vel * (float)T; //[pc]
        base.UpdatePos();
    }
#endif
}

//[Serializable]
public class Planet : SkyObject
{
    // DATA from JPL
    //https://ssd.jpl.nasa.gov/planets/approx_pos.html
    public OrbitalParam aJ2000 { get; } //major semiaxis [UA] // no need to convert in [pc], RA and DEC will be obtained
    public OrbitalParam eJ2000 { get; } //eccentricity [rad]
    public OrbitalParam iJ2000 { get; } //orbit inclination [deg]
    public OrbitalParam LJ2000 { get; } //mean longitude (-> mean anomaly) [deg]
    public OrbitalParam wJ2000 { get; } //perihelion longitude (-> Argument of periapsis) [deg]
    public OrbitalParam ΩJ2000 { get; } //longitude of ascending node (RAAN) [deg]

    //additional orbital terms (Jupiter to Neptune) based on centuries from J2000
    public float addB { get; set; } = 0; //base T^2 
    public float addC { get; set; } = 0; //cosine term
    public float addS { get; set; } = 0; //sine term
    public float addF { get; set; } = 0; //freq term

    public string descr = null!;
    private PlanetId planetId = PlanetId.UNKNOWN;
    public float colorIndexVR;

    public Planet(double a, double e, double i, double L, double w, double Ω)
    {
        aJ2000 = new OrbitalParam(a, 0f);
        eJ2000 = new OrbitalParam(e, 0f); 
        iJ2000 = new OrbitalParam(i, 0f); 
        LJ2000 = new OrbitalParam(L, 0f); 
        wJ2000 = new OrbitalParam(w, 0f); 
        ΩJ2000 = new OrbitalParam(Ω, 0f);
    }

    public void SetOrbitalParamDot(double aV, double eV, double iV, double LV, double wV, double ΩV)
    {
        aJ2000.param_dot = aV;
        eJ2000.param_dot = eV;
        iJ2000.param_dot = iV;
        LJ2000.param_dot = LV;
        wJ2000.param_dot = wV;
        ΩJ2000.param_dot = ΩV;
    }

    public void assignPlanetId()
    {
        planetId = GetPlanetId();
    }

    private PlanetId GetPlanetId() => engName?.Trim().ToUpperInvariant() switch
    {
        "MERCURY" => PlanetId.MERCURY,
        "VENUS" => PlanetId.VENUS,
        "EARTH" or "EM BARY" => PlanetId.EARTH,
        "MARS" => PlanetId.MARS,
        "JUPITER" => PlanetId.JUPITER,
        "SATURN" => PlanetId.SATURN,
        "URANUS" => PlanetId.URANUS,
        "NEPTUNE" => PlanetId.NEPTUNE,
        _ => PlanetId.UNKNOWN
    };

    public void SetAdditionalTerms(float b, float c, float s, float f)
    {
        addB = b;
        addC = c;
        addS = s;
        addF = f;
    }

    public void UpdatePos(Vector3 earthPos, double JDate = 0)
    {
        double CalcEccAnomaly (double M, double e) //Eccentric (real) anomaly 
        {
            const double tol = 10e-6; // 10^(-6)
            uint counter = 0;
            double eStar = 57.29578 * e; // (180/pi)*e
            double deltaM, deltaE;
            double E = M + eStar * Math.Sin(M *Deg2Rad); //E0 from JPL page
            while (counter < 10) //Solve Kepler's Equation iteratively
            {
                deltaM = M - (E - eStar * Math.Sin(E * Deg2Rad));
                deltaE = deltaM/(1.0 - e * Math.Cos(E  * Deg2Rad));
                if (Math.Abs(deltaE) < tol)
                    break;
                E += deltaE;
                ++counter;
            }
            return E;
        }

        double T = GetJ2000Cy(JDate);
        float Trad = (float)(Deg2Rad * T);

        double a = aJ2000.Update(T);
        double e = eJ2000.Update(T);
        double i = iJ2000.Update(T);
        double L = LJ2000.Update(T);
        double w = wJ2000.Update(T);
        double Ω = ΩJ2000.Update(T);

        double wp = w - Ω; //argument of perihelium
        double M = L - w + (addB * T * T) 
                         + (addC * Mathf.Cos(addF * Trad)) 
                         + (addS * Mathf.Sin(addF * Trad)); //mean anomaly

        //normalization mean anomaly in [-180 .. 180]
        M = ((M + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;

        double E = CalcEccAnomaly(M, e);

        //heliocentric coordinates
        double xH = a * (Math.Cos(E * Deg2Rad) - e);
        double yH = a * Math.Sqrt(1 - (e*e)) * Math.Sin(E * Deg2Rad);
        //double zH = 0;

        //in the ecliptic plane
        double cw = Math.Cos(wp * Deg2Rad); double sw = Math.Sin(wp * Deg2Rad);
        double cΩ = Math.Cos(Ω * Deg2Rad); double sΩ = Math.Sin(Ω * Deg2Rad);
        double ci = Math.Cos(i * Deg2Rad); double si = Math.Sin(i * Deg2Rad);
        Vector3 hPos = Vector3.zero; //heliocentric equatorial pos
        hPos.x = (float)((cw * cΩ - sw * sΩ * ci) * xH + (-sw * cΩ - cw * sΩ * ci) * yH);
        hPos.y = (float)((cw * sΩ + sw * cΩ * ci) * xH + (-sw * sΩ + cw * cΩ * ci) * yH);
        hPos.z = (float)((sw * si) * xH + (cw * si) * yH);

        //in the equatorial plane, referenced to Earth
        pos.x = -earthPos.x + hPos.x;
        pos.y = -earthPos.y + (cEarthObl * hPos.y - sEarthObl * hPos.z);
        pos.z = -earthPos.z + (sEarthObl * hPos.y + cEarthObl * hPos.z);

        mag = CalcApparentMagnitude(hPos, pos);

        base.UpdatePos();
    }

    private float CalcApparentMagnitude(Vector3 helioPos, Vector3 geoPos)
    {
        double r = helioPos.magnitude;       // disance from Sun [AU] derived from a in DB
        double delta = geoPos.magnitude;     // distance from Earth [AU] derived from a in DB
        if (r <= 0.0 || delta <= 0.0) return absMag;

        double alpha = Vector3.Angle(helioPos, geoPos);
        double distMod = 5.0 * Math.Log10(r * delta);
        double phaseTerm = PlanetPhaseCurves.CalcPhaseTerm(planetId, alpha);

        return (float)(absMag + distMod + phaseTerm);
    }
}

    public class ConstellationInfo //TBD csv ES
{
    public string id = null!;
    public string itaName = null!;
    public string engName = null!;
    public string meaning = null!;
    public string hemisphere = null!;
    public LinkType type = LinkType.NO_LINK_TYPE;
    public string colorStr = "000000"; //no color
    public Color color = Color.clear; //no color
}

public class StarsLinkItem
{
    public string identifier = null!;
    public uint startId;
    public uint endId;
}