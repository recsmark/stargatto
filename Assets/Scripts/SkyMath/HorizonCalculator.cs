using System;
using UnityEngine;

public struct HorizonData
{
    public float CenterY;
    public float Radius;        // Sempre positivo (pronto per jsPDF e LineRenderer)
    public Vector3 NorthPos;
    public Vector3 SouthPos;
    public Vector3 EastPos;
    public Vector3 WestPos;
}

public static class HorizonCalculator
{
    public static HorizonData CalculateHorizon(
        float equatorRadius,
        float latitude,
        bool relativeProj,
        float textPadding = 4f)
    {
        float centerY = 0f;
        float radius = equatorRadius;

        if (!relativeProj)
        {
            float safeLat = Mathf.Sign(latitude) * Mathf.Max(Mathf.Abs(latitude), 0.1f);
            float latRad = safeLat * Mathf.Deg2Rad;

            radius = Mathf.Abs(equatorRadius / Mathf.Sin(latRad));
            float yOffset = equatorRadius / Mathf.Tan(latRad);
            if (latitude < 0f)
                yOffset = -yOffset;

            centerY = -yOffset;
        }

        // Mantiene la logica originale di inversione dei punti cardinali per emisfero
        //float cardinalRadius = Mathf.Sign(latitude) * radius;

        return new HorizonData
        {
            CenterY = centerY,
            Radius = Mathf.Abs(radius),
            NorthPos = new Vector3(0f, centerY + radius + textPadding, 0f),
            SouthPos = new Vector3(0f, centerY - radius - textPadding, 0f),
            // East-West swap
            EastPos = new Vector3(-radius - textPadding, centerY, 0f),
            WestPos = new Vector3(radius + textPadding, centerY, 0f)
        };
    }
}