using System;
using TMPro;
using UnityEngine;

public class HorizonController : MonoBehaviour
{
    private float equatorRadius = 1f;

    [Header("Test in Tempo Reale")]
    [Range(0.1f, 89.9f)]
    public float testLatitude = 45f;

    [Header("Grafica Orizzonte")]
    public LineRenderer horizonLine;
    public int lineSegments = 64; 

    [Header("Punti Cardinali")]
    public Transform northLabel;
    public Transform southLabel;
    public Transform eastLabel;
    public Transform westLabel;

    private float textPadding = 4;

    public float EquatorRadius { get => equatorRadius; set => equatorRadius = value; }

    void Update()
    {
        //UpdateHorizonMask(testLatitude);
    }

    public void UpdateHorizonMask(float latitude, bool relativeProj)
    {
        HorizonData data = HorizonCalculator.CalculateHorizon(equatorRadius, latitude, relativeProj, textPadding);
        // Move visible part
        transform.localPosition = new Vector3(0, data.CenterY, 0);
        transform.localScale = new Vector3(data.Radius * 2f, data.Radius * 2f, 1f);

        // Draw line
        if (horizonLine != null)
        {
            DrawHorizonLine(data.Radius, data.CenterY);
        }

        // Set labels
        if (northLabel != null) 
            northLabel.position = data.NorthPos;
        if (southLabel != null) 
            southLabel.position = data.SouthPos;
        if (eastLabel != null) 
            eastLabel.position = data.EastPos;
        if (westLabel != null) 
            westLabel.position = data.WestPos;
    }

    private void DrawHorizonLine(float radius, float centerY)
    {
        // Draw circle by segments
        horizonLine.positionCount = lineSegments + 1;

        for (int i = 0; i <= lineSegments; i++)
        {
            float angle = i * Mathf.PI * 2f / lineSegments;
            float x = Mathf.Cos(angle) * radius;
            float y = centerY + Mathf.Sin(angle) * radius;

            horizonLine.SetPosition(i, new Vector3(x, y, 0));
        }
#if UNITY_EDITOR
        //Draw reference center
        Vector2 centerPos = new Vector2(0f, centerY);
        DrawCenterRef(centerPos);
#endif
    }

#if UNITY_EDITOR
    // Red X
    private void DrawCenterRef(Vector2 pos, float size = 5f, float duration = 2f)
    {
        Vector3 topDx = new Vector3(pos.x + size, pos.y + size, 0);
        Vector3 lowSx = new Vector3(pos.x - size, pos.y - size, 0);

        Vector3 topSx = new Vector3(pos.x - size, pos.y + size, 0);
        Vector3 lowDx = new Vector3(pos.x + size, pos.y - size, 0);

        Debug.DrawLine(lowSx, topDx, Color.red, duration);
        Debug.DrawLine(topSx, lowDx, Color.red, duration);
    }
#endif
}