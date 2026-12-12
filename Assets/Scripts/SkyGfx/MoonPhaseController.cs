using MoonPhase;
using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class MoonPhaseSpriteController : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Serializable]
    public struct PhaseSpriteEntry
    {
        public MoonPhaseType phase;
        public Sprite sprite;
    }

    [Header("Target Visuali (opzionali)")]
    [SerializeField] private SpriteRenderer worldSpriteRenderer;
    [SerializeField] private Image uiImage;

    [Header("Dipendenze")]
    [SerializeField] private DateValidator dateValidator;
    [SerializeField] private LocationValidator locValidator;

    [Header("Tooltip")]
    [SerializeField] private GameObject tooltipRoot;
    [SerializeField] private TMP_Text tooltipLabel; // In

    [Header("Sprite per Fase (ordine 0..7)")]
    [Tooltip("Se popolato (8 elementi), usa questi sprite per l'emisfero Nord.")]
    [SerializeField] private Sprite[] northernPhaseSprites = new Sprite[8];
    //Southern view mirrors the northern view

    private MoonPhase.MoonPhase.PhaseResult _lastPhaseResult;

    private void Start()
    {
        OnEnable();
    }

    private void Awake()
    {
        if (tooltipRoot != null)
            tooltipRoot.SetActive(false);
    }

    private void OnEnable()
    {
        if (dateValidator != null)
            dateValidator.OnDateSuccessfullyValidated += HandleDateSuccessfullyValidated;

        if (locValidator != null)
            locValidator.OnLocSuccessfullyValidated += HandleDateSuccessfullyValidated;

        ApplyCurrentPhase();
    }

    private void OnDisable()
    {
        if (dateValidator != null)
            dateValidator.OnDateSuccessfullyValidated -= HandleDateSuccessfullyValidated;

        if (locValidator != null)
            locValidator.OnLocSuccessfullyValidated -= HandleDateSuccessfullyValidated;
    }

    private void Update()
    {
        //TBD no need
    }

    private void HandleDateSuccessfullyValidated()
    {
        HemisphereSide hemisphere = GetHemisphereSide();
        MoonPhase.MoonPhase.PhaseResult result = MoonPhase.MoonPhase.Calculate(dateValidator.validatedDate, hemisphere);
        ApplySpriteForPhase(result.PhaseIndex, result.Hemisphere);
    }

    public MoonPhase.MoonPhase.PhaseResult ApplyCurrentPhase()
    {
        HemisphereSide hemisphere = GetHemisphereSide();
        MoonPhase.MoonPhase.PhaseResult result = MoonPhase.MoonPhase.UtcNow(hemisphere);
        ApplyResult(result);
        return result;
    }

    public MoonPhase.MoonPhase.PhaseResult ApplyPhaseFromJ2000Days(double daysFromJ2000)
    {
        HemisphereSide hemisphere = GetHemisphereSide();
        MoonPhase.MoonPhase.PhaseResult result = MoonPhase.MoonPhase.CalculateFromJ2000Days(daysFromJ2000, hemisphere);
        ApplyResult(result);
        return result;
    }

    public void ApplySpriteForPhase(int phaseIndex, HemisphereSide targetHemisphere)
    {
        Sprite selected = ResolveSprite(phaseIndex, targetHemisphere);
        if (selected == null)
            return;

        if (worldSpriteRenderer != null)
            worldSpriteRenderer.sprite = selected;

        if (uiImage != null)
            uiImage.sprite = selected;
    }

    private void ApplyResult(MoonPhase.MoonPhase.PhaseResult result)
    {
        _lastPhaseResult = result;
        ApplySpriteForPhase(result.PhaseIndex, result.Hemisphere);

        if (tooltipRoot != null && tooltipRoot.activeSelf)
            UpdateTooltipText();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (tooltipRoot == null)
            return;

        if (_lastPhaseResult == null)
            ApplyCurrentPhase();

        UpdateTooltipText();
        tooltipRoot.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (tooltipRoot != null)
            tooltipRoot.SetActive(false);
    }

    private void UpdateTooltipText()
    {
        if (tooltipLabel == null || _lastPhaseResult == null)
            return;

        tooltipLabel.text = MoonPhase.MoonPhase.FormatPhaseName(_lastPhaseResult.PhaseType);
    }

    private HemisphereSide GetHemisphereSide()
    {
        float latitude = locValidator?.currentLatitude ?? 0f;
        if (latitude >= 0f)
            return HemisphereSide.Northern;
        else
            return HemisphereSide.Southern;
    }

    private Sprite ResolveSprite(int phaseIndex, HemisphereSide targetHemisphere)
    {
        if (phaseIndex < 0 || phaseIndex > 7)
            return null;

        if (northernPhaseSprites != null && northernPhaseSprites.Length == 8)
        {
            // mirror the index to reflect southern hemisphere perspective
            int effectiveIndex = targetHemisphere == HemisphereSide.Southern
                ? (8 - phaseIndex) % 8
                : phaseIndex;

            return northernPhaseSprites[effectiveIndex];
        }

        return null;
    }
}