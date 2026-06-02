using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;

public class VRRayObjectMover : MonoBehaviour
{
    [Header("Ray Settings")]
    [SerializeField] private Transform rayOrigin;
    [SerializeField] private float maxRayDistance = 100f;
    [SerializeField] private LayerMask movableLayers;

    [Header("Input")]
    [SerializeField] private XRNode controllerNode = XRNode.RightHand;
    [SerializeField] private InputActionProperty grabAction;

    private Transform grabbedObject;
    private NetworkMovableObject grabbedNetworkObject;

    private float grabDistance;
    private Vector3 grabOffset;
    private bool wasPressedLastFrame;

    private void Reset()
    {
        rayOrigin = transform;
    }

    private void OnEnable()
    {
        grabAction.action?.Enable();
    }

    private void OnDisable()
    {
        grabAction.action?.Disable();
    }

    private void Update()
    {
        bool isPressed = IsGrabPressed();

        if (isPressed && !wasPressedLastFrame)
        {
            TryGrabObject();
        }

        if (isPressed && grabbedObject != null)
        {
            MoveGrabbedObject();
        }

        if (!isPressed && wasPressedLastFrame)
        {
            ReleaseObject();
        }

        wasPressedLastFrame = isPressed;
    }

    private bool IsGrabPressed()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
        {
            return true;
        }

        if (grabAction.action != null && grabAction.action.IsPressed())
        {
            return true;
        }

        UnityEngine.XR.InputDevice device =
            UnityEngine.XR.InputDevices.GetDeviceAtXRNode(controllerNode);

        if (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool triggerPressed))
        {
            return triggerPressed;
        }

        return false;
    }

    private void TryGrabObject()
    {
        if (rayOrigin == null)
        {
            Debug.LogWarning("VRRayObjectMover: Ray Origin is not assigned.");
            return;
        }

        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, movableLayers))
        {
            return;
        }

        Transform movableRoot = FindMovableRoot(hit.collider.transform);

        if (movableRoot == null)
        {
            return;
        }

        grabbedObject = movableRoot;
        grabbedNetworkObject = movableRoot.GetComponent<NetworkMovableObject>();

        grabDistance = hit.distance;
        grabOffset = grabbedObject.position - hit.point;

        if (grabbedNetworkObject != null)
        {
            Debug.Log("VRRayObjectMover: Grabbed network object " + grabbedObject.name);
        }
        else
        {
            Debug.Log("VRRayObjectMover: Grabbed local object " + grabbedObject.name);
        }
    }

    private void MoveGrabbedObject()
    {
        Vector3 targetPoint = rayOrigin.position + rayOrigin.forward * grabDistance;
        Vector3 targetPosition = targetPoint + grabOffset;

        if (grabbedNetworkObject != null)
        {
            grabbedNetworkObject.RequestMove(targetPosition);
        }
        else
        {
            grabbedObject.position = targetPosition;
        }
    }

    private void ReleaseObject()
    {
        grabbedObject = null;
        grabbedNetworkObject = null;
    }

    private Transform FindMovableRoot(Transform hitTransform)
    {
        // Only objects that carry a NetworkMovableObject are movable. This limits grabbing to the
        // handful of networked objects (and any construction pieces spawned at runtime, which get
        // the component too) — the rest of the static environment is not grabbable at all.
        // The hit collider may be on a child mesh, so walk up to the nearest ancestor that has it.
        Transform current = hitTransform;

        while (current != null)
        {
            if (current.GetComponent<NetworkMovableObject>() != null)
            {
                return current;
            }

            current = current.parent;
        }

        return null;
    }
}