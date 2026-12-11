using System;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Camera))]
public class CameraController3D : MonoBehaviour
{
    [Header("Piano di riferimento")]
    public GridPlane refPlane;
    //extend refPlane as a mathematical infinite object instead using its finite collider
    private Plane MathPlane => refPlane != null
    ? refPlane.MathPlane
    : new Plane(Vector3.up, Vector3.zero);

    [Header("Impostazioni Velocità")]
    public float panSpeed = 20f;          // (W, A, S, D, Q, E)
    public float zoomSpeed = 20f;         // (C, X)
    public float scrollZoomSpeed = 50f;   // Mouse wheel speed
    public float keyboardRotationSpeed = 60f; // [deg/sec]

    [Header("Limiti Zoom (FOV)")]
    public float minFOV = 5f;
    public float maxFOV = 90f;

    private Vector3 targetPoint = Vector3.zero;
    private bool isPanningOnPlane = false;
    private Vector3 planeDragOrigin;
    private Vector3 lastMousePos;
    private Camera cam;
    public event Action OnReset;

    // Reset vars
    private Quaternion initialCamRotation;
    private Vector3 initialCamPosition;
    private Vector3 initialTargetPoint;
    private float initialFOV;

    void Start()
    {
        cam = GetComponent<Camera>();

        initialCamPosition = transform.position;
        initialCamRotation = transform.rotation;
        initialTargetPoint = targetPoint;
        initialFOV = cam.fieldOfView;
    }
#if EXTENDED_BUILD || UNITY_EDITOR
    void Update()
    {
        HandleMovement();
        HandlePlanePan();
        HandleRotation();
        HandleZoom();
        HandleReset();
    }

    private void HandleMovement()
    {
        float forwardInput = 0f;
        float rightInput = 0f;
        float upInput = 0f;

        if (Input.GetKey(KeyCode.W)) forwardInput += 1f;
        if (Input.GetKey(KeyCode.S)) forwardInput -= 1f;
        if (Input.GetKey(KeyCode.D)) rightInput += 1f;
        if (Input.GetKey(KeyCode.A)) rightInput -= 1f;
        if (Input.GetKey(KeyCode.E)) upInput -= 1f;
        if (Input.GetKey(KeyCode.Q)) upInput += 1f;

        if (forwardInput == 0f && rightInput == 0f && upInput == 0f)
            return;

        Vector3 planeNormal = refPlane != null ? refPlane.PlaneNormal : Vector3.up;
        Vector3 forwardOnPlane = Vector3.ProjectOnPlane(transform.forward, planeNormal);
        if (forwardOnPlane.sqrMagnitude < 0.0001f)
        {
            // Fallback if camera is perpendicular of a plane
            forwardOnPlane = Vector3.ProjectOnPlane(transform.up, planeNormal);
        }
        forwardOnPlane.Normalize();
        Vector3 rightOnPlane = Vector3.ProjectOnPlane(transform.right, planeNormal).normalized;

        Vector3 moveDirection = (forwardOnPlane * forwardInput)
                              + (rightOnPlane * rightInput)
                              + (planeNormal * upInput);

        if (moveDirection.sqrMagnitude > 0f)
        {
            Vector3 delta = moveDirection.normalized * panSpeed * Time.deltaTime;
            transform.position += delta;
            targetPoint += delta; // also move rotation pivot
        }
    }

    private void HandleRotation()
    {
        if (IsPointerOverUI())
            return;

        //Avoid conflicts with left mouse button using right only
        float rotX = 0f;
        float rotY = 0f;
        const int mouseRotationCmd = CmdMapper.MouseButton.MOUSE_RIGHT;

        if (Input.GetMouseButtonDown(mouseRotationCmd))
        {
            lastMousePos = Input.mousePosition;
        }

        if (Input.GetMouseButton(mouseRotationCmd))
        {
            Vector3 mouseDelta = Input.mousePosition - lastMousePos;
            lastMousePos = Input.mousePosition;
            float degreesPerPixel = cam.fieldOfView / Screen.height;

            rotX += mouseDelta.x * degreesPerPixel;
            rotY += mouseDelta.y * degreesPerPixel;
        }

        // Rotation with keyboard arrows
        if (!DropdownLetterJump.IsOpen)
        {
            float keyX = (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f);
            float keyY = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);

            rotX += keyX * keyboardRotationSpeed * Time.deltaTime;
            rotY += keyY * keyboardRotationSpeed * Time.deltaTime;
        }

        // Apply rotation when needed
        if (rotX != 0f || rotY != 0f)
        {
            Vector3 planeNormal = refPlane != null ? refPlane.PlaneNormal : Vector3.up;

            // rotate parallel to the plane (azimuth)
            if (rotX != 0f)
            {
                transform.RotateAround(targetPoint, planeNormal, rotX);
            }

            // rotate perpendicular to Z (elevation)
            if (rotY != 0f)
            {
                Vector3 prevPos = transform.position;
                Quaternion prevRot = transform.rotation;

                transform.RotateAround(targetPoint, transform.right, -rotY);

                Vector3 dirFromTarget = (transform.position - targetPoint).normalized;
                float angleFromPole = Vector3.Angle(dirFromTarget, planeNormal);

                // stops avoid axis change 
                if (angleFromPole < 5f || angleFromPole > 175f)
                {
                    transform.position = prevPos;
                    transform.rotation = prevRot;
                }
            }

            // point on target
            transform.LookAt(targetPoint, planeNormal);
        }
    }

    private void HandlePlanePan()
    {
        if (DropdownLetterJump.IsOpen) return;
        if (IsPointerOverUI())
            return;

        const int mousePanCmd = CmdMapper.MouseButton.MOUSE_WHEEL_CLICK;

        // Start tracking
        if (Input.GetMouseButtonDown(mousePanCmd))
        {
            if (TryGetPlaneHit(MathPlane, out Vector3 hitPoint))
            {
                planeDragOrigin = hitPoint;
                isPanningOnPlane = true;
            }
        }

        // Pan movement
        if (isPanningOnPlane && Input.GetMouseButton(mousePanCmd))
        {
            if (TryGetPlaneHit(MathPlane, out Vector3 currentHit))
            {
                Vector3 delta = planeDragOrigin - currentHit;
                transform.position += delta;
                targetPoint += delta;
            }
        }

        // Release mouse tracking
        if (Input.GetMouseButtonUp(mousePanCmd))
        {
            isPanningOnPlane = false;
        }
    }

    private bool TryGetPlaneHit(Plane mathPlane, out Vector3 hitPoint)
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);

        // Ignora raggi paralleli al piano o che colpiscono dietro la camera
        if (mathPlane.Raycast(ray, out float enter) && enter > 0.01f && enter < 5000f)
        {
            hitPoint = ray.GetPoint(enter);
            return true;
        }

        hitPoint = Vector3.zero;
        return false;
    }

    private void HandleZoom()
    {
        float fovDelta = 0f;

        // (C = zoom in, X = zoom out)
        if (Input.GetKey(KeyCode.C)) fovDelta -= zoomSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.X)) fovDelta += zoomSpeed * Time.deltaTime;

        // Mouse wheel scroll
        if (!IsPointerOverUI())
        {
            float scroll = Input.GetAxis(CmdMapper.MouseButton.MOUSE_WHEEL_AXIS);
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                fovDelta -= scroll * scrollZoomSpeed;
            }
        }

        if (Mathf.Abs(fovDelta) > 0.0001f)
        {
            cam.fieldOfView = Mathf.Clamp(cam.fieldOfView + fovDelta, minFOV, maxFOV);
        }
    }

    private void HandleReset()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetToEarthView();
        }
    }

    public void ResetToEarthView()
    {
        transform.position = initialCamPosition;
        targetPoint = initialTargetPoint;
        cam.fieldOfView = initialFOV;
        FocusCameraDirection();

        OnReset?.Invoke();
    }

    public void FocusFromOrigin(Vector3 newTarget)
    {
        targetPoint = newTarget;
        transform.position = Vector3.zero;
        FocusCameraDirection();

        // Update reset point
        initialCamPosition = transform.position;
        initialCamRotation = transform.rotation;
        initialTargetPoint = targetPoint;
    }

    private void FocusCameraDirection()
    {
        // was
        //transform.rotation = initialCamRotation;

        Vector3 toTarget = targetPoint - transform.position;

        if (toTarget.sqrMagnitude > 0.0001f)
        {
            Vector3 planeNormal = refPlane != null ? refPlane.PlaneNormal : Vector3.up;
            Vector3 dir = toTarget.normalized;
            Vector3 upAxis = Mathf.Abs(Vector3.Dot(dir, planeNormal)) > 0.98f
                ? Vector3.forward
                : planeNormal;

            transform.LookAt(targetPoint, upAxis);
        }
        else
        {
            transform.rotation = initialCamRotation;
        }
    }

    private bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
#endif
}