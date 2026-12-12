using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Vec3 = UnityEngine.Vector3;
using Matr4x4 = UnityEngine.Matrix4x4;
using Quat = UnityEngine.Quaternion;

// This class calculates Precessor as defined in method of Vondrák
// ref.: Vondrak, J., Capitaine, N., & Wallace, P. (2011) — "New precession expressions, valid for long time intervals", Astronomy & Astrophysics, 534, A22
// This method was chosen because its validty over long periods

// This class does not include other long term movements (too small to be noticeable):
// -Nutation
// -Polar motion
// -Other effects

public static class Precessor
{
    private readonly struct Vec3d
    {
        public readonly double x, y, z;
        public Vec3d(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }

        public static Vec3d Cross(Vec3d a, Vec3d b) => new(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);

        public Vec3d Normalized()
        {
            double norm = Math.Sqrt(x * x + y * y + z * z);
            return norm > 0.0 ? new Vec3d(x / norm, y / norm, z / norm) : new Vec3d(0, 0, 0);
        }
    }

    // copied from https://github.com/liberfa/erfa/blob/master/src

    // --- Data from eraLtpequ (Equatorial Pole) ---
    private static readonly double[] EquatorXPoly = { 5453.282155, 0.4252841, -0.00037173, -0.000000152 };
    private static readonly double[] EquatorYPoly = { -73750.930350, -0.7675452, -0.00018725, 0.000000231 };

    private static readonly double[,] EquatorPeriodic =
    {
        {  256.75,  -819.940624,  75004.344875,  81491.287984,  1558.515853 },
        {  708.15, -8444.676815,    624.033993,    787.163481,  7774.939698 },
        {  274.20,  2600.009459,   1251.136893,   1251.296102, -2219.534038 },
        {  241.45,  2755.175630,  -1102.212834,  -1257.950837, -2523.969396 },
        { 2309.00,  -167.659835,  -2660.664980,  -2966.799730,   247.850422 },
        {  492.20,   871.855056,    699.291817,    639.744522,  -846.485643 },
        {  396.10,    44.769698,    153.167220,    131.600209, -1393.124055 },
        {  288.90,  -512.313065,   -950.865637,   -445.040117,   368.526116 },
        {  231.10,  -819.415595,    499.754645,    584.522874,   749.045012 },
        { 1610.00,  -538.071099,   -145.188210,    -89.756563,   444.704518 },
        {  620.00,  -189.793622,    558.116553,    524.429630,   235.934465 },
        {  157.87,  -402.922932,    -23.923029,    -13.549067,   374.049623 },
        {  220.30,   179.516345,   -165.405086,   -210.157124,  -171.330180 },
        { 1200.00,    -9.814756,      9.344131,    -44.919798,   -22.899655 }
    };

    // --- Data from eraLtpecl (Ecliptic Pole) ---
    private static readonly double[] EclipticPPoly = { 5851.607687, -0.1189000, -0.00028913, 0.000000101 };
    private static readonly double[] EclipticQPoly = { -1600.886300, 1.1689818, -0.00000020, -0.000000437 };

    private static readonly double[,] EclipticPeriodic =
    {
        {  708.15, -5486.751211,  -684.661560,   667.666730, -5523.863691 },
        { 2309.00,   -17.127623,  2446.283880, -2354.886252,  -549.747450 },
        { 1620.00,  -617.517403,   399.671049,  -428.152441,  -310.998056 },
        {  492.20,   413.442940,  -356.652376,   376.202861,   421.535876 },
        { 1183.00,    78.614193,  -186.387003,   184.778874,   -36.776172 },
        {  622.00,  -180.732815,  -316.800070,   335.321713,  -145.278396 },
        {  882.00,   -87.676083,   198.296701,  -185.138669,   -34.744450 },
        {  547.00,    46.140315,   101.135679,  -120.972830,    22.885731 }
    };

    private static (double, double) EvalPeriodic(double[,] terms, double T)
    {
        double v1 = 0.0, v2 = 0.0;
        double w = UniversalConst.TwoPi * T;

        int nPer = terms.GetLength(0);
        for (int i = 0; i < nPer; i++)
        {
            double a = w / terms[i, 0];
            double s = Math.Sin(a);
            double c = Math.Cos(a);
            v1 += c * terms[i, 1] + s * terms[i, 3];
            v2 += c * terms[i, 2] + s * terms[i, 4];
        }
        return (v1, v2);
    }

    private static double EvalPolynomial(double[] coeffs, double T)
    {
        double result = 0.0;
        for (int i = coeffs.Length - 1; i >= 0; i--)
        {
            result = result * T + coeffs[i];
        }
        return result;
    }

    private static Vec3d GetEquatorPole(double T)
    {
        var (xPer, yPer) = EvalPeriodic(EquatorPeriodic, T);
        double x = (xPer + EvalPolynomial(EquatorXPoly, T)) * UniversalConst.Arcsec2Rad;
        double y = (yPer + EvalPolynomial(EquatorYPoly, T)) * UniversalConst.Arcsec2Rad;

        double r2 = 1.0 - x * x - y * y;
        double z = r2 < 0.0 ? 0.0 : Math.Sqrt(r2);
        return new Vec3d(x, y, z);
    }

    private static Vec3d GetEclipticPole(double T)
    {
        var (pPer, qPer) = EvalPeriodic(EclipticPeriodic, T);
        double p = (pPer + EvalPolynomial(EclipticPPoly, T)) * UniversalConst.Arcsec2Rad;
        double q = (qPer + EvalPolynomial(EclipticQPoly, T)) * UniversalConst.Arcsec2Rad;

        double r2 = 1.0 - p * p - q * q;
        double zEcl = r2 < 0.0 ? 0.0 : Math.Sqrt(r2);

        // Rotazione dall'eclittica all'equatore J2000.0 tramite eps0
        double sEps = Math.Sin(UniversalConst.Eps0Rad);
        double cEps = Math.Cos(UniversalConst.Eps0Rad);

        return new Vec3d(
            p,
            -q * cEps - zEcl * sEps,
            -q * sEps + zEcl * cEps);
    }

    /// <summary>
    /// Porting completo di eraLtp: restituisce la Matrix4x4 di precessione P(T)
    /// da ICRS/J2000.0 all'equatore ed equinozio medio della data (T in secoli dal J2000.0).
    /// </summary>
    public static Matr4x4 GetPrecessionMatrix(double T, bool enabled = true)
    {
#if EXTENDED_BUILD || UNITY_EDITOR
        if (!enabled)
            return Matr4x4.identity;

        Vec3d veq = GetEquatorPole(T);                       // North pole (Earth axis, moving for precession) - row 2
        //it moves because moon-sun precession: main cone of about 23°

        Vec3d vec = GetEclipticPole(T);                      // Ecliptic North (perpendicular to the orbit)
        //it moves because gravitational perturbation

        Vec3d xAxis = Vec3d.Cross(veq, vec).Normalized();    // Equinox - X axis (row 0)
        Vec3d yAxis = Vec3d.Cross(veq, xAxis);               // 3rd axis (row 1)

        Matr4x4 m = Matr4x4.identity;
        m.m00 = (float)xAxis.x; m.m01 = (float)xAxis.y; m.m02 = (float)xAxis.z;
        m.m10 = (float)yAxis.x; m.m11 = (float)yAxis.y; m.m12 = (float)yAxis.z;
        m.m20 = (float)veq.x; m.m21 = (float)veq.y; m.m22 = (float)veq.z;
        return m;
#else
    return Matr4x4.identity;
#endif
    }

    public static float GetGMSTRad(double daysFromJ2000, Matr4x4 precessionMatrix)
    {
#if EXTENDED_BUILD || UNITY_EDITOR
        // Earth Rotation Angle (ERA)
        double eraRev = UniversalConst.earthPhaseJ2000 + UniversalConst.starRotationRate * daysFromJ2000;
        double eraRad = (eraRev % 1.0) * UniversalConst.TwoPi;
        if (eraRad < 0.0) eraRad += UniversalConst.TwoPi;

        // additional angle due to precession
        double precRA = Math.Atan2(
            precessionMatrix.m10 - precessionMatrix.m01,
            precessionMatrix.m00 + precessionMatrix.m11
            );

        double gmst = (eraRad + precRA) % UniversalConst.TwoPi;
        if (gmst < 0)
            gmst += UniversalConst.TwoPi;
        return (float)gmst; //[rad]
#else
        return 0f;
#endif
    }
}
