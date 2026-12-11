using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

public class Constellation3DController : MonoBehaviour
{
    [Header("Riferimenti Scena")]
    public CameraController3D cameraController;
    public GridPlane equatorialGrid;
    public Transform starsContainer; // create lines and stars as child of this empty gameobject
    public DistanceRuler distanceRuler;
    public bool useLightYears = false;

    [Header("UI - Controlli")]
    public TMP_Dropdown constellationDropdown;
    public Slider yearSlider;
    public TMP_Text yearLabel;
    public Slider scaleSlider;
    public TMP_Text scaleLabel;
    public Toggle logScaleToggle;

    [Header("Impostazioni Sfere (Magnitudine Assoluta)")]
    public float minAbsMag = -8f;
    public float maxAbsMag = 15f;
    public float minStarRadius = 0.15f;
    public float maxStarRadius = 1.2f;
    public Material starBaseMaterial;

    [Header("Impostazioni Scala 3D e Linee")]
    public float baseNormalizationRadius = 25f;
    public float minScaleMultiplier = 0.2f;
    public float maxScaleMultiplier = 3f;
    public float dashedLineWidth = 0.05f;
    public Color dashedLineColor = new Color(0.7f, 0.85f, 1f, 0.6f);

    [Header("Etichette Stelle 3D")]
    public bool showStarLabels = false;
    public float starLabelFontSize = 3.5f;
    public float starLabelVerticalOffset = 0.45f;
    public Color starLabelColor = new Color(0.95f, 0.97f, 1f, 0.95f);

    private readonly List<Transform> starLabels = new List<Transform>();

    private readonly List<string> constellationKeys = new List<string>();
    private readonly List<GameObject> spawnedObjects = new List<GameObject>();
    private readonly List<GameObject> projectionLines = new List<GameObject>();
    private bool projectionLinesVisible = true;

    private static readonly ColorCalculator.ColorHelland PaletteHelland = new();
    public static Color CalculateStarColor(float bvIndex) => PaletteHelland.bv2rgb(bvIndex);

    private string currentConstellationKey;
    private int currentYear;
    private float currentScaleMultiplier = 1f;
    private const bool logScaleAtStart = true;
    private bool useLogScale = logScaleAtStart;

    public float constellationLineWidth = 0.08f;
    public Color constellationLineColor = new Color(1f, 0.92f, 0.55f, 0.85f);
    private Material solidLineMaterial;

    private Material dashedLineMaterial;
    private Material defaultStarMaterial;
    private MaterialPropertyBlock propBlock;

    void Start()
    {
#if EXTENDED_BUILD || UNITY_EDITOR
        CustomLogger.Log($"[Constellation3D] Start eseguito! IsInitialized = {CatalogSharedData.IsInitialized}");
        propBlock = new MaterialPropertyBlock();
        InitMaterials();
        InitUI();

        if (cameraController != null)
        {
            cameraController.OnReset += ResetUIToDefaults;
        }

        if (!CatalogSharedData.IsInitialized)
        {
#if UNITY_EDITOR
            Debug.Log("[Constellation3D] Dati non inizializzati: carico SkyMap2D.");
            UnityEngine.SceneManagement.SceneManager.LoadScene("SkyMap2D");
#else
            Debug.LogWarning("[Constellation3D] CatalogSharedData non inizializzato. Avvia prima da SkyMap2D.");
#endif
            return;
        }

        PopulateDropdown();

        if (constellationKeys.Count > 0)
        {
            SelectConstellation(0);
        }
#endif
    }

#if EXTENDED_BUILD || UNITY_EDITOR
    void OnDestroy()
    {
        if (cameraController != null)
        {
            cameraController.OnReset -= ResetUIToDefaults;
        }
    }

    private void InitMaterials()
    {
        if (starBaseMaterial != null)
        {
            defaultStarMaterial = starBaseMaterial;
        }
        else
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
            defaultStarMaterial = new Material(s);
        }

        // Dashed texture
        Texture2D dashTex = new Texture2D(2, 1, TextureFormat.RGBA32, false);
        dashTex.filterMode = FilterMode.Point;
        dashTex.wrapMode = TextureWrapMode.Repeat;
        dashTex.SetPixel(0, 0, Color.white);
        dashTex.SetPixel(1, 0, Color.clear);
        dashTex.Apply();

        Shader lineShader = Shader.Find("Sprites/Default");
        dashedLineMaterial = new Material(lineShader)
        {
            mainTexture = dashTex
        };

        solidLineMaterial = new Material(lineShader);
    }

    private void InitUI()
    {
        int nowYear = DateTime.Now.Year;
        currentYear = nowYear;
        const int extensionYear = 10000;

        if (yearSlider != null)
        {
            yearSlider.wholeNumbers = true;
            yearSlider.minValue = nowYear - extensionYear - 1; //year 0 does not exist
            yearSlider.maxValue = nowYear + extensionYear;
            yearSlider.value = nowYear;
            yearSlider.onValueChanged.AddListener(OnYearChanged);
        }
        UpdateYearLabel();

        if (scaleSlider != null)
        {
            scaleSlider.minValue = minScaleMultiplier;
            scaleSlider.maxValue = maxScaleMultiplier;
            scaleSlider.value = 1f;
            scaleSlider.onValueChanged.AddListener(OnScaleChanged);
        }
        UpdateScaleLabel();

        if (logScaleToggle != null)
        {
            logScaleToggle.isOn = useLogScale;
            logScaleToggle.onValueChanged.AddListener(OnLogToggleChanged);
        }

        if (constellationDropdown != null)
        {
            constellationDropdown.onValueChanged.AddListener(SelectConstellation);
        }
    }

    public void ResetUIToDefaults()
    {
        currentYear = DateTime.Now.Year;
        currentScaleMultiplier = 1f;
        useLogScale = logScaleAtStart;

        if (yearSlider != null)
            yearSlider.SetValueWithoutNotify(currentYear);

        if (scaleSlider != null)
            scaleSlider.SetValueWithoutNotify(currentScaleMultiplier);

        if (logScaleToggle != null)
            logScaleToggle.SetIsOnWithoutNotify(useLogScale);

        UpdateYearLabel();
        UpdateScaleLabel();

        RebuildConstellationView(refocusCamera: true);
    }

    private void PopulateDropdown()
    {
        constellationKeys.Clear();
        var displayNames = new List<string>();

        var filtered = CatalogSharedData.constellationCopy
            .Where(kv => kv.Value != null && kv.Value.type == LinkType.CONSTELLATION)
            .OrderBy(kv => kv.Value.itaName);

        foreach (var kv in filtered)
        {
            constellationKeys.Add(kv.Key);
            displayNames.Add(kv.Value.itaName);
        }

        if (constellationDropdown == null) return;

        constellationDropdown.ClearOptions();
        constellationDropdown.AddOptions(displayNames);
        constellationDropdown.RefreshShownValue();
    }

    void Update()
    {
        if (cameraController == null)
            return;

        // check if camera is on Earth (0,0,0)
        bool shouldShow = cameraController.transform.position.sqrMagnitude > 0.01f;

        if (!DropdownLetterJump.IsOpen && Input.GetKeyDown(KeyCode.L))
        {
            SetStarLabelsVisible(!showStarLabels);
        }

        if (shouldShow != projectionLinesVisible)
        {
            SetProjectionLinesVisible(shouldShow);
        }
    }

    void LateUpdate()
    {
        if (!showStarLabels || cameraController == null) return;

        Transform camTransform = cameraController.transform;
        for (int i = 0; i < starLabels.Count; i++)
        {
            Transform lbl = starLabels[i];
            if (lbl != null && lbl.gameObject.activeInHierarchy)
            {
                // rotate label to the camera
                lbl.forward = camTransform.forward;
            }
        }
    }

    private void SetProjectionLinesVisible(bool visible)
    {
        projectionLinesVisible = visible;
        for (int i = 0; i < projectionLines.Count; i++)
        {
            if (projectionLines[i] != null)
                projectionLines[i].SetActive(visible);
        }

        if (equatorialGrid != null) 
            equatorialGrid.gameObject.SetActive(visible);

        if (distanceRuler != null)
            distanceRuler.SetVisible(visible);
    }

    private void SelectConstellation(int index)
    {
        if (index < 0 || index >= constellationKeys.Count) return;
        currentConstellationKey = constellationKeys[index];
        ResetUIToDefaults();
    }

    private void OnYearChanged(float value)
    {
        currentYear = Mathf.RoundToInt(value);
        UpdateYearLabel();
        RebuildConstellationView(refocusCamera: false);
    }

    private void OnScaleChanged(float value)
    {
        currentScaleMultiplier = value;
        UpdateScaleLabel();
        RebuildConstellationView(refocusCamera: false);
    }

    private void OnLogToggleChanged(bool isOn)
    {
        useLogScale = isOn;
        RebuildConstellationView(refocusCamera: false);
    }

    private void UpdateYearLabel()
    {
        if (yearLabel != null)
            yearLabel.text = $"Anno: {currentYear}";
    }

    private void UpdateScaleLabel()
    {
        if (scaleLabel != null)
            scaleLabel.text = $"Scala: {currentScaleMultiplier:0.00}x";
    }

    private void ClearSpawned()
    {
        foreach (var go in spawnedObjects)
        {
            if (go != null) Destroy(go);
        }
        spawnedObjects.Clear();
        projectionLines.Clear();
        starLabels.Clear();

        if (distanceRuler != null)
            distanceRuler.Clear();
    }

    public void RebuildConstellationView(bool refocusCamera)
    {
        ClearSpawned();

        if (string.IsNullOrEmpty(currentConstellationKey) || !CatalogSharedData.IsInitialized)
            return;

        Dictionary<uint, Star> starsById = GetStarsForConstellation(currentConstellationKey);
        if (starsById.Count == 0) return;

        // Update positions
        var rawPositions = new Dictionary<uint, Vector3>(starsById.Count);
        float maxDistFromOrigin = 0.0001f;
        Vector3 centroid = Vector3.zero;

        foreach (var kv in starsById)
        {
            UpdateStarPosition(kv.Value, currentYear);
            Vector3 eq = GetStarRawPosition(kv.Value, useLightYears);

            // Mapping: XZ plane (Y=0) in unity -> Y axis is vertical, Z axis in DB
            // if needed mirror the position with (-eq.x, eq.z, eq.y);
            Vector3 unityPos = new Vector3(eq.x, eq.z, eq.y);
            rawPositions[kv.Key] = unityPos;

            float d = unityPos.magnitude;
            if (d > maxDistFromOrigin) 
                maxDistFromOrigin = d;
        }

        float planeY = equatorialGrid != null ? equatorialGrid.planeY : 0f;
        Transform parent = starsContainer != null ? starsContainer : transform;

        // Draw stars and projection dashed lines to the equatorial plane (XZ)
        var finalPositions = new Dictionary<uint, Vector3>(starsById.Count);
        Vector3 finalCentroid = Vector3.zero;

        foreach (var kv in starsById)
        {
            Vector3 finalPos = ApplyDistanceScale(rawPositions[kv.Key], maxDistFromOrigin);
            finalPositions[kv.Key] = finalPos;
            finalCentroid += finalPos; //update centroid as sum of position

            CreateStarSphere(kv.Value, finalPos, parent);
            //CreateProjectionLine(finalPos, planeY, parent); moved after have finalCentroid calculated and plane oriented
        }

        finalCentroid /= starsById.Count; //centroid is the mean of Vector3 positions

        if (equatorialGrid != null)
        {
            equatorialGrid.UpdateOrientation(finalCentroid);
        }

        Vector3 gridOrigin = equatorialGrid != null ? equatorialGrid.transform.position : new Vector3(0f, planeY, 0f);
        Vector3 gridNormal = equatorialGrid != null ? equatorialGrid.PlaneNormal : Vector3.up;

        // 3. Crea le linee di proiezione perpendicolari al piano aggiornato
        foreach (var finalPos in finalPositions.Values)
        {
            CreateProjectionLine(finalPos, gridOrigin, gridNormal, parent);
        }

        // Draw proper constellation lines
        ConstellationInfo constellation = CatalogSharedData.constellationCopy[currentConstellationKey];
        foreach (StarsLinkItem link in CatalogSharedData.LinksCopy)
        {
            if (link.identifier != constellation.id)
                continue;

            if (finalPositions.TryGetValue(link.startId, out Vector3 p1) &&
                finalPositions.TryGetValue(link.endId, out Vector3 p2))
            {
                CreateConstellationLine(p1, p2, parent);
            }
        }

        // Instance ruler
        if (distanceRuler != null)
        {
            distanceRuler.Rebuild(
                finalCentroid,
                gridOrigin,
                gridNormal,
                maxDistFromOrigin,
                useLogScale,
                d => ApplyDistanceScale(Vector3.forward * d, maxDistFromOrigin).magnitude,
                useLightYears ? GameConst.LightYearLabel : GameConst.ParsecLabel
            );
            distanceRuler.SetVisible(projectionLinesVisible);
        }

        // Focus camera in to the centroid direction to simulate perspective from Earth
        if (refocusCamera && cameraController != null)
        {
            cameraController.FocusFromOrigin(finalCentroid);
        }
    }

    private void CreateConstellationLine(Vector3 start, Vector3 end, Transform parent)
    {
        GameObject lineObj = new GameObject("ConstellationLine");
        lineObj.transform.SetParent(parent, false);

        var lr = lineObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);

        lr.startWidth = constellationLineWidth;
        lr.endWidth = constellationLineWidth;
        lr.startColor = constellationLineColor;
        lr.endColor = constellationLineColor;
        lr.sharedMaterial = solidLineMaterial;

        spawnedObjects.Add(lineObj);
    }

    private Vector3 ApplyDistanceScale(Vector3 offsetFromCentroid, float maxDist)
    {
        float dist = offsetFromCentroid.magnitude;
        if (dist < 0.0001f) return Vector3.zero;

        Vector3 dir = offsetFromCentroid / dist;
        float normalizedDist;

        // Both scales normalized in range [0,1]
        if (useLogScale)
        {
            // Logarithmic scale
            normalizedDist = Mathf.Log(1f + dist) / Mathf.Log(1f + maxDist);
        }
        else
        {
            // Linear scale
            normalizedDist = dist / maxDist;
        }

        return dir * (normalizedDist * baseNormalizationRadius * currentScaleMultiplier);
    }

    private void CreateStarSphere(Star star, Vector3 position, Transform parent)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.SetParent(parent, false);
        sphere.transform.position = position;

        // the greater the (absolute) magnitude M, the lower the (drawn) star radius
        // My assumption: radius proportional to sqrt(norm(M)) where M is inverted with respect to a fixed maximum
        float absMag = GetStarAbsoluteMagnitude(star);
        float t = Mathf.Clamp01((maxAbsMag - absMag) / (maxAbsMag - minAbsMag));
        float radius = minStarRadius + Mathf.Sqrt(t) * (maxStarRadius - minStarRadius);

        // Unity sphere has diameter = 1, so radius = 0.5
        sphere.transform.localScale = Vector3.one * (radius * 2f);

        // Collider not needed (TBD?)
        var col = sphere.GetComponent<Collider>();
        if (col != null) Destroy(col);

        var mr = sphere.GetComponent<MeshRenderer>();
        mr.sharedMaterial = defaultStarMaterial;
        mr.GetPropertyBlock(propBlock);
        Color starColor = GetStarColor(star);
        propBlock.SetColor("_BaseColor", starColor); // URP sbader
        propBlock.SetColor("_Color", starColor);     // Built-in shader
        mr.SetPropertyBlock(propBlock);

        spawnedObjects.Add(sphere);

        CreateStarLabel(star, sphere.transform, radius);
    }

    public void SetStarLabelsVisible(bool visible)
    {
        showStarLabels = visible;
        for (int i = 0; i < starLabels.Count; i++)
        {
            if (starLabels[i] != null)
            {
                starLabels[i].gameObject.SetActive(visible);
            }
        }
    }

    private void CreateStarLabel(Star star, Transform parentSphere, float starRadius)
    {
        GameObject labelObj = new GameObject("StarLabel");
        labelObj.transform.SetParent(parentSphere, false);

        // Star label near star sphere
        float localY = (starRadius + starLabelVerticalOffset) / Mathf.Max(0.0001f, parentSphere.localScale.y);
        labelObj.transform.localPosition = new Vector3(0f, localY, 0f);

        TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
        tmp.text = GetStarDisplayName(star);
        tmp.fontSize = starLabelFontSize;
        tmp.color = starLabelColor;
        tmp.alignment = TextAlignmentOptions.Center;
#if TMP_PRESENT || UNITY_2023_1_OR_NEWER
    tmp.textWrappingMode = TextWrappingModes.NoWrap;
#else
        tmp.enableWordWrapping = false;
#endif
        tmp.overflowMode = TextOverflowModes.Overflow;

        // Maintain label always at the same scale
        labelObj.transform.localScale = Vector3.one;
        labelObj.SetActive(showStarLabels); 

        starLabels.Add(labelObj.transform);
    }

    private string GetStarDisplayName(Star star)
    {
        if (star == null) 
            return string.Empty;

        return !string.IsNullOrWhiteSpace(star.name) ? star.name : $"HIP {star.id}";
    }

    private void CreateProjectionLine(Vector3 starPos, Vector3 planeOrigin, Vector3 planeNormal, Transform parent)
    {
        GameObject lineObj = new GameObject("ProjectionLine");
        lineObj.transform.SetParent(parent, false);
        Vector3 projectedPoint = planeOrigin + Vector3.ProjectOnPlane(starPos - planeOrigin, planeNormal);

        var lr = lineObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, starPos);
        lr.SetPosition(1, projectedPoint);

        lr.startWidth = dashedLineWidth;
        lr.endWidth = dashedLineWidth;
        lr.startColor = dashedLineColor;
        lr.endColor = dashedLineColor;

        lr.sharedMaterial = dashedLineMaterial;
        lr.textureMode = LineTextureMode.Tile;
        lr.textureScale = new Vector2(2f, 1f); //dash ratio

        lineObj.SetActive(projectionLinesVisible);
        projectionLines.Add(lineObj);
        spawnedObjects.Add(lineObj);
    }

    private Dictionary<uint, Star> GetStarsForConstellation(string constKey)
    {
        var result = new Dictionary<uint, Star>();

        if (!CatalogSharedData.constellationCopy.TryGetValue(constKey, out ConstellationInfo constellation))
            return result;

        foreach (StarsLinkItem link in CatalogSharedData.LinksCopy)
        {
            if (link.identifier != constellation.id)
                continue;

            TryAddStar(link.startId, result);
            TryAddStar(link.endId, result);
        }

        return result;
    }

    private void TryAddStar(uint starId, Dictionary<uint, Star> result)
    {
        if (result.ContainsKey(starId)) return;

        if (CatalogSharedData.pointCopy.TryGetValue(starId, out SkyObject skyObj) && skyObj is Star star)
        {
            result[starId] = star;
        }
    }

    private void UpdateStarPosition(Star star, int year)
    {
        float J2000 = UniversalConst.GetJ2000FromYear(year);
        star.UpdatePos(J2000);
    }

    private Vector3 GetStarRawPosition(Star star, bool convertToLY = false)
    {
        float factor = convertToLY ? UniversalConst.PC_TO_LYEAR : 1f;
        return star.pos * factor;
    }

    private float GetStarAbsoluteMagnitude(Star star)
    {
        return star.absMag;
    }

    private Color GetStarColor(Star star)
    {
        return CalculateStarColor(star.colorIndexBV);
    }
#endif
}