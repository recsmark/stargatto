using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class DistanceRuler : MonoBehaviour
{
    [Header("Aspetto Linea e Tacche")]
    public Color rulerColor = new Color(0.4f, 0.85f, 1f, 0.85f);
    public float mainLineWidth = 0.08f;
    public float tickLineWidth = 0.06f;
    public float tickHalfLength = 0.45f;
    public float yOffset = 0.03f; // to not collide with grid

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
        float maxDistParsec,
        float planeY,
        bool useLogScale,
        Func<float, float> scaleDistanceFunc)
    {
        Clear();

        if (maxDistParsec <= 0.001f || scaleDistanceFunc == null)
            return;

        rulerRoot = new GameObject("RulerRoot");
        rulerRoot.transform.SetParent(transform, false);

        // 1: Main ruler direction: on grid plane (XZ plane)
        Vector3 dir = new Vector3(centroidDirection.x, 0f, centroidDirection.z);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward; //+Z fallback
        Vector3 perp = new Vector3(-dir.z, 0f, dir.x);

        float y = planeY + yOffset;
        float maxScaledDist = scaleDistanceFunc(maxDistParsec);

        // 2: Main line gameobject
        CreateLineSegment(
            "MainAxis",
            new Vector3(0f, y, 0f),
            dir * maxScaledDist + Vector3.up * y,
            mainLineWidth
        );

        // 3: distance ticks and labels
        List<float> ticksParsec = useLogScale
            ? GetLogTicks(maxDistParsec)
            : GetLinearTicks(maxDistParsec, targetLinearTicks);

        float lastVisualDist = -999f;

        for (int i = 0; i < ticksParsec.Count; i++)
        {
            float parsec = ticksParsec[i];
            float scaledDist = scaleDistanceFunc(parsec);

            // escape ticks too much compressed (e.g. log scale)
            if (scaledDist - lastVisualDist < minTickVisualSpacing)
                continue;

            lastVisualDist = scaledDist;
            Vector3 tickCenter = dir * scaledDist + Vector3.up * y;

            CreateLineSegment(
                $"Tick_{parsec}pc",
                tickCenter - perp * tickHalfLength,
                tickCenter + perp * tickHalfLength,
                tickLineWidth
            );

            CreateFlatLabel(parsec, tickCenter + perp * labelSideOffset, dir);
        }
    }

    public void SetVisible(bool visible)
    {
        if (rulerRoot != null)
            rulerRoot.SetActive(visible);
    }

    public void Clear()
    {
        if (rulerRoot != null)
        {
            Destroy(rulerRoot);
            rulerRoot = null;
        }
        spawnedElements.Clear();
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

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sharedMaterial = GetLineMaterial();
        lr.startColor = rulerColor;
        lr.endColor = rulerColor;

        spawnedElements.Add(go);
    }

    private void CreateFlatLabel(float parsec, Vector3 position, Vector3 rulerDir)
    {
        GameObject go = new GameObject($"Label_{parsec}pc");
        go.transform.SetParent(rulerRoot.transform, false);
        go.transform.position = position;

        // Rotate text in the reference plane
        go.transform.rotation = Quaternion.LookRotation(Vector3.down, rulerDir);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = parsec >= 10f ? $"{Mathf.RoundToInt(parsec)} pc" : $"{parsec:0.#} pc";
        tmp.fontSize = labelFontSize;
        tmp.color = rulerColor;
        tmp.alignment = TextAlignmentOptions.Right;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;

        // label pivot on the right
        RectTransform rt = tmp.GetComponent<RectTransform>();
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(4f, 1f);

        spawnedElements.Add(go);
    }

    private Material GetLineMaterial()
    {
        if (lineMaterial != null) return lineMaterial;
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        lineMaterial = new Material(shader);
        return lineMaterial;
    }
}