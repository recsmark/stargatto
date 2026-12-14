//#define USE_POLY //in standalone

#if UNITY_WEBGL
#define USE_POLY
#endif

using System; //dateTime
using System.Collections.Generic;
using TMPro; // TextMeshPro
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class SkyInteractionManager : MonoBehaviour
{
#if UNITY_WEBGL
    [Header("Touch Settings")]
    [SerializeField] private float touchHitRadius = 0.2f;
    [SerializeField] private float holdThreshold = 0.25f;   // Tempo per attivare l'hover
    [SerializeField] private float doubleTapWindow = 0.25f; // Finestra per il doppio tap
    [SerializeField] private float dragThresholdPixels = 18f;

    private float touchStartTime;
    private bool isTouchHolding;
    private bool touchStartedOnUI;

    private string pendingTapConstId;
    private float lastTapTime;

    private Vector2 touchStartPos;
    private bool isTouchDragging;
#endif

    [Header("Riferimenti")]
    public StarGenerator starGenerator;
    public StarContainer skyContainer;
    public Camera mainCamera;

    [Header("GameUI")]
    public TextMeshProUGUI UTC_Text;
    public TextMeshProUGUI LST_Text;
    public TextMeshProUGUI bottomText;

    [Header("Actions")]
    public UnityEvent<string> updateBottomText;

    [Header("Tooltip UI")] // tooltip (Star/Constellation name)
    public TooltipManager tooltip;
    public DateValidator validator;
    //public TextMeshProUGUI tooltipText;
    //public Vector2 tooltipOffset = new Vector2(15f, -15f); // Cursor offset

    private string currentHoveredConstellation = null;
    private AppLanguage currentLanguage = AppLanguage.Italian; //see UIManager
    private bool disableMouse = false;

#if USE_POLY
    //tracking already selected polygons
    private readonly Dictionary<Collider2D, int> polygonOrder = new Dictionary<Collider2D, int>();
    private int selectionCounter = 0;
#endif

    void Awake()
    {
        if (UIManager.Instance)
            UIManager.Instance.onChangeLang += SetCurrentLanguage;
        starGenerator.OnSkyReset += Clear;
    }

    void OnDestroy()
    {
        if (UIManager.Instance)
            UIManager.Instance.onChangeLang -= SetCurrentLanguage;
        starGenerator.OnSkyReset -= Clear;
    }

    void Clear()
    {
#if USE_POLY
        polygonOrder.Clear();
#endif
    }

    void Update()
    {
        string newHoveredConstellation = null;
            // Reset tooltip every frame
            tooltip.enable(false, 0);
            tooltip.enable(false, 1);

#if UNITY_WEBGL
        bool touchActive = Touchscreen.current != null && (
        Touchscreen.current.primaryTouch.press.isPressed ||
        Touchscreen.current.primaryTouch.press.wasReleasedThisFrame ||
        pendingTapConstId != null);

        if (touchActive)
        {
            if (UIManager.Instance && Time.unscaledTime < UIManager.Instance.touchBlockedUntil)
                return;

            disableMouse = true; //forever
            newHoveredConstellation = HandleTouchInput();
        }
        else
#endif
        if (Mouse.current != null && !disableMouse)
        {
            newHoveredConstellation = HandleMouseInput();
        }

        // --- GLOW when HOVER on constellation ---

        // Remove glow if needed
        if (currentHoveredConstellation != null && currentHoveredConstellation != newHoveredConstellation)
        {
            starGenerator.SetConstellationGlow(currentHoveredConstellation, false);
        }

        // Apply glow if constellation hit
        if (newHoveredConstellation != null && newHoveredConstellation != currentHoveredConstellation)
        {
            starGenerator.SetConstellationGlow(newHoveredConstellation, true);
        }

        // Trace the current constellation
        currentHoveredConstellation = newHoveredConstellation;

        UpdateGameUI();
    }

    #region Input_Handlers

    private bool TryScreenToWorld(Vector2 screenPos, out Vector2 worldPos)
    {
        // Scarta Infinity, -Infinity e NaN
        if (!float.IsFinite(screenPos.x) || !float.IsFinite(screenPos.y))
        {
            worldPos = Vector2.zero;
            return false;
        }

        // ignore if out of game window
        if (screenPos.x < 0 || screenPos.x > Screen.width || screenPos.y < 0 || screenPos.y > Screen.height)
        {
            worldPos = Vector2.zero;
            return false;
        }

        worldPos = mainCamera.ScreenToWorldPoint(screenPos);
        return true;
    }

    private string HandleMouseInput()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return null;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        if (!TryScreenToWorld(mouseScreenPos, out Vector2 worldPos))
            return null;
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPos);

#if USE_POLY
        Collider2D priorityHit = GetPriorityHit(hits, usePolygons: true, advanceCycle: false);
#else
        Collider2D priorityHit = GetPriorityHit(hits, usePolygons: false);
#endif
        if (priorityHit == null)
            return null;

        string objName = priorityHit.gameObject.name;

        if (IsSkyObject(objName))
        {
            HandleSkyObjectHit(objName);
            return null;
        }
#if USE_POLY
        if (objName.StartsWith(GameConst.polyPrefix))
#else
        if (objName.StartsWith(GameConst.linePrefix))
#endif
        {
            string constId = objName.Split(GameConst.prefix)[1];
            string hovered = HandleConstellationHover(constId);

            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                RevealAndOpenConstellation(constId);
            }
            else if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                HideConstellation(constId);
                return null; //?
            }

            return hovered;
        }

        return null;
    }

#if UNITY_WEBGL
    private string HandleTouchInput()
    {
        // manage counting of pending first tap
        if (pendingTapConstId != null && Time.time - lastTapTime > doubleTapWindow)
        {
            RevealAndOpenConstellation(pendingTapConstId);
            string idCopy = pendingTapConstId;
            pendingTapConstId = null;
            return idCopy;
        }

        var touch = Touchscreen.current.primaryTouch;
        Vector2 screenPos = touch.position.ReadValue();

        // 1 - First touch
        if (touch.press.wasPressedThisFrame)
        {
            touchStartedOnUI = EventSystem.current != null &&
                               EventSystem.current.IsPointerOverGameObject(touch.touchId.ReadValue());
            touchStartTime = Time.time;
            touchStartPos = screenPos;
            isTouchHolding = false;
            isTouchDragging = false;
            return null;
        }

        if (touchStartedOnUI)
            return null;

        // 2 - Continuous touch
        if (touch.press.isPressed)
        {
            // already counted as touch or drag, wait for release
            if (isTouchDragging)
                return null;

            // Drag only over the treshold
            if (!isTouchHolding && (screenPos - touchStartPos).sqrMagnitude > dragThresholdPixels * dragThresholdPixels)
            {
                isTouchDragging = true;
                pendingTapConstId = null; // Unset pending taps
                return null;
            }

            if (Time.time - touchStartTime >= holdThreshold)
            {
                isTouchHolding = true;
                pendingTapConstId = null; // Unset pending taps

                if (!TryScreenToWorld(screenPos, out Vector2 worldPos))
                    return null;

                Collider2D[] hits = Physics2D.OverlapCircleAll(worldPos, touchHitRadius);

                // advanceCycle: try to avoid collision with polygons, TBD
                Collider2D priorityHit = GetPriorityHit(hits, usePolygons: true, advanceCycle: false);
                if (priorityHit == null)
                    return null;

                string objName = priorityHit.gameObject.name;

                //CmdMapper.ScreenSide side = screenPos.x < Screen.width * 0.5f
                //                          ? CmdMapper.ScreenSide.Left : CmdMapper.ScreenSide.Right;
                CmdMapper.ScreenSide side = screenPos.y < Screen.height * 0.5f
                                          ? CmdMapper.ScreenSide.Top : CmdMapper.ScreenSide.Bottom;
                tooltip.enable(false, 0);
                tooltip.enable(false, 1);

                if (IsSkyObject(objName))
                {
                    HandleSkyObjectHit(objName, side);
                    return null;
                }

                if (objName.StartsWith(GameConst.polyPrefix))
                {
                    string constId = objName.Split(GameConst.prefix)[1];
                    return HandleConstellationHover(constId, side);
                }
            }
            return null;
        }

        // Release touch
        if (touch.press.wasReleasedThisFrame)
        {
            // release after a drag, do nothing
            if (isTouchDragging)
            {
                isTouchDragging = false;
                return null;
            }

            // release after a hold
            if (isTouchHolding)
            {
                tooltip.enable(false, 0);
                tooltip.enable(false, 1);
                isTouchHolding = false;
                return null;
            }

            // release after a (short) touch : a tap
            Vector2 worldPos = mainCamera.ScreenToWorldPoint(screenPos);
            Collider2D[] hits = Physics2D.OverlapCircleAll(worldPos, touchHitRadius);
            Collider2D priorityHit = GetPriorityHit(hits, usePolygons: true, advanceCycle: true);

            if (priorityHit == null)
                return null;

            string objName = priorityHit.gameObject.name;

            if (objName.StartsWith(GameConst.polyPrefix))
            {
                string constId = objName.Split(GameConst.prefix)[1];

                // timer for double tap
                if (pendingTapConstId != null && Time.time - lastTapTime <= doubleTapWindow)
                {
                    HideConstellation(pendingTapConstId);
                    pendingTapConstId = null;
                }
                else
                {
                    // waiting for 2nd tap
                    pendingTapConstId = constId;
                    lastTapTime = Time.time;
                }
            }
        }

        return null;
    }
#endif
    #endregion

    #region Input_Functions

    // First priority to points (CircleCollider2D).
    // else use PolygonCollider2D or EdgeCollider2D
    private Collider2D GetPriorityHit(Collider2D[] hits, bool usePolygons, bool advanceCycle = true)
    {
        if (hits == null || hits.Length == 0)
            return null;

        // Points
        foreach (Collider2D col in hits)
        {
            if (col is CircleCollider2D)
                return col;
        }

        // Lines
        if (!usePolygons)
        {
            foreach (Collider2D col in hits)
            {
                if (col is EdgeCollider2D)
                    return col;
            }
            return null;
        }
#if !USE_POLY
        return null; //safe escape
#else
        //Polygons
        Collider2D bestPoly = null;
        int lowestOrder = int.MaxValue;

        foreach (Collider2D col in hits)
        {
            if (col is PolygonCollider2D)
            {
                // if not found, order set to 0
                polygonOrder.TryGetValue(col, out int order);

                if (order < lowestOrder)
                {
                    lowestOrder = order;
                    bestPoly = col;
                }
            }
        }

        //mouse continuously hover, TBD
        // Lower the polygon priority in the dictionary
        if (bestPoly != null && advanceCycle)
        {
            polygonOrder[bestPoly] = ++selectionCounter;
        }
        return bestPoly;
#endif
    }

    private bool IsSkyObject(string objName)
    {
        return objName.StartsWith(GameConst.starPrefix) || objName.StartsWith(GameConst.planetPrefix);
    }

    private void HandleSkyObjectHit(string objName, CmdMapper.ScreenSide side = CmdMapper.ScreenSide.None)
    {
        uint starId = uint.Parse(objName.Split(GameConst.prefix)[1]);

        if (!starGenerator.database.pointDict.TryGetValue(starId, out SkyObject point))
            return;

        switch (point)
        {
            case Star star:
                if (star.mainStar)
                {
                    ShowStarTooltip(ref star, side, star.binCount);
                }

                if (star.binCount == 1)
                {
                    //2nd star
                    Star star2 = starGenerator.database.pointDict[star.idsBins[0]] as Star;
                    if (star2 != null)
                        Show2ndStarTooltip(ref star2, side, star2.binCount, star.name);
                }
                break;

            case Planet planet:
                ShowPlanetTooltip(ref planet, side);
                break;
        }
    }

    private string HandleConstellationHover(string constId, CmdMapper.ScreenSide side = CmdMapper.ScreenSide.None)
    {
        if (!starGenerator.skyRevealed && !starGenerator.visibleConstellations.Contains(constId))
            return null;

        if (starGenerator.database.constellationDict.TryGetValue(constId, out var constData))
        {
            string fullName = currentLanguage == AppLanguage.Italian ? constData.itaName : constData.engName;
            ShowTooltip(fullName, side, true);
        }
        else
        {
            CustomLogger.Log($"[DB] costellazione mancante: {constId}");
            return null;
        }

        return constId;
    }

    private void RevealAndOpenConstellation(string constId)
    {
        if (!starGenerator.visibleConstellations.Contains(constId))
        {
            starGenerator.RevealConstellation(constId);
        }
#if EXTENDED_BUILD
        // Call level 2 details (TODO)
        OpenDetailsPanel(constId, "Constellation");
#endif
    }

    private void HideConstellation(string constId)
    {
        if (starGenerator.visibleConstellations.Contains(constId))
        {
            starGenerator.HideConstellation(constId);
        }
    }

#endregion

    // --- UTILITY METHODS ---
    private void ShowStarTooltip(ref Star obj, CmdMapper.ScreenSide side, byte count, bool isMain = true, bool sameName = false)
    {
        static string AssignLetter(bool isMain, byte binCount)
        {
            return isMain ? (binCount > 0 ? "A" : "") : "B";
        }

        string pointName = obj.name;
        if (string.IsNullOrEmpty(obj.name))
            pointName = AssignLetter(isMain, count); //overwrite null string
        else
        {
            if (sameName) //tag each star
                pointName += " " + AssignLetter(isMain, count);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD //development build only when builds
        //add id to catch quick an draw missing lines in development
        Star ss = obj as Star;
        if (ss != null)
        {
            pointName += "_" + ss.hr.ToString(); //use hr to faster check lines 
        }
#endif
        string textToShow = pointName + "\n" + GameConst.MagLabel + obj.mag.ToString("0.00") + "\n" + (obj.dist * UniversalConst.PC_TO_LYEAR).ToString("0.00");
        textToShow += GameConst.LightYearLabel;

        ShowTooltip(textToShow, side, false, !isMain);
    }

    private void ShowPlanetTooltip(ref Planet obj, CmdMapper.ScreenSide side = CmdMapper.ScreenSide.None)
    {
        string pointName = obj.name;
        string textToShow = pointName + "\nm " + obj.mag.ToString("0.00") + "\n" + (obj.dist).ToString("0.00");

        if (currentLanguage == AppLanguage.Italian)
            textToShow += " U.A.";
        else
            textToShow += " AU";

        ShowTooltip(textToShow, side, false, false);
    }

    private void Show2ndStarTooltip(ref Star star, CmdMapper.ScreenSide side, byte count, string mainName)
    {
        ShowStarTooltip(ref star, side, count, false, mainName == star.name);
    }

    private void ShowTooltip(string textToShow, CmdMapper.ScreenSide side, bool isConstellation = false, bool isBinary = false)
    {
        byte index = isBinary ? (byte)1 : (byte)0;
        tooltip.setFontSize(isConstellation, side);
        tooltip.setText(textToShow, index, side);
        tooltip.enable(true, index, side);
    }

    // Detail panel function TODO
    public void OpenDetailsPanel(string targetId, string targetType)
    {
        // targetType can be "Star" or "Constellation"
        //CustomLogger.Log($"[PLACEHOLDER] Apertura pannello dettagli per: {targetType} con ID: {targetId}");

        // TODO: more detailed panels
    }

    public void SetCurrentLanguage(AppLanguage language)
    {
        currentLanguage = language;
        validator.currentLanguage = language;
    }

    public void UpdateGameUI()
    {
        //beomed useless here
        //float rotationH = skyContainer.SkyRotationUTC; //gives delta between current and UTC (+ sky rotation)

        DateTime currentDate = validator?.GetDate() ?? DateTime.UtcNow;
        //using AddHours make the object a TimeSpan, so the new format is needed
        //UTC_Text.text = currentDate.AddHours(rotationH).TimeOfDay.ToString(@"hh\:mm\:ss") + " UTC";
        UTC_Text.text = currentDate.TimeOfDay.ToString(@"hh\:mm\:ss") + " UTC";

#if UNITY_EDITOR
        LST_Text.text = "LST: " + TimeSpan.FromHours(skyContainer.SkyRotationLST).ToString(@"hh\:mm\:ss");
        float degRotation = skyContainer.SkyRotationUTC * 15f;
        //LST_Text.text = "ROT " + degRotation.ToString("F2") + "°";
#else
        LST_Text.gameObject.SetActive(false);
#endif

        //if (currentLanguage == AppLanguage.Italian)
        //    upperText.text += " UTC";
        //else
        //    upperText.text += " UTC";

        /*ParseExact(
                               "ddd, dd MMM yyyy HH:mm:ss 'GMT'",
                               CultureInfo.InvariantCulture.DateTimeFormat,
                               DateTimeStyles.AssumeUniversal);*/
        string bottomText;
        bool ita = currentLanguage == AppLanguage.Italian;

        if (ita)
            bottomText = "Costellazioni trovate ";
        else
            bottomText = "Found constellations ";

        bottomText += starGenerator.totalVisibleConst.ToString() + "/" + starGenerator.totalConstellations.ToString();

        if (ita)
            bottomText += " - Stelle: ";
        else
            bottomText += " - Stars :";

        bottomText += starGenerator.totalVisibleStars.ToString();

        if (ita)
            bottomText += "\nISTRUZIONI: ";
        else
            bottomText += "\nINSTRUCTIONS: ";
        bottomText += " TAB";

        updateBottomText.Invoke(bottomText);
    }
}