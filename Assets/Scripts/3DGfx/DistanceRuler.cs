#define APPLY_FADING

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DistanceRuler : MonoBehaviour
{
    [Header("Visibilita' rispetto alla Camera")]
    public Camera targetCamera;
    public float minCameraHeightFromPlane = 0.5f;
    public float fadeStartHeight = 5;
    public float fadeEndHeight = 10f;

    private Vector3 currentPlaneOrigin;
    private Vector3 currentPlaneNormal = Vector3.up;
    private bool isEnabledByUser = true;
    private float lastAppliedAlpha = -1f;

    private readonly List<LineRenderer> cachedLines = new List<LineRenderer>();
    private readonly List<TextMeshPro> cachedLabels = new List<TextMeshPro>();

    [Header("Aspetto Linea e Tacche")]
    public Color rulerColor = new Color(0.4f, 0.85f, 1f, 0.85f);
    public float mainLineWidth = 0.08f;
    public float tickLineWidth = 0.06f;
    public float tickHalfLength = 0.45f;
    public float yOffset = 0.03f; // to not collide with grid
    public bool towardsConstellation = false;

    [Header("Etichette sul Piano")]
    public float labelFontSize = 3.2f;
    public float labelSideOffset = 1.1f;
    public float minTickVisualSpacing = 1.4f;
    public int targetLinearTicks = 6;

    private readonly List<GameObject> spawnedElements = new List<GameObject>();
    private GameObject rulerRoot;
    private Material lineMaterial;

    public void Rebuild(
        Vector3 centroidDirection,
        Vector3 planeOrigin,
        Vector3 planeNormal,
        float maxDistValue,
        bool useLogScale,
        Func<float, float> scaleDistanceFunc,
        string label = "pc")
    {
        Clear();

        if (maxDistValue <= 0.001f || scaleDistanceFunc == null)
            return;

        currentPlaneOrigin = planeOrigin;
        currentPlaneNormal = planeNormal;

        rulerRoot = new GameObject("RulerRoot");
        rulerRoot.transform.SetParent(transform, false);

        // 1: Main ruler direction:
        // pointing the constellation centroid
        Vector3 normal = planeNormal.sqrMagnitude > 0.0001f ? planeNormal.normalized : Vector3.up;

        Vector3 dir = Vector3.ProjectOnPlane(centroidDirection, normal);
        if (dir.sqrMagnitude < 0.0001f)
        {
            // Fallback if centroid || to normal
            Vector3 fallback = Mathf.Abs(Vector3.Dot(normal, Vector3.forward)) > 0.99f ? Vector3.right : Vector3.forward;
            dir = Vector3.ProjectOnPlane(fallback, normal);
        }
        dir.Normalize();
        Vector3 perp = Vector3.Cross(normal, dir).normalized;

        Vector3 origin = planeOrigin + normal * yOffset;
        float maxScaledDist = scaleDistanceFunc(maxDistValue);

        // 2: Main line gameobject
        CreateLineSegment(
            "MainAxis",
            origin,
            origin + dir * maxScaledDist,
            mainLineWidth
        );

        // 3: distance ticks and labels
        List<float> ticks = useLogScale
            ? GetLogTicks(maxDistValue)
            : GetLinearTicks(maxDistValue, targetLinearTicks);

        float lastVisualDist = -999f;

        for (int i = 0; i < ticks.Count; i++)
        {
            float distance = ticks[i];
            float scaledDist = scaleDistanceFunc(distance);

            // escape ticks too much compressed (e.g. log scale)
            if (scaledDist - lastVisualDist < minTickVisualSpacing)
                continue;

            lastVisualDist = scaledDist;
            Vector3 tickCenter = origin + dir * scaledDist;

            CreateLineSegment(
                $"Tick_{distance}{label}",
                tickCenter - perp * tickHalfLength,
                tickCenter + perp * tickHalfLength,
                tickLineWidth
            );

            // -perp (minus sign) due to Vector3.Cross(normal, dir) for some Unity reason
            CreateFlatLabel(distance, tickCenter - perp * labelSideOffset, normal, dir, label);
        }

        UpdateVisibility();
    }

    public void SetVisible(bool visible)
    {
        isEnabledByUser = visible;
        UpdateVisibility();
    }

    private void LateUpdate()
    {
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        if (rulerRoot == null) return;

        if (!isEnabledByUser)
        {
            if (rulerRoot.activeSelf) rulerRoot.SetActive(false);
            return;
        }

        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null) return;

        // Distanza perpendicolare della camera dal piano del righello
        float heightFromPlane = Mathf.Abs(
            Vector3.Dot(cam.transform.position - currentPlaneOrigin, currentPlaneNormal)
        );

#if APPLY_FADING
        float t = Mathf.InverseLerp(fadeStartHeight, fadeEndHeight, heightFromPlane);
        float smoothAlpha = Mathf.SmoothStep(0f, 1f, t);

        if (smoothAlpha <= 0.001f)
        {
            if (rulerRoot.activeSelf) rulerRoot.SetActive(false);
            lastAppliedAlpha = 0f;
            return;
        }

        if (!rulerRoot.activeSelf)
            rulerRoot.SetActive(true);

        if (Mathf.Abs(smoothAlpha - lastAppliedAlpha) > 0.005f)
        {
            ApplyAlpha(smoothAlpha);
            lastAppliedAlpha = smoothAlpha;
        }
#else
        bool shouldBeVisible = heightFromPlane >= minCameraHeightFromPlane;

        if (rulerRoot.activeSelf != shouldBeVisible)
            rulerRoot.SetActive(shouldBeVisible);
#endif
    }

    public void Clear()
    {
        if (rulerRoot != null)
        {
            Destroy(rulerRoot);
            rulerRoot = null;
        }
        spawnedElements.Clear();
        cachedLines.Clear();
        cachedLabels.Clear();
        lastAppliedAlpha = -1f;
    }

    private List<float> GetLinearTicks(float maxParsec, int targetCount)
    {
        var result = new List<float>();
        float rawStep = maxParsec / Mathf.Max(1, targetCount);
        float magnitude = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(0.0001f, rawStep))));
        float norm = rawStep / magnitude;

        float niceFactor;
        if (norm <= 1.5f) niceFactor = 1f;
        else if (norm <= 3f) niceFactor = 2f;
        else if (norm <= 7f) niceFactor = 5f;
        else niceFactor = 10f;

        float step = niceFactor * magnitude;
        for (float d = step; d <= maxParsec * 1.001f; d += step)
        {
            result.Add(d);
        }
        return result;
    }

    private List<float> GetLogTicks(float maxParsec)
    {
        var result = new List<float>();
        float[] bases = { 1f, 2f, 5f };
        float decade = 1f;

        while (decade <= maxParsec * 1.001f)
        {
            for (int i = 0; i < bases.Length; i++)
            {
                float val = bases[i] * decade;
                if (val <= maxParsec * 1.001f)
                    result.Add(val);
            }
            decade *= 10f;
        }
        return result;
    }

    private void CreateLineSegment(string objName, Vector3 start, Vector3 end, float width)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(rulerRoot.transform, false);

        Vector3 dir = (end - start).sqrMagnitude > 0.0001f ? (end - start).normalized : Vector3.forward;
        go.transform.rotation = Quaternion.LookRotation(-currentPlaneNormal, dir);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.TransformZ; //lock LineRenderer rotation
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sharedMaterial = GetLineMaterial();
        lr.startColor = rulerColor;
        lr.endColor = rulerColor;

        cachedLines.Add(lr);
        spawnedElements.Add(go);
    }

    private void CreateFlatLabel(float distance, Vector3 position, Vector3 planeNormal, Vector3 rulerDir, string suffix)
    {
        GameObject go = new GameObject($"Label_{distance}{suffix}");
        go.transform.SetParent(rulerRoot.transform, false);
        go.transform.position = position;

        // Rotate text in the reference plane
        go.transform.rotation = Quaternion.LookRotation(-planeNormal, rulerDir);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        string text = distance >= 10f ? $"{Mathf.RoundToInt(distance)}{suffix}" : $"{distance:0.#}{suffix}";
        tmp.text = text.Replace("_", " ");
        tmp.fontSize = labelFontSize;
        tmp.color = rulerColor;
        tmp.alignment = TextAlignmentOptions.Right;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;

        // label pivot on the right
        RectTransform rt = tmp.GetComponent<RectTransform>();
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(4f, 1f);

        cachedLabels.Add(tmp);
        spawnedElements.Add(go);
    }

    private Material GetLineMaterial()
    {
        if (lineMaterial != null) return lineMaterial;
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        lineMaterial = new Material(shader);
        return lineMaterial;
    }

#if APPLY_FADING
    private void ApplyAlpha(float factor)
    {
        Color c = rulerColor;
        c.a = rulerColor.a * factor;

        for (int i = 0; i < cachedLines.Count; i++)
        {
            if (cachedLines[i] == null) continue;
            cachedLines[i].startColor = c;
            cachedLines[i].endColor = c;
        }

        for (int i = 0; i < cachedLabels.Count; i++)
        {
            if (cachedLabels[i] == null) continue;
            cachedLabels[i].color = c;
        }
    }
#endif
}