using System;
using System.Globalization;

public class LocationCals
{
    public float CurrentLatitude { get; private set; } = 45.5f;  // Default: Costigiola
    public float CurrentLongitude { get; private set; } = 14.5f;

    public Action OnLocSuccessfullyValidated = null!;

    public string FormattedLatitude => FormatLatitude(CurrentLatitude);
    public string FormattedLongitude => FormatLongitude(CurrentLongitude);

    public bool TrySetLatitude(string input)
    {
        if (TryParseDecimalInput(input, out float result))
        {
            SetLatitude(result);
            return true;
        }
        return false;
    }

    public bool TrySetLongitude(string input)
    {
        if (TryParseDecimalInput(input, out float result))
        {
            SetLongitude(result);
            return true;
        }
        return false;
    }

    public void SetLatitude(float lat)
    {
        CurrentLatitude = Math.Clamp(lat, -90f, 90f);
        OnLocSuccessfullyValidated?.Invoke();
    }

    public void SetLongitude(float lon)
    {
        CurrentLongitude = Math.Clamp(lon, -180f, 180f);
        OnLocSuccessfullyValidated?.Invoke();
    }

    public static bool TryParseDecimalInput(string input, out float result)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            result = 0f;
            return false;
        }

        string normalizedInput = input.Replace(',', '.');

        return float.TryParse(
            normalizedInput,
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out result
        );
    }

    public static string FormatLatitude(float lat)
        => Math.Abs(lat).ToString("F2", CultureInfo.InvariantCulture) + (lat >= 0f ? "° N" : "° S");

    public static string FormatLongitude(float lon)
        => Math.Abs(lon).ToString("F2", CultureInfo.InvariantCulture) + (lon >= 0f ? "° E" : "° W");
}