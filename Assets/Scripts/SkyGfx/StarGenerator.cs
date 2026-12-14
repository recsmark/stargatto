#if UNITY_WEBGL
#define USE_POLY
#endif

using System;
using System.Collections.Generic;
using System.Linq; // needed for search
using UnityEngine;

using LineRendDict = System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<UnityEngine.LineRenderer>>;

public class StarGenerator : MonoBehaviour
{
    [Header("Riferimenti Script")]
    public StarDatabase database;
    public GridGenerator grid;

    [Header("Prefabs & Containers")]
    public GameObject starPrefab;
    public Transform starContainer;
    [SerializeField] private Material starMatReference;

    [Header("Dati posizione/tempo")]
    public LocationValidator locationValidator;
    public DateValidator dateValidator;

    [Header("Impostazioni Proiezione 2D")]
    [Range(0f, 100f)]
    public float projectionScale = 50f;

    [Header("Componenti Astrolabio")]
    public GameObject obscurer;
    public GameObject horizonMask;
    public GameObject horizon;

    [Header("Impostazioni Linee e Interazioni")]
    public float lineWidth = 0.1f;
    public Material constellationMaterial;
    public Material geometryMaterial;
    Material lineBaseMaterial;

    private PlanetHighlighter _planetHighlighter;

    // 3 states for line colors
    public Color hiddenColor = new(0.2f, 0.6f, 1.0f, 0f);   // Alpha 0 = Invisible
    public Color normalColor = new(0.2f, 0.6f, 1.0f, 0.4f); // Normal
    public Color glowColor = new(0.8f, 0.9f, 1.0f, 0.9f);   // Glowing

    [Header("Inquinamento Luminoso")]
    public Camera mainCamera;
    public Color normalSkyColor = new(0.01f, 0.02f, 0.05f);  // Normal sky color
    public Color pollutedSkyColor = new(0.1f, 0.15f, 0.25f); // Polluted City sky color

    private bool isPolluted = false;
    private bool reveal = false;
    private bool geometryReveal = false;

    public event Action OnSkyReset;

    // Stars
    private Dictionary<uint, GameObject> instantiatedStars = new Dictionary<uint, GameObject>();

    // Every lines of a constellation
    private LineRendDict constellationLines = new();
#if USE_POLY
    private Dictionary<string, PolygonCollider2D> constellationPolygons = new Dictionary<string, PolygonCollider2D>();
#if UNITY_EDITOR
    Material polyMaterial;
#endif
#endif
    // Discovered constellations
    public HashSet<string> visibleConstellations = new HashSet<string>();
    public int totalConstellations { get; private set; } = 0;
    public int totalStars { get; private set; } = 0;
    public int totalVisibleStars { get; private set; } = 0;
    public int totalVisibleConst => visibleConstellations.Count(s => s != null && s.Length == 3); //asterism and geometries will have 4-char id

    private bool skyGenerated = false;
    private bool obscurerState = false; //astrolabe

    public StarContainer skyContainer;
    private bool absoluteProjection = true; 

    public bool skyRevealed => reveal;
    public bool geomRevealed => geometryReveal;

    void Start()
    {
        // wait for DB
        if (database == null)
        {
            CustomLogger.LogError("StarDatabase non collegato o non caricato!");
        }
        lineBaseMaterial = new Material(Shader.Find("Sprites/Default"));

        if (locationValidator != null)
            locationValidator.OnLocSuccessfullyValidated += RecalcSky;

        if (dateValidator != null)
            dateValidator.OnDateSuccessfullyValidated += RecalcSky;
    }

    private void Awake()
    {
        GameObject highlighterGo = new GameObject("PlanetHighlighter");
        highlighterGo.transform.SetParent(transform, false);

        _planetHighlighter = highlighterGo.AddComponent<PlanetHighlighter>();
        _planetHighlighter.SetStarContainer(starContainer);

        if (mainCamera != null)
        {
            mainCamera.backgroundColor = normalSkyColor;
        }
#if USE_POLY && DEBUG
         polyMaterial = new Material(Shader.Find("Sprites/Default"))
         {
             color = new Color(1f, 0.2f, 0.2f, 0.1f)
         };
#endif
    }

    private void OnDestroy()
    {
#if USE_POLY && DEBUG 
        if (polyMaterial != null)
            Destroy(polyMaterial);
#endif
    }

    public void ToggleProjection()
    {
        absoluteProjection = !absoluteProjection;
        RecalcSky();
    }

    public void RecalcSky() //callback for UI
    {
        OnSkyReset?.Invoke();
        ClearSky();
        GenerateSky();

        //fix: set again the colour of already-discovered constellations
        foreach (string id in visibleConstellations)
        {
            SetConstellationGlow(id, true);
        }
    }

    public void SetObscurerState(bool active)
    {
        if (obscurerState != active)
            ChangeObscurerState();
        //else
        //    return;
    }

    public void ChangeObscurerState()
    {
        float latitude = locationValidator?.currentLatitude ?? 0f;
        float longitude = locationValidator?.currentLongitude ?? 0f;

        obscurerState = !obscurerState;
        ResetHorizon(latitude);
    }

    public void ResetHorizon(float lat)
    {
        if (obscurer != null) 
            obscurer.SetActive(obscurerState);

        if (horizonMask != null)
        {
            horizonMask.SetActive(obscurerState);
            HorizonController controller = horizonMask.GetComponent<HorizonController>();
            if (controller != null && obscurerState) //no need to recalc when not active
            {
                controller.EquatorRadius = projectionScale;
                controller.UpdateHorizonMask(lat, !absoluteProjection);
            }
        }

        if (horizon != null) 
            horizon.SetActive(obscurerState);
    }

    public void GenerateSky() //callback for UI
    {
        if (skyGenerated) return; // generate once

        float latitude = locationValidator?.currentLatitude ?? 0f;
        float longitude = locationValidator?.currentLongitude ?? 0f;
        float lst = skyContainer?.SkyRotationLST ?? 0f;
        double JDate = skyContainer?.SkyJDate ?? 0f;

        ResetHorizon(latitude);
        ProjectionType type = absoluteProjection ? ProjectionType.STHEREOGRAPHIC : ProjectionType.EQ_AZIMUTHAL;

        SkyProjectionResult sky = StarCalculator.CalculateSky(
            database.core, latitude, longitude, lst, JDate, projectionScale, absoluteProjection, null, //do not filter single stars
            normalColor, glowColor);

        totalConstellations = sky.TotalConstellations;
        totalStars = sky.TotalStars;

        DrawStars(sky);
        DrawConstellations(sky);

        grid.DrawGrid(projectionScale, latitude, type);

        skyGenerated = true;

        //when sky generated, maintain revealed lines when re-generating sky (e.g changing projection)
        if (skyRevealed)
        {
            reveal = false;
            ToggleLineReveal();
        }            
    }

    public void ClearSky() //callback for UI
    {
        if (!skyGenerated) return; // clear once

        foreach (var starPair in instantiatedStars)
        {
            if (starPair.Value != null)
            {
                Destroy(starPair.Value); // Destroy gameObject
            }
        }
        // then clear list
        instantiatedStars.Clear();

        foreach (var constellation in constellationLines)
        {
            List<LineRenderer> lines = constellation.Value;

            foreach (LineRenderer line in lines)
            {
                if (line != null)
                {
                    //if Destroy line, would not clear gameObject
                    Destroy(line.gameObject);
                }
            }
        }
        constellationLines.Clear();
#if USE_POLY
        foreach (PolygonCollider2D polyCol in constellationPolygons.Values)
        {
            if (polyCol != null)
            {
#if UNITY_EDITOR
                if (polyCol.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Destroy(mf.sharedMesh);
                }
#endif
                Destroy(polyCol.gameObject);
            }
        }

        constellationPolygons.Clear();
#endif
        grid.DeleteGrid();

        skyGenerated = false;
    }

    // Publick callbacks
    public void RevealConstellation(string constId)
    {
        if (constellationLines.ContainsKey(constId))
        {
            bool revealed = SetConstellationGlow(constId, true, true); // First glow
            if (revealed)
                visibleConstellations.Add(constId); // Marked as visible
        }
    }

    public void HideConstellation(string constId)
    {
        if (constellationLines.ContainsKey(constId)) //redundant here
        {
            bool flag = SetConstellatioHidden(constId);
            if (flag)
                visibleConstellations.Remove(constId); // Marked as not visible
        }
    }

    public void ToggleLightPollution()
    {
        if (!skyGenerated) return;

        isPolluted = !isPolluted;

        // Change background
        if (mainCamera != null)
        {
            mainCamera.backgroundColor = isPolluted ? pollutedSkyColor : normalSkyColor;
        }

        // Filtering on magnitude
        foreach (var kvp in instantiatedStars)
        {
            uint starId = kvp.Key;
            float mag = database.pointDict[starId].mag;

            // the greater, the less bright
            if (mag > UniversalConst.pollutionMagTresh)
            {
                // disable stars and relative colliders
                kvp.Value.SetActive(!isPolluted);
            }
        }

        // Hide "orphan" lines
        foreach (var link in database.linkList)
        {
            float startMag = database.pointDict[link.startId].mag;
            float endMag = database.pointDict[link.endId].mag;

            // check if each point should be visible
            if (startMag > UniversalConst.pollutionMagTresh || endMag > UniversalConst.pollutionMagTresh)
            {
                // Search by its unique name
                Transform lineTransform = starContainer.Find($"{GameConst.linePrefix}{link.identifier}_{link.startId}_{link.endId}");
                if (lineTransform != null)
                {
                    lineTransform.gameObject.SetActive(!isPolluted);
                }
            }
        }

        CustomLogger.Log($"Inquinamento luminoso: {(isPolluted ? "ATTIVO" : "DISATTIVO")}");
    }

    #region Points
    void DrawStars(SkyProjectionResult sky)
    {
        foreach (var s in sky.SkyPoints.Values)
        {
            GenerateProjectedPoint(s);
        }

        totalVisibleStars = instantiatedStars.Count;
        CustomLogger.Log($"Generazione completata: {totalVisibleStars} stelle create a schermo.");
    }

    void GenerateProjectedPoint(ProjectedPointData point)
    {
        GameObject newPoint = Instantiate(starPrefab, starContainer);
        newPoint.transform.localPosition = point.LocalPosition;
        newPoint.transform.localScale = new Vector3(point.Scale, point.Scale, 1f);
        newPoint.name = $"{point.Prefix}{point.Id}";

        if (point.IsVisible)
        {
            SpriteRenderer starRenderer = newPoint.GetComponent<SpriteRenderer>();
            if (starMatReference != null) starRenderer.sharedMaterial = starMatReference;
            CircleCollider2D collider = newPoint.AddComponent<CircleCollider2D>();
            if (starRenderer != null)
            {
                starRenderer.sortingOrder = 1;
                starRenderer.color = point.Color;
                collider.radius = 2 * starRenderer.bounds.extents.x;
            }
        }
        else
        {
            newPoint.SetActive(false);
        }

        instantiatedStars.Add(point.Id, newPoint);
    }

    public void HighlightPlanets()
    {
        _planetHighlighter?.HighlightPlanetsTemporarily();
    }
    #endregion

    void DrawConstellations(SkyProjectionResult sky)
    {
        foreach (var line in sky.Lines)
        {
            CreateConstellationLine(line);
        }
#if USE_POLY
        CreateConvexPolygons();
#endif
    }
    #region Lines
    void CreateConstellationLine(ProjectedLineData line)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        uint hr1 = (database.pointDict[line.StartId] as Star)?.hr ?? 0;
        uint hr2 = (database.pointDict[line.EndId] as Star)?.hr ?? 0;
        GameObject lineObj = new GameObject($"{GameConst.linePrefix}{line.Identifier}_{hr1}_{hr2}");
#else
    GameObject lineObj = new GameObject($"{GameConst.linePrefix}{line.Identifier}_{line.StartId}_{line.EndId}");
#endif
        lineObj.transform.SetParent(starContainer);
        lineObj.transform.localPosition = Vector3.zero;
        lineObj.transform.localRotation = Quaternion.identity;

        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.alignment = LineAlignment.TransformZ;
        lr.positionCount = 2; //how many points
        lr.sortingOrder = -(int)line.Type; //try to set priority in "z" (seems not working)
        lr.startWidth = lineWidth;
        lr.endWidth = lineWidth;

        if (constellationMaterial != null && line.Type == LinkType.CONSTELLATION)
            lr.sharedMaterial = constellationMaterial;
        else if (geometryMaterial != null && (line.Type is LinkType.ASTERISM or LinkType.GEOMETRY))
            lr.sharedMaterial = geometryMaterial;
        else if (lineBaseMaterial != null)
            lr.sharedMaterial = lineBaseMaterial;

        lr.startColor = hiddenColor;
        lr.endColor = hiddenColor;
        lr.useWorldSpace = false;

        lr.SetPosition(0, line.ShortenedStart);
        lr.SetPosition(1, line.ShortenedEnd);

#if !USE_POLY //do not hit line collider in Web App. TBD on desktop app
        EdgeCollider2D edgeCol = lineObj.AddComponent<EdgeCollider2D>();
        edgeCol.points = new Vector2[] { line.ShortenedStart, line.ShortenedEnd };
        edgeCol.edgeRadius = lineWidth * 1.0f;
#endif
        if (!constellationLines.ContainsKey(line.Identifier))
        {
            constellationLines.Add(line.Identifier, new List<LineRenderer>());
        }
        constellationLines[line.Identifier].Add(lr);
    }

    Color DetermineColor(string constId, bool isGlowing = false)
    {
        //no needed checks of constId in constellationDict like Contains
        Color baseColor = database.constellationDict[constId].color;
        LinkType type = database.constellationDict[constId].type;
        if (baseColor != null && baseColor != Color.clear) //if baseColor already determined, use baseColor
        {
            return isGlowing ? Color.Lerp(baseColor, Color.white, 0.4f) : baseColor;
        }
        //return isGlowing ? glowColor : normalColor;

        return type switch //fallback
        {
            LinkType.NO_LINK_TYPE => Color.clear,
            LinkType.CONSTELLATION => isGlowing ? glowColor : normalColor,
            LinkType.ASTERISM => isGlowing ? Color.magenta : Color.red,
            LinkType.GEOMETRY => isGlowing ? Color.yellow : Color.green,
            _ => Color.clear //default
        };
    }

    public void ToggleLineReveal()
    {
        //geometry can't be discovered or uncovered
        LinkType[] filter = { LinkType.CONSTELLATION, LinkType.ASTERISM };
        ToggleReveal(ref reveal, filter);
    }

    public void ToggleGeometryReveal()
    {
        ToggleReveal(ref geometryReveal, LinkType.GEOMETRY);
    }

    public void ToggleReveal(ref bool visibility, params LinkType[] allowedTypes)
    {
        if (allowedTypes is null)
        {
            throw new ArgumentNullException(nameof(allowedTypes));
        }

        if (!skyGenerated)
            return;

        visibility = !visibility;

        foreach (var constId in database.constellationDict.Keys)
        {
            //if (database.constellationDict[constId].type == LinkType.GEOMETRY)
            //    continue;
            if (!allowedTypes.Contains(database.constellationDict[constId].type))
                continue;

            if (constellationLines.ContainsKey(constId))
            {
                //this block enables tooltip
                if (visibility)
                    visibleConstellations.Add(constId);
                else if (visibleConstellations.Contains(constId)) //impicit && !visibility
                    visibleConstellations.Remove(constId);

                Color targetColor = hiddenColor;
                if (visibleConstellations.Contains(constId) || visibility)
                    targetColor = DetermineColor(constId);

                foreach (LineRenderer lr in constellationLines[constId])
                {
                    lr.startColor = targetColor;
                    lr.endColor = targetColor;
                }
            }
        }
    }

    public void UnReveal()
    {
        if (!skyGenerated) return;

        reveal = false; //!
        foreach (var constId in database.constellationDict.Keys)
        {
            //geometry can't be discovered or undiscovered
            if (database.constellationDict[constId].type == LinkType.GEOMETRY)
                continue;

            HideConstellation(constId);
        }
    }

    public void GridReveal()
    {
        grid.ToggleGrid();
    }

    public bool SetConstellationGlow(string constId, bool glow, bool newDiscover = false)
    {
        if (!skyGenerated) 
            return false;

        if (constellationLines.ContainsKey(constId) &&
            (newDiscover ||
            (visibleConstellations.Contains(constId) || skyRevealed))) //already discovered to enable glow
        {
            //geometry can't be discovered or uncovered
            if (database.constellationDict[constId].type == LinkType.GEOMETRY)
                return false;

            Color targetColor = DetermineColor(constId, glow);

            foreach (LineRenderer lr in constellationLines[constId])
            {
                lr.startColor = targetColor;
                lr.endColor = targetColor;
            }

            return true;
        }

        return false;
    }

    public bool SetConstellatioHidden(string constId)
    {
        if (constellationLines.ContainsKey(constId) && visibleConstellations.Contains(constId))
        {
            //geometry can't be discovered or uncovered
            if (database.constellationDict[constId].type == LinkType.GEOMETRY)
                return false;

            Color targetColor = Color.clear;

            foreach (LineRenderer lr in constellationLines[constId])
            {
                lr.startColor = targetColor;
                lr.endColor = targetColor;
            }

            return true;
        }

        return false;
    }
    #endregion

    #region Polygon
#if USE_POLY
    public void CreateConvexPolygons()
    {
        constellationPolygons.Clear();

        foreach (var kvp in constellationLines)
        {
            string id = kvp.Key;
            //geometry can't be discovered or undiscovered
            if (database.constellationDict[id].type == LinkType.GEOMETRY)
                continue;
            List<LineRenderer> lines = kvp.Value;

            var points = new List<Vector2>(lines.Count * 2);
            foreach (LineRenderer lr in lines)
            {
                if (lr == null || lr.positionCount < 2) continue;

                Vector3 p0 = lr.GetPosition(0);
                Vector3 p1 = lr.GetPosition(lr.positionCount - 1);

                if (!lr.useWorldSpace)
                {
                    p0 = lr.transform.TransformPoint(p0);
                    p1 = lr.transform.TransformPoint(p1);
                }

                points.Add(new Vector2(p0.x, p0.y));
                points.Add(new Vector2(p1.x, p1.y));
            }

            List<Vector2> hull = ComputeConvexHull(points);
            if (hull.Count < 3)
                continue;

            GameObject polyObj = new GameObject($"{GameConst.polyPrefix}{id}");
            polyObj.transform.SetParent(starContainer);
            PolygonCollider2D polyCol = polyObj.AddComponent<PolygonCollider2D>();
            polyCol.SetPath(0, hull.ToArray());

            constellationPolygons[id] = polyCol;

#if UNITY_EDITOR
            MeshFilter mf = polyObj.AddComponent<MeshFilter>();
            MeshRenderer mr = polyObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = polyMaterial;
            mr.sortingOrder = -1;
            mf.mesh = CreateConvexMesh(hull);
#endif
        }
    }

    private static List<Vector2> ComputeConvexHull(List<Vector2> points)
    {
        if (points.Count < 3) return new List<Vector2>(points);

        points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

        var lower = new List<Vector2>();
        foreach (Vector2 p in points)
        {
            while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], p) <= 0f)
                lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }

        var upper = new List<Vector2>();
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Vector2 p = points[i];
            while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], p) <= 0f)
                upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);

        return lower;
    }

    private static float Cross(Vector2 o, Vector2 a, Vector2 b)
    {
        return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
    }

#if UNITY_EDITOR
    private static Mesh CreateConvexMesh(List<Vector2> hull)
    {
        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[hull.Count];
        for (int i = 0; i < hull.Count; i++)
            vertices[i] = new Vector3(hull[i].x, hull[i].y, 0f);

        int[] triangles = new int[(hull.Count - 2) * 3];
        for (int i = 0; i < hull.Count - 2; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 2;
            triangles[i * 3 + 2] = i + 1;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
#endif
#endif
    #endregion
}
