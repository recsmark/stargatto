#define USE_AZIMUTHAL_EQUIDISTANT

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public struct ProjectedPointData
{
    public uint Id;
    public string Prefix;
    public Vector3 LocalPosition;
    public float Scale;
    public float Magnitude;
    public Color Color;
    public bool IsVisible;
    public bool IsPlanet;
    public string Name;
}

public struct ProjectedLineData
{
    public string Identifier;
    public uint StartId;
    public uint EndId;
    public Vector3 ShortenedStart;
    public Vector3 ShortenedEnd;
    public LinkType Type;
    public Color DefaultColor;
}

public class SkyProjectionResult
{
    public Dictionary<uint, ProjectedPointData> SkyPoints { get; } = new();
    public List<ProjectedLineData> Lines { get; } = new();
    public int TotalConstellations { get; set; }
    public int TotalStars { get; set; }
}

public static class StarCalculator
{
    private static readonly ColorCalculator.ColorHelland PaletteHelland = new();
    private static readonly ColorCalculator.PlanetColor PalettePlanet = new();

    public static Matrix4x4 CalculateLocalTransformation(float lat, float lon, double JDate, float lst,
                                                         bool absoluteProjection)
    {
#if EXTENDED_BUILD || UNITY_EDITOR
        double T = UniversalConst.GetJ2000Cy(JDate);
        Matrix4x4 Pmat = Precessor.GetPrecessionMatrix(T, true);

        float gmstRad = Precessor.GetGMSTRad(JDate, Pmat);
        float ra0Rad = gmstRad + (lon * Mathf.Deg2Rad); //do not use LST here
#else
        Matrix4x4 Pmat = Matrix4x4.identity; //no precession matrix
                // abs value since unified LST changes sign when latitude < 0
        float lstDeg = Mathf.Abs(lst * 15f); //LST [deg]
        float ra0Rad = lstDeg * Mathf.Deg2Rad; //Right Ascension0 [rad]
#endif

        if (absoluteProjection)
            return Pmat; //nothing moved with Lat/long, just identity or precession only

        //TBD difference between (lstDeg * Mathf.Deg2Rad) and (gmstRad + (lon * Mathf.Deg2Rad))

        float dec0Rad = lat * Mathf.Deg2Rad; //declination0 [rad]

        Vector3 zenithDir = new Vector3(
            Mathf.Cos(dec0Rad) * Mathf.Cos(ra0Rad),
            Mathf.Cos(dec0Rad) * Mathf.Sin(ra0Rad),
            Mathf.Sin(dec0Rad)
        );

        Vector3 eastDir = new Vector3(
            -Mathf.Sin(ra0Rad),
             Mathf.Cos(ra0Rad),
             0f
        );

        Vector3 northDir = new Vector3(
            -Mathf.Sin(dec0Rad) * Mathf.Cos(ra0Rad),
            -Mathf.Sin(dec0Rad) * Mathf.Sin(ra0Rad),
             Mathf.Cos(dec0Rad)
        );

        Matrix4x4 Rmat = new Matrix4x4();
        Rmat.SetRow(0, eastDir);
        Rmat.SetRow(1, northDir);
        Rmat.SetRow(2, zenithDir);
        Rmat.SetRow(3, new Vector4(0, 0, 0, 1));

        return Rmat * Pmat;
    }

    public static SkyProjectionResult CalculateSky(
        StarDatabaseLoader db,
        float currLat,
        float currLon,
        float lst,
        double jDate,
        float projectionScale,
        bool absoluteProjection,
        float? magFilter = null, //null == internal call
        Color? normalColor = null,
        Color? glowColor = null,
        float minStarR = 0.1f,
        float maxStarR = 1.0f,
        float shrinkM = 0.8f
        )
    {
        var result = new SkyProjectionResult();
        Matrix4x4 rmat = CalculateLocalTransformation(currLat, currLon, jDate, lst, absoluteProjection);
        ProjectionType type = absoluteProjection ? ProjectionType.STHEREOGRAPHIC : ProjectionType.EQ_AZIMUTHAL;

        HashSet<uint> linkedStarIds = null!;
        if (magFilter != null)
        {
            linkedStarIds = new HashSet<uint>();
            foreach (var link in db.linkList)
            {
                linkedStarIds.Add(link.startId);
                linkedStarIds.Add(link.endId);
            }
        }

        // Stars
        foreach (Star star in db.pointDict.Values.OfType<Star>())
        {
            if (linkedStarIds != null && !linkedStarIds.Contains(star.id))
            {
                continue; //do not draw any star not linked in a constellations
            }

            if (TryProjectPoint(star, currLat, jDate, type, rmat, projectionScale, absoluteProjection,
                minStarR, maxStarR, out var projected))
            {
                result.SkyPoints.Add(projected.Id, projected);
            }
        }

#nullable enable
        // Planets
        Planet? earth = db.pointDict.Values.OfType<Planet>().FirstOrDefault(p => p.engName == "Earth");
        if (earth != null)
        {
            earth.UpdatePos(Vector3.zero, jDate);

            foreach (Planet planet in db.pointDict.Values.OfType<Planet>().Where(p => p.engName != "Earth"))
            {
                planet.UpdatePos(earth.pos, jDate);
                if (TryProjectPoint(planet, currLat, jDate, type, rmat, projectionScale, absoluteProjection,
                                    minStarR, maxStarR, out var projected))
                {
                    result.SkyPoints.Add(projected.Id, projected);
                }
            }
        }
#nullable restore

        result.TotalConstellations = db.TotalConstellations;
        result.TotalStars = db.TotalStars;

        // Lines
        Color normCol = normalColor ?? new Color(0.2f, 0.6f, 1.0f, 0.4f);
        Color glowCol = glowColor ?? new Color(0.8f, 0.9f, 1.0f, 0.9f);

        foreach (var link in db.linkList)
        {
            if (!result.SkyPoints.TryGetValue(link.startId, out var startStar) ||
                !result.SkyPoints.TryGetValue(link.endId, out var endStar))
                continue;

            LinkType linkType = db.constellationDict.TryGetValue(link.identifier, out var constInfo)
                ? constInfo.type
                : LinkType.NO_LINK_TYPE;

#if STARGATTO_PDF
            //avoid ASTERISM and GEOMETRY in STARGATTO_PDF
            if (linkType != LinkType.CONSTELLATION)
                continue;
#endif

            if (!startStar.IsVisible && !endStar.IsVisible && linkType != LinkType.GEOMETRY)
                continue;

            Vector3 direction = endStar.LocalPosition - startStar.LocalPosition;
            float shrink = Mathf.Min(direction.magnitude * 0.25f, shrinkM);
            Vector3 versor = direction.normalized;

            Color myLineColor = magFilter != null 
                ? DetermineColor(db, link.identifier, normCol, glowCol, (startStar.Magnitude > magFilter || endStar.Magnitude > magFilter))
                : DetermineColor(db, link.identifier, normCol, glowCol, false);

            result.Lines.Add(new ProjectedLineData
            {
                Identifier = link.identifier,
                StartId = link.startId,
                EndId = link.endId,
                ShortenedStart = startStar.LocalPosition + (versor * shrink),
                ShortenedEnd = endStar.LocalPosition - (versor * shrink),
                Type = linkType,
                DefaultColor = myLineColor    
            });
        }

        return result;
    }

    private static bool TryProjectPoint(
        SkyObject point,
        float currLat,
        double jDate,
        ProjectionType type,
        Matrix4x4 rmat,
        float projectionScale,
        bool absoluteProjection,
        float minStarRadius,
        float maxStarRadius,
        out ProjectedPointData data)
    {
        data = default;
        string prefix;
        Color objColor;
        bool isPlanet = false;

        switch (point)
        {
            case Star star:
                if (!star.mainStar) return false;
                prefix = GameConst.starPrefix;
                objColor = CalculateStarColor(point.colorIndexBV);
#if DEBUG
                if (star.binCount > 0) objColor = Color.green;
#endif
                star.UpdatePos(jDate);
                break;

            case Planet planet:
                prefix = GameConst.planetPrefix;
#if DEBUG
                //missing proper color adjustment on VR for planets
                objColor = CalculatePlanetColor(planet.colorIndexBV, planet.colorIndexVR);
#else
                objColor = Color.magenta;
#endif
                planet.UpdatePos(jDate);
                isPlanet = true;
                break;

            default:
                return false;
        }

        float raRad = point.ra * 15f * Mathf.Deg2Rad;
        float decRad = point.dec * Mathf.Deg2Rad;

        Vector3 starC = new Vector3(
            Mathf.Cos(decRad) * Mathf.Cos(raRad),
            Mathf.Cos(decRad) * Mathf.Sin(raRad),
            Mathf.Sin(decRad)
        );

        float projectedX;
        float projectedY;

#if USE_AZIMUTHAL_EQUIDISTANT
        if (type == ProjectionType.EQ_AZIMUTHAL)
        {
            starC = rmat.MultiplyPoint3x4(starC);
            float zenithDistanceNormalized = Mathf.Acos(starC.z) * 2f / Mathf.PI;
            float angleOnPlane = Mathf.Atan2(starC.y, starC.x);

            projectedX = -Mathf.Sign(currLat) * zenithDistanceNormalized * Mathf.Cos(angleOnPlane);
            projectedY = Mathf.Sign(currLat) * zenithDistanceNormalized * Mathf.Sin(angleOnPlane);
        }
        else
#else
        if (!rmat.isIdentity)
        {
            starC = rmat.MultiplyPoint3x4(starC);
        }
#endif
        {
            float denominator = (currLat >= 0 || !absoluteProjection)
                ? 1f + starC.z
                : 1f - starC.z;

            if (denominator < 0.0001f) return false;

            projectedX = -Mathf.Sign(currLat) * starC.x / denominator;
            projectedY = starC.y / denominator;
        }

        data = new ProjectedPointData
        {
            Id = point.id,
            Prefix = prefix,
            LocalPosition = new Vector3(projectedX * projectionScale, projectedY * projectionScale, -point.mag),
            Scale = CalculateStarScale(point.mag, minStarRadius, maxStarRadius),
            Magnitude = point.mag,
            Color = objColor,
            IsVisible = type == ProjectionType.STHEREOGRAPHIC || starC.z >= 0f,
            IsPlanet = isPlanet,
            Name = point.name
        };

        return true;
    }


    //Vector2 CalcolaIntersection2D(Vector2 visiblePoint, Vector2 notVisibilePoint, Vector2 center, float radius)
    //{
    //    Vector2 d = notVisibilePoint - visiblePoint;
    //
    //    // from center to visible point
    //    Vector2 f = visiblePoint - center;
    //
    //    // solving a*t^2 + b*t + c = 0 to find intersection
    //    float a = Vector2.Dot(d, d);
    //    float b = 2f * Vector2.Dot(f, d);
    //    float c = Vector2.Dot(f, f) - (radius * radius);
    //
    //    float deltaSq = (b * b) - (4f * a * c);
    //
    //    if (deltaSq < 0)
    //    {
    //        // no intersection
    //        return visiblePoint;
    //    }
    //
    //    delta = Mathf.Sqrt(deltaSq);
    //    float t1 = (-b - delta) / (2f * a);
    //    float t2 = (-b + delta) / (2f * a);
    //
    //    // the only intersection is 0 < t < 1
    //    float t = (t1 >= 0f && t1 <= 1f) ? t1 : t2;
    //    return visiblePoint + (d * t);
    //}

    public static Color CalculateStarColor(float bvIndex) => PaletteHelland.bv2rgb(bvIndex);
    public static Color CalculatePlanetColor(float bvIndex, float vrIndex) => PalettePlanet.bv2rgb(bvIndex, vrIndex);

    public static float CalculateStarScale(float magnitude, float minStarRadius, float maxStarRadius)
    {
        float normalizedMag = Mathf.InverseLerp(UniversalConst.maxNakedEyeMagTresh, -1.5f, magnitude);
        return Mathf.Lerp(minStarRadius, maxStarRadius, normalizedMag);
    }

    public static Color DetermineColor(StarDatabaseLoader db, string constId, Color normalColor, Color glowColor, bool isGlowing = false)
    {
        if (!db.constellationDict.TryGetValue(constId, out var info))
            return Color.clear;

        if (info.color != Color.clear)
            return isGlowing ? Color.Lerp(info.color, Color.white, 0.4f) : info.color;

        return info.type switch
        {
            LinkType.NO_LINK_TYPE => Color.clear,
            LinkType.CONSTELLATION => isGlowing ? glowColor : normalColor,
            LinkType.ASTERISM => isGlowing ? Color.magenta : Color.red,
            LinkType.GEOMETRY => isGlowing ? Color.yellow : Color.green,
            _ => Color.clear
        };
    }
}