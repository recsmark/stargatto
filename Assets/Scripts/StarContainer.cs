using System;
using UnityEngine;

public class StarContainer : MonoBehaviour
{
    public TimeCalcs core = new();

    public DateValidator dateValidator = null!;
    public LocationValidator locationValidator = null!;

    //private Quaternion initialSkyRotation;

    public float SkyRotationLST => core.SkyRotationLST;
    public float SkyRotationUTC => core.SkyRotationUTC;
    public double SkyJDate => core.SkyJDate;

    public void Initialize()
    {
        //Apply(initDate); will be called when lat/long will be initialized
        if (dateValidator != null)
            dateValidator.OnDateSuccessfullyValidated += SetNewDate;

        if (locationValidator != null)
            locationValidator.OnLocSuccessfullyValidated += SetNewDate;
    }

    public void EnableRotationFromProjection(bool alternativeProj)
    {
        SyncInputs();
        core.EnableRotationFromProjection(alternativeProj, GetCurrentUtcDate());
        SyncTransform();
    }

    public void SetNewDate()
    {
        SyncInputs();
        core.Apply(GetCurrentUtcDate(), true);
        SyncTransform();
        //initialSkyRotation = transform.rotation;
    }

    public void ApplyRotation(float deltaTime, bool absolute, float speed = TimeCalcs.SkyRotationSpeed)
    {
        core.ApplyRotation(deltaTime, absolute, speed);
        SyncTransform();
    }

    public void ApplyReset()
    {
        SetNewDate(); //revisited reset
    }

    private void SyncInputs()
    {
        core.CurrLatitude = locationValidator?.currentLatitude ?? TimeCalcs.InitLatitude;
        core.CurrLongitude = locationValidator?.currentLongitude ?? TimeCalcs.InitLongitude;
    }

    private DateTime GetCurrentUtcDate()
    {
        DateTime dateRef = dateValidator?.GetDate() ?? DateTime.UtcNow;
        return dateRef.Date + DateTime.UtcNow.TimeOfDay;
    }

    private void SyncTransform()
    {
        if (!core.RotationEnabled)
            transform.localRotation = Quaternion.identity;
        else
            transform.rotation = Quaternion.Euler(0f, 0f, core.CurrentRotationAngleZ);
    }
}
