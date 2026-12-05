using System;
using TMPro;
using UnityEngine;
using System.Globalization; // InvariantCulture

public class LocationValidator : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField latInput;
    public TMP_InputField lonInput;

    [Header("Valori Validati")]
    //Lat/Lon of Costigiola https://costigiola.it/dove-siamo/
    public float currentLatitude = 45.5f;  // Default: Costigiola
    public float currentLongitude = 14.5f;

    public Action OnLocSuccessfullyValidated = null!;

    public LocationCals core = new();

    private void Start()
    {
        core.OnLocSuccessfullyValidated += () =>
        {
            currentLatitude = core.CurrentLatitude;
            currentLongitude = core.CurrentLongitude;
            OnLocSuccessfullyValidated?.Invoke();
        };

        core.SetLatitude(currentLatitude);
        core.SetLongitude(currentLongitude);

        latInput.text = core.FormattedLatitude;
        lonInput.text = core.FormattedLongitude;

        latInput.onEndEdit.AddListener(ValidateLatitude);
        lonInput.onEndEdit.AddListener(ValidateLongitude);
    }

    private void ValidateLatitude(string input)
    {
        if (core.TrySetLatitude(input))
        {
            latInput.text = core.FormattedLatitude;
        }
        //else error?
    }

    private void ValidateLongitude(string input)
    {
        if (core.TrySetLongitude(input))
            lonInput.text = core.FormattedLongitude;
        //else error?
    }
}