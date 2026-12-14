using TMPro; // Needed TextMeshPro
using UnityEngine;
using CmdMapper; //ScreenSide

public class StarPanel : MonoBehaviour
{
    [Header("Properties")]
    [Tooltip("Cursor offset")]
    public Vector2 offset;

    [Tooltip("TooltipText")]
    public TextMeshProUGUI label;

    private Vector2 defaultSize;
    private bool savedDefaultSizes;
    private const float delta = 100f; // Margine totale in pixel schermo

    private ScreenSide _inputSide = ScreenSide.None;
    private ScreenSide inputSide
    {
        get => _inputSide;
        set
        {
            _inputSide = value;
        }
    }

    private void Start()
    {
        inputSide = ScreenSide.None;
    }

    public float width
    {
        get { return GetComponent<RectTransform>().rect.width; }
    }

    public float height
    {
        get { return GetComponent<RectTransform>().rect.height; }
    }

    public Vector2 position
    {
        get { return transform.position; }
        set { transform.position = value; }
    }

    public void setMainPosition()
    {
#if UNITY_WEBGL
        if (inputSide != ScreenSide.None)
            setPositionFromTouch();
        else
#endif
            setPositionFromMouse();
    }

    public void setSecondaryPosition()
    {
#if UNITY_WEBGL
        if (inputSide != ScreenSide.None)
            setPositionFromTouch(false);
        else
#endif
            setPositionFromMouse(false);
    }

#if UNITY_WEBGL
    public void overrideSide(ScreenSide side)
    {
        inputSide = side;
    }

    private void setPositionFromTouch(bool main = true)
    {
        //move on the border, mouse vs finger!
        RectTransform rt = GetComponent<RectTransform>();
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        rt.pivot = new Vector2(0.5f, 0.5f);

        // Salva le dimensioni originali al primo utilizzo
        if (!savedDefaultSizes && rt.rect.width > 0f && rt.rect.height > 0f)
        {
            defaultSize = rt.rect.size;
            savedDefaultSizes = true;
        }

        float scaleX = rt.lossyScale.x > 0f ? rt.lossyScale.x : 1f;
        float scaleY = rt.lossyScale.y > 0f ? rt.lossyScale.y : 1f;

        bool isTopOrBottom = inputSide == ScreenSide.Top || inputSide == ScreenSide.Bottom;
        bool isLeftOrRight = inputSide == ScreenSide.Left || inputSide == ScreenSide.Right;

        float targetWidth = isTopOrBottom
                ? (Screen.width - delta) / scaleX
                : (savedDefaultSizes ? defaultSize.x : rt.rect.width);

        float targetHeight = isLeftOrRight
            ? (Screen.height - delta) / scaleY
            : (savedDefaultSizes ? defaultSize.y : rt.rect.height);

        rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);
        rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetHeight);

        // update layout
        Canvas.ForceUpdateCanvases();

        float halfHeight = rt.rect.height * 0.5f * scaleY;
        float halfWidth = rt.rect.height * 0.5f * scaleX;

        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.5f;

        switch (inputSide)
        {
            case (ScreenSide.Bottom):
                y = delta + halfHeight;
                break;
            case (ScreenSide.Top):
                y = Screen.height - delta - halfHeight;
                break;
            case (ScreenSide.Left):
                x = Screen.width - halfWidth;
                break;
            case (ScreenSide.Right):
                x = halfWidth;
                break;
            default:
                break;
        }

        transform.position = new Vector2(x, y);

        //force label to adapt the mobile version
        if (label != null)
        {
            float textPadding = 30f; 
            RectTransform textRt = label.rectTransform;

            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.anchoredPosition = Vector2.zero;

            textRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0f, targetWidth - textPadding));
            textRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0f, targetHeight - textPadding));

            label.ForceMeshUpdate();
        }
    }
#else
    public void overrideSide(ScreenSide side) {}
#endif

    private void setPositionFromMouse(bool main = true)
    {
        RectTransform rect = GetComponent<RectTransform>();
        Vector2 mouse = Input.mousePosition;
        //Vector2 dynamicPivot = new Vector2(0.5f, offset.y > 0 ? 0f : 1f); //to manage correct positioning
        //rect.pivot = dynamicPivot;

        //adjusting for screen scale, from UI units in real pixel
        float w = width * transform.lossyScale.x;
        float h = height * transform.lossyScale.y;

        //local function (C#) instead of lambda (from C++)
        //does not allocate other memory
        void AssignPivot(ref float pivot, ref float currOffset)
        {
            if (currOffset > 0)
                pivot = 0f;
            else if (currOffset < 0)
                pivot = 1f;
        }

        // Base pivot from offset (Y)
        float pivotY = 0.5f;
        float currOffsetY = offset.y;
        AssignPivot(ref pivotY, ref currOffsetY);

        // Base pivot from offset (X)
        float pivotX = 0.5f;
        float currOffsetX = offset.x;
        AssignPivot(ref pivotX, ref currOffsetX);

        // calc expected corner positions, then adjust pivots to avoid overlap
        float expectedTop = mouse.y + currOffsetY + h * (1 - pivotY);
        float expectedBottom = mouse.y + currOffsetY - h * pivotY;
        float expectedRight = mouse.x + currOffsetX + w * (1 - pivotX);
        float expectedLeft = mouse.x + currOffsetX - w * pivotX;

        //local function (C#) instead of lambda (from C++)
        //does not allocate other memory
        void AdjustPivot(ref float pivot, ref float currOffset,
                         float max, float min, float screenLimit,
                         float origOffset, float size)
        {
            if (pivot == 0.5f)
                return; //Ok

            if (pivot == 0f && max > screenLimit)
            {
                pivot = 1f;
                currOffset = -Mathf.Abs(origOffset + size);
            }
            else if (pivot == 1f && min < 0)
            {
                pivot = 0f;
                currOffset = Mathf.Abs(origOffset + size);
            }
        }

        // Adjust pivots, then apply
        AdjustPivot(ref pivotY, ref currOffsetY, expectedTop, expectedBottom, Screen.height, offset.y, !main ? h : 0f);
        AdjustPivot(ref pivotX, ref currOffsetX, expectedRight, expectedLeft, Screen.width, offset.x, !main ? w : 0f);
        rect.pivot = new Vector2(pivotX, pivotY);

        // Clamp and lock to the border if needed
        Vector2 desiredPosition = new Vector2(mouse.x + currOffsetX, mouse.y + currOffsetY);

        float ClampPosition(float pivot, float position, float size, float screenSize)
        {
            float minPos = size * pivot;
            float maxPos = screenSize - (size * (1f - pivot));
            return Mathf.Clamp(position, minPos, maxPos);
        }

        float clampedX = ClampPosition(pivotX, desiredPosition.x, w, Screen.width);
        float clampedY = ClampPosition(pivotY, desiredPosition.y, h, Screen.height);

        transform.position = new Vector2(clampedX, clampedY);
    }
}