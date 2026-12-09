using System;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Camera))]
public class CameraController3D : MonoBehaviour
{
    [Header("Impostazioni Velocità")]
    public float panSpeed = 20f;          // (W, A, S, D, Q, E)
    public float zoomSpeed = 20f;         // (C, X)
    public float scrollZoomSpeed = 50f;   // Mouse wheel speed
    public float rotationSpeed = 180f;    // Drag speed (deg/sec)
    public float keyboardRotationSpeed = 60f; // [deg/sec]

    [Header("Limiti Zoom (FOV)")]
    public float minFOV = 5f;
    public float maxFOV = 90f;

    private Vector3 targetPoint = Vector3.zero;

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

        Vector3 moveDirection = (transform.forward * forwardInput)
                              + (transform.right * rightInput)
                              + (Vector3.up * upInput);

        if (moveDirection.sqrMagnitude > 0f)
        {
            Vector3 delta = moveDirection.normalized * panSpeed * Time.deltaTime;
            transform.position += delta;
            targetPoint += delta; // also move rotation pivot
        }
    }

    private void HandleRotation()
    {
        if (IsPointerOverUI()) return;

        //Avoid conflicts with left mouse button using right only
        float rotX = 0f;
        float rotY = 0f;

        if (Input.GetMouseButton(CmdMapper.MouseButton.MOUSE_RIGHT))
        {
            rotX += Input.GetAxis(CmdMapper.MouseButton.MOUSE_X_AXIS) * rotationSpeed * Time.deltaTime;
            rotY += Input.GetAxis(CmdMapper.MouseButton.MOUSE_Y_AXIS) * rotationSpeed * Time.deltaTime;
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
            transform.RotateAround(targetPoint, Vector3.up, rotX);
            transform.RotateAround(targetPoint, transform.right, -rotY);

            // point on target
            transform.LookAt(targetPoint, Vector3.up);
        }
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
        transform.rotation = initialCamRotation;
        targetPoint = initialTargetPoint;
        cam.fieldOfView = initialFOV;

        OnReset?.Invoke();
    }

    //// Early implementation - not used
    //public void FocusOn(Vector3 newTarget, Vector3 directionToCamera, float distance = 25f)
    //{
    //    targetPoint = newTarget;

    //    Vector3 dir = directionToCamera.sqrMagnitude > 0.0001f
    //        ? directionToCamera.normalized
    //        : new Vector3(0f, 0.4f, -1f).normalized;

    //    transform.position = newTarget + dir * distance;

    //    // Avoid gimbal-lock
    //    Vector3 upAxis = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.98f
    //        ? Vector3.forward
    //        : Vector3.up;

    //    transform.LookAt(targetPoint, upAxis);

    //    // Update reset point
    //    initialCamPosition = transform.position;
    //    initialCamRotation = transform.rotation;
    //    initialTargetPoint = targetPoint;
    //}

    public void FocusFromOrigin(Vector3 newTarget)
    {
        targetPoint = newTarget;
        transform.position = Vector3.zero;

        // Avoid gimbal-lock
        Vector3 dir = (newTarget - transform.position).normalized;
        Vector3 upAxis = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.98f
            ? Vector3.forward
            : Vector3.up;

        transform.LookAt(targetPoint, upAxis);

        // Update reset point
        initialCamPosition = transform.position;
        initialCamRotation = transform.rotation;
        initialTargetPoint = targetPoint;
    }

    private bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
#endif
}