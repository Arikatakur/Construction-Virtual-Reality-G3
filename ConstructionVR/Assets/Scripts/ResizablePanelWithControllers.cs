using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class ResizablePanelWithControllers : MonoBehaviour
{
    [Header("Ray Settings")]
    [SerializeField] Transform rayOrigin;
    [SerializeField] float maxRayDistance = 100f;

    [Header("Input")]
    [SerializeField] XRNode controllerNode = XRNode.RightHand;
    [SerializeField] InputActionProperty resizeAction;

    [Header("Scale")]
    [SerializeField] float minScale = 0.35f;
    [SerializeField] float maxScale = 1.8f;
    [SerializeField] float rayScaleSensitivity = 1f;
    [SerializeField] bool requireTrigger = true;
    [SerializeField] bool scaleX = true;
    [SerializeField] bool scaleY = true;
    [SerializeField] bool scaleZ;

    XRBaseInteractable interactable;
    readonly ResizeState resizeState = new ResizeState();

    class ResizeState
    {
        public bool isResizing;
        public XRRayInteractor interactor;
        public float startRayDistance;
        public Vector3 startScale;
    }

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
    }

    void Reset()
    {
        rayOrigin = transform;
    }

    void OnEnable()
    {
        resizeAction.action?.Enable();
    }

    void OnDisable()
    {
        resizeAction.action?.Disable();
    }

    void Update()
    {
        if (!TryGetResizeHit(out XRRayInteractor rayInteractor, out RaycastHit hit))
        {
            StopResize();
            return;
        }

        float rayDistance = GetLocalHitDistance(hit.point);

        if (!resizeState.isResizing || resizeState.interactor != rayInteractor)
        {
            resizeState.isResizing = true;
            resizeState.interactor = rayInteractor;
            resizeState.startRayDistance = Mathf.Max(rayDistance, 0.001f);
            resizeState.startScale = transform.localScale;
        }

        float scaleFactor = Mathf.Lerp(1f, rayDistance / resizeState.startRayDistance, rayScaleSensitivity);
        ApplyScale(resizeState.startScale, scaleFactor);
    }

    bool TryGetResizeHit(out XRRayInteractor rayInteractor, out RaycastHit hit)
    {
        if (TryGetConfiguredRayHit(out hit))
        {
            rayInteractor = null;
            return IsResizePressed();
        }

        return TryGetResizeRay(out rayInteractor, out hit);
    }

    bool TryGetConfiguredRayHit(out RaycastHit hit)
    {
        hit = default;

        if (rayOrigin == null)
            return false;

        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            if (!IsHitOnThisPanel(hits[i]))
                continue;

            hit = hits[i];
            return true;
        }

        return false;
    }

    bool TryGetResizeRay(out XRRayInteractor rayInteractor, out RaycastHit hit)
    {
        rayInteractor = null;
        hit = default;

        if (interactable == null)
            return false;

        var hoveringInteractors = interactable.interactorsHovering;
        for (int i = 0, count = hoveringInteractors.Count; i < count; i++)
        {
            if (hoveringInteractors[i] is not XRRayInteractor hoveringRay)
                continue;

            if (!IsResizePressed(hoveringRay))
                continue;

            if (!hoveringRay.TryGetCurrent3DRaycastHit(out RaycastHit currentHit))
                continue;

            if (!IsHitOnThisPanel(currentHit))
                continue;

            rayInteractor = hoveringRay;
            hit = currentHit;
            return true;
        }

        return false;
    }

    bool IsResizePressed()
    {
        if (!requireTrigger)
            return true;

        if (resizeAction.action != null && resizeAction.action.IsPressed())
            return true;

        return IsTriggerPressed(InputDevices.GetDeviceAtXRNode(controllerNode));
    }

    bool IsResizePressed(XRRayInteractor rayInteractor)
    {
        if (!requireTrigger)
            return true;

        if (rayInteractor is XRBaseInputInteractor inputInteractor && inputInteractor.activateInput.ReadIsPerformed())
            return true;

        if (TryGetControllerNode(rayInteractor, out XRNode node))
            return IsTriggerPressed(InputDevices.GetDeviceAtXRNode(node));

        return IsTriggerPressed(InputDevices.GetDeviceAtXRNode(XRNode.LeftHand)) ||
            IsTriggerPressed(InputDevices.GetDeviceAtXRNode(XRNode.RightHand));
    }

    static bool TryGetControllerNode(XRRayInteractor rayInteractor, out XRNode node)
    {
        switch (rayInteractor.handedness)
        {
            case InteractorHandedness.Left:
                node = XRNode.LeftHand;
                return true;
            case InteractorHandedness.Right:
                node = XRNode.RightHand;
                return true;
            default:
                node = XRNode.LeftHand;
                return false;
        }
    }

    static bool IsTriggerPressed(UnityEngine.XR.InputDevice device)
    {
        if (!device.isValid)
            return false;

        return device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool triggerPressed) && triggerPressed;
    }

    bool IsHitOnThisPanel(RaycastHit hit)
    {
        if (hit.collider == null)
            return false;

        Transform hitTransform = hit.collider.transform;
        return hitTransform == transform || hitTransform.IsChildOf(transform);
    }

    float GetLocalHitDistance(Vector3 worldHit)
    {
        Vector3 localHit = transform.InverseTransformPoint(worldHit);
        Vector3 axisDistance = Vector3.zero;

        if (scaleX)
            axisDistance.x = localHit.x;

        if (scaleY)
            axisDistance.y = localHit.y;

        if (scaleZ)
            axisDistance.z = localHit.z;

        return Mathf.Max(axisDistance.magnitude, 0.001f);
    }

    void StopResize()
    {
        resizeState.isResizing = false;
        resizeState.interactor = null;
    }

    void ApplyScale(Vector3 startScale, float scaleFactor)
    {
        Vector3 nextScale = transform.localScale;

        if (scaleX)
            nextScale.x = Mathf.Clamp(startScale.x * scaleFactor, minScale, maxScale);

        if (scaleY)
            nextScale.y = Mathf.Clamp(startScale.y * scaleFactor, minScale, maxScale);

        if (scaleZ)
            nextScale.z = Mathf.Clamp(startScale.z * scaleFactor, minScale, maxScale);

        transform.localScale = nextScale;
    }
}
