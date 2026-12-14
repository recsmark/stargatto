using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class CameraController : MonoBehaviour
{
    public enum InputMode
    {
        Desktop,
        Touch
    }

    [Header("Movement Settings")]
    public float panSpeed = 20f;         // (W, A, S, D)
    public float zoomSpeed = 10f;        // (C, X)
    public float wheelSpeed = 5f;       // Mouse Wheel
    //Rotation Q, E in skyContainer

    [Header("Touch Settings")]
    public float touchPanSensitivity = 1f;
    public float pinchZoomSensitivity = 0.05f;
    public float doubleTapMaxDelay = 0.3f;
    public float tapMaxMoveDistance = 20f;

    [Header("Zoom Limits")]
    public float minZoom = 2f;
    public float maxZoom = 150f;

    [Header("References")]
    public StarContainer skyContainer;

    private Camera cam;

    // Reset vars
    private Vector3 initialPosition;
    private float initialZoom;

    private Vector3 dragOrigin = new Vector3(0f, 0f, 0f);
    private bool isWheelDragging;

    // Dynamic input mode and touch gesture state
    public InputMode CurrentInputMode { get; private set; } = InputMode.Desktop;
    private bool trackingTap;
#if UNITY_WEBGL
    private float lastTapTime = -10f;
    private Vector2 tapStartPos;
#endif

    private void OnEnable()
    {
        // Enable EnhancedTouch so Touch.activeTouches works on WebGL mobile browsers
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        // Reset transient drag/tap state when disabled
        isWheelDragging = false;
#if UNITY_WEBGL
        trackingTap = false;
#endif
        EnhancedTouchSupport.Disable();
    }

    void Start()
    {
        cam = GetComponent<Camera>();

        //2D set
        cam.orthographic = true;
        transform.position = new Vector3(0f, 0f, -10f);

        if (skyContainer != null)
        {
            InitSpace();
        }
    }

    void Update()
    {
        // Detect dynamically whether touch or desktop (mouse/keyboard) input is being used
        UpdateInputMode();

#if UNITY_WEBGL
        if (CurrentInputMode == InputMode.Touch)
        {
            UpdateTouchControls();
            return;
        }
#endif
        UpdateDesktopControls();
    }

    private void UpdateInputMode()
    {
        // Switch to Touch mode as soon as an active touch is present
        if (Touch.activeTouches.Count > 0)
        {
            CurrentInputMode = InputMode.Touch;
            return;
        }

        var kb = Keyboard.current;
        var mouse = Mouse.current;

        bool hasKeyboardActivity = kb != null && kb.anyKey.wasPressedThisFrame;
        bool hasMouseActivity = mouse != null && (
            mouse.leftButton.wasPressedThisFrame ||
            mouse.rightButton.wasPressedThisFrame ||
            mouse.middleButton.wasPressedThisFrame ||
            mouse.scroll.ReadValue().sqrMagnitude > 0.0001f ||
            mouse.delta.ReadValue().sqrMagnitude > 0.01f
        );

        // Switch back to Desktop mode when mouse or keyboard input occurs
        if (hasKeyboardActivity || hasMouseActivity)
        {
            CurrentInputMode = InputMode.Desktop;
        }
    }

    private bool TryScreenToWorld(Vector2 screenPos, out Vector2 worldPos)
    {
        if (!float.IsFinite(screenPos.x) || !float.IsFinite(screenPos.y))
        {
            worldPos = Vector2.zero;
            return false;
        }

        // cursor out of window
        if (screenPos.x < 0 || screenPos.x > Screen.width || screenPos.y < 0 || screenPos.y > Screen.height)
        {
            worldPos = Vector2.zero;
            return false;
        }

        // manage Z distance in 2D
        float zDist = cam.orthographic ? cam.nearClipPlane : Mathf.Abs(cam.transform.position.z);
        //CustomLogger.Log($"pos={cam.transform.position} | near={cam.nearClipPlane} | far={cam.farClipPlane} | zDist={zDist} | screenPos={screenPos}");
        Vector3 world3D = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));

        worldPos = new Vector2(world3D.x, world3D.y);
        return true;
    }

    private void UpdateDesktopControls()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        // MOUSE
        //save wheel scroll
        float scrollInput = mouse != null ? mouse.scroll.ReadValue().y : 0f;

        bool IsMouseUsedThisFrame(Mouse mouse)
        {
            return mouse.delta.ReadValue().sqrMagnitude > 0.001f
                || mouse.scroll.ReadValue().sqrMagnitude > 0.001f
                || mouse.leftButton.isPressed
                || mouse.rightButton.isPressed
                || mouse.middleButton.isPressed
                || mouse.middleButton.wasReleasedThisFrame;
        }

        if (IsMouseUsedThisFrame(mouse))
        {
            // release management
            if (mouse.middleButton.wasReleasedThisFrame || !mouse.middleButton.isPressed)
            {
                isWheelDragging = false;
            }

            Vector2 pointerPos = mouse.position.ReadValue();
            if (TryScreenToWorld(pointerPos, out Vector2 worldPos))
            {
                if (mouse.middleButton.wasPressedThisFrame)
                {
                    //save cursor position
                    dragOrigin = worldPos;
                    isWheelDragging = true;
                }

                // Added panning with mouse wheel click
                if (mouse.middleButton.isPressed && isWheelDragging)
                {
                    Vector3 worldDelta = new Vector3(dragOrigin.x - worldPos.x, dragOrigin.y - worldPos.y, 0f);
                    transform.position += worldDelta;

                    // Re-sample world point after moving camera so drag stays 1:1
                    if (TryScreenToWorld(pointerPos, out Vector2 newOrigin))
                    {
                        dragOrigin = newOrigin;
                    }
                }
            }
        }

        // KEYBOARD
        // --- 1. PANNING (W, A, S, D) ---
        float moveX = 0f;
        float moveY = 0f;

        //better maintain arrows to navigate input for now
        if (kb != null)
        {
            if (kb.wKey.isPressed) moveY += 1f;
            if (kb.sKey.isPressed) moveY -= 1f;
            if (kb.aKey.isPressed) moveX -= 1f;
            if (kb.dKey.isPressed) moveX += 1f;
        }

        // Normalizing so diagonal not greater than pure x or y speed
        Vector3 moveDirection = new Vector3(moveX, moveY, 0f).normalized;


        if (moveDirection.sqrMagnitude > 0)
        {
            transform.Translate(panSpeed * Time.deltaTime * moveDirection, Space.World);
        }

        bool rotQ = kb != null && kb.qKey.isPressed;
        bool rotE = kb != null && kb.eKey.isPressed;
        bool zoomC = kb != null && kb.cKey.isPressed;
        bool zoomX = kb != null && kb.xKey.isPressed;
        bool resetR = kb != null && kb.rKey.wasPressedThisFrame;

        // --- 2. SKY ROTATION (Q, E) around Z (Vector3.forward) ---
        //adding else, do not get rotation when translation active)
        if (rotQ || rotE)
        {
            if (skyContainer != null)
            {
                if (rotQ) // ACW
                    skyContainer.ApplyRotation(Time.deltaTime, false); //could be applied any speed as third argument
                if (rotE) // ACW
                    skyContainer.ApplyRotation(-Time.deltaTime, false); //could be applied any speed as third argument
            }
        }
        else if (scrollInput != 0f || // ---3.ZOOM(Mouse Wheel or keyboard)-- -
                 zoomC ||
                 zoomX)
        {
            if (scrollInput != 0f)
            {
                //cam.orthographicSize -= Mathf.Sign(scrollInput) * wheelSpeed; // * Time.deltaTime;
                float step = Mathf.Sign(scrollInput) * wheelSpeed;
                cam.orthographicSize -= step;
                //CustomLogger.Log($"scrollInput={scrollInput}, step={step}, newSize={cam.orthographicSize}");
            }
            else if (zoomC || zoomX)
            {
                // --- 3.ZOOM(C, X) ---
                if (zoomC)
                    cam.orthographicSize -= zoomSpeed * Time.deltaTime;
                if (zoomX)
                    cam.orthographicSize += zoomSpeed * Time.deltaTime;
            }

            // Zoom limit
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
            return;
        }
        // --- 4. RESET (R) ---
        else if (resetR)
        {
            ResetCamera();
        }
    }

#if UNITY_WEBGL
    private void UpdateTouchControls()
    {
        var activeTouches = Touch.activeTouches;

        // Two-finger pinch zoom
        if (activeTouches.Count >= 2)
        {
            var t0 = activeTouches[0];
            var t1 = activeTouches[1];

            bool t0Valid = t0.phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                       t0.phase == UnityEngine.InputSystem.TouchPhase.Stationary;
            bool t1Valid = t1.phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                           t1.phase == UnityEngine.InputSystem.TouchPhase.Stationary;
            if (t0Valid && t1Valid)
            {
                trackingTap = false;

                Vector2 prevPos0 = t0.screenPosition - t0.delta;
                Vector2 prevPos1 = t1.screenPosition - t1.delta;

                float currentDistance = Vector2.Distance(t0.screenPosition, t1.screenPosition);
                float previousDistance = Vector2.Distance(prevPos0, prevPos1);
                float pinchDelta = currentDistance - previousDistance;

                // Spreading fingers zooms in (smaller orthographicSize); pinching zooms out
                cam.orthographicSize -= pinchDelta * pinchZoomSensitivity;
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
                return;
            }
        }

        // Single-finger drag and double-tap reset
        if (activeTouches.Count == 1)
        {
            var touch = activeTouches[0];

            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                tapStartPos = touch.screenPosition;
                trackingTap = true;
            }
            else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved && touch.delta != Vector2.zero)
            {
                // Pan camera opposite to finger movement so the scene follows the finger
                Vector3 worldPrev = cam.ScreenToWorldPoint(new Vector3(
                    touch.screenPosition.x - touch.delta.x,
                    touch.screenPosition.y - touch.delta.y,
                    -transform.position.z));
                Vector3 worldCurr = cam.ScreenToWorldPoint(new Vector3(
                    touch.screenPosition.x,
                    touch.screenPosition.y,
                    -transform.position.z));

                transform.position += (worldPrev - worldCurr) * touchPanSensitivity;

                if (Vector2.Distance(touch.screenPosition, tapStartPos) > tapMaxMoveDistance)
                {
                    trackingTap = false;
                }
            }
            else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended)
            {
                if (trackingTap && Vector2.Distance(touch.screenPosition, tapStartPos) <= tapMaxMoveDistance)
                {
                    // Detect double tap to trigger camera reset on touch devices
                    if (Time.unscaledTime - lastTapTime <= doubleTapMaxDelay)
                    {
                        //ResetCamera();
                        lastTapTime = -10f;
                    }
                    else
                    {
                        lastTapTime = Time.unscaledTime;
                    }
                }
                trackingTap = false;
            }
        }
        else
        {
            trackingTap = false;
        }
    }
#endif
    public void ResetCamera()
    {
        transform.position = initialPosition;
        cam.orthographicSize = initialZoom;

        if (skyContainer != null)
        {
            skyContainer.ApplyReset();
        }
    }

    void InitSpace()
    {
        // Save state for reset (R)
        initialPosition = transform.position;
        initialZoom = cam.orthographicSize;

        skyContainer.Initialize();
    }
}