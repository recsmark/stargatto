using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class BtnDetector : MonoBehaviour, IPointerClickHandler
{
    [Tooltip("Il pannello figlio che viene aperto dal bottone.")]
    private GameObject targetPanel;

    [Tooltip("Passa true se click da mouse, false se touch (all'apertura).")]
    public UnityEvent<bool> onClickWithSource;

    [Tooltip("Passa false quando il panel si apre (nasconde l'altro bottone) e true quando si chiude (lo riattiva).")]
    public UnityEvent<bool> onOtherButtonActive;

    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();

        foreach (Transform child in transform)
        {
            if (child.TryGetComponent<Image>(out _))
            {
                targetPanel = child.gameObject;
                break;
            }
        }
    }

    public void OnPointerClick(PointerEventData eventData = null)
    {
        // Check if button is enabled
        if (_button != null && !_button.interactable)
            return;

        bool isMouse = eventData == null || IsMouseEvent(eventData);

        //Check if child panel is already opened
        if (targetPanel != null && targetPanel.activeInHierarchy)
        {
            if (eventData == null || IsClickOnPanel(eventData))
            {
                targetPanel.SetActive(false);
                onOtherButtonActive?.Invoke(true);
            }
            return;
        }

        // otherwise is closed
        if (targetPanel != null)
            targetPanel.SetActive(true);

        if (eventData != null)
            onClickWithSource?.Invoke(isMouse);

        onOtherButtonActive?.Invoke(false);
    }

    private static bool IsMouseEvent(PointerEventData eventData)
    {
#if ENABLE_INPUT_SYSTEM
        if (eventData is ExtendedPointerEventData ext)
        {
            if (ext.device is Touchscreen) return false;
            if (ext.device is Mouse) return true;
        }
#endif
        // Fallback for old Input Manager:
        // pointerId < 0 = mouse (-1 left, -2 right), >= 0 = touch
        return eventData.pointerId < 0;
    }

    private bool IsClickOnPanel(PointerEventData eventData)
    {
        GameObject hitObj = eventData.pointerCurrentRaycast.gameObject;
        if (hitObj == null)
            return false;

        return hitObj == targetPanel || hitObj.transform.IsChildOf(targetPanel.transform);
    }
}
