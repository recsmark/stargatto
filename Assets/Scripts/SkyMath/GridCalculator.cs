using System;
using System.Collections.Generic;

public struct GridCircleData
{
    public float ZenithalDist;
    public float CenterY;
    public float Radius;
    public float TopLabelY;
    public float BottomLabelY;
    public string LabelText;
}

public static class GridCalculator
{
    private const float Deg2Rad = MathF.PI / 180f;

    public static List<GridCircleData> CalculateGrid(
        float scale,
        float latitude,
        ProjectionType type,
        float textPadding = 0.5f)
    {
        var circles = new List<GridCircleData>();

        for (int angle = 10; angle <= 90; angle += 10)
        {
            circles.Add(CalculateCircle(angle, scale, latitude, type, textPadding));
        }

        return circles;
    }

    public static GridCircleData CalculateCircle(
        float zenitalDist,
        float scale,
        float latitude,
        ProjectionType type,
        float textPadding = 0.5f)
    {
        float radius = 0f;
        float centerY = 0f;

        if (type == ProjectionType.EQ_AZIMUTHAL)
        {
            radius = scale * (zenitalDist / 90f);
            centerY = 0f;
        }
        else if (type == ProjectionType.STHEREOGRAPHIC)
        {
            float safeLat = MathF.Max(MathF.Abs(latitude), 0.1f);

            float p_south = 90f - safeLat + zenitalDist;
            float p_north = 90f - safeLat - zenitalDist;

            float y_south = -scale * MathF.Tan(p_south * Deg2Rad / 2f);
            float y_north = -scale * MathF.Tan(p_north * Deg2Rad / 2f);

            radius = MathF.Abs(y_north - y_south) / 2f;
            centerY = (y_north + y_south) / 2f;
        }

        return new GridCircleData
        {
            ZenithalDist = zenitalDist,
            CenterY = centerY,
            Radius = radius,
            TopLabelY = centerY + radius + textPadding,
            BottomLabelY = centerY - radius - textPadding,
            LabelText = $"{zenitalDist}°"
        };
    }
}