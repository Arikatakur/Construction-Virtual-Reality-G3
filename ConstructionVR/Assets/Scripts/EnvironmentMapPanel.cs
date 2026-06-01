using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class EnvironmentMapPanel : MonoBehaviour
{
    enum MapView
    {
        SitePlan,
        ViewOne,
        ViewTwo,
        ViewThree
    }

    [SerializeField] Renderer targetRenderer;
    [SerializeField] Transform mapCameraAnchor;
    [SerializeField] string mapCameraAnchorName = "camera";
    [SerializeField] bool useMapCameraAnchor = true;
    [SerializeField] bool mapCameraAnchorLooksDown = true;
    [SerializeField] Transform captureBoundsTransform;
    [SerializeField] string captureBoundsName = "Cube";
    [SerializeField] bool useCaptureBounds = true;
    [SerializeField] float captureBoundsZoom = 0.75f;
    [SerializeField] Transform environmentRoot;
    [SerializeField] string environmentRootName = "FullEnvironment";
    [SerializeField] bool autoFrameEnvironment = true;
    [SerializeField] Vector3 mapCenter = Vector3.zero;
    [SerializeField] float cameraHeight = 60f;
    [SerializeField] float orthographicSize = 85f;
    [SerializeField] float boundsPadding = 0.65f;
    [SerializeField] int textureSize = 1024;
    [SerializeField] Color backgroundColor = new Color(0.02f, 0.025f, 0.03f, 1f);
    [SerializeField] Color perspectiveBackgroundColor = new Color(0.45f, 0.58f, 0.68f, 1f);
    [SerializeField] LayerMask cullingMask = ~0;
    [SerializeField] string networkChannel = "FullEnvironment";

    [Header("View Selection")]
    [SerializeField] MapView activeView = MapView.SitePlan;
    [SerializeField] Transform rayOrigin;
    [SerializeField] float maxRayDistance = 100f;
    [SerializeField] XRNode controllerNode = XRNode.RightHand;
    [SerializeField] InputActionProperty selectViewAction;
    [SerializeField] float selectorVisibleSide = 1f;
    [SerializeField] float selectorSurfaceOffset = 0.015f;
    [SerializeField] Transform viewOneTransform;
    [SerializeField] string viewOneName = "1";
    [SerializeField] Transform viewTwoTransform;
    [SerializeField] string viewTwoName = "2";
    [SerializeField] Transform viewThreeTransform;
    [SerializeField] string viewThreeName = "3";
    [SerializeField] float viewFieldOfView = 65f;

    Camera mapCamera;
    RenderTexture mapTexture;
    Material runtimeMaterial;
    Transform selectorRoot;
    Transform selectorButtonRoot;
    Transform selectorBackground;
    readonly Dictionary<Collider, MapView> viewButtons = new Dictionary<Collider, MapView>();
    readonly Dictionary<MapView, TextMeshPro> viewLabels = new Dictionary<MapView, TextMeshPro>();
    const string ViewMessagePrefix = "ConstructionVR.EnvironmentMapPanel.View.";
    bool wasSelectPressedLastFrame;
    bool networkHandlersRegistered;
    NetworkManager registeredNetworkManager;
    bool hasRuntimeBounds;
    Bounds runtimeBounds;
    int suppressViewSelectionFrames;

    void Awake()
    {
        Setup();
    }

    void OnEnable()
    {
        selectViewAction.action?.Enable();
        Setup();
        TryRegisterNetworkHandlers();
    }

    void LateUpdate()
    {
        if (mapCamera == null || mapTexture == null)
            return;

        TryRegisterNetworkHandlers();
        UpdateCameraFrame();
        UpdateViewSelector();
        HandleViewSelection();

        bool rendererWasEnabled = targetRenderer != null && targetRenderer.enabled;
        if (targetRenderer != null)
            targetRenderer.enabled = false;

        Renderer[] captureBoundsRenderers = GetCaptureBoundsRenderers();
        bool[] captureBoundsRendererStates = SetRenderersEnabled(captureBoundsRenderers, false);

        mapCamera.Render();

        RestoreRenderersEnabled(captureBoundsRenderers, captureBoundsRendererStates);

        if (targetRenderer != null)
            targetRenderer.enabled = rendererWasEnabled;
    }

    void OnDisable()
    {
        selectViewAction.action?.Disable();
        UnregisterNetworkHandlers();
        ReleaseResources();
    }

    void OnDestroy()
    {
        ReleaseResources();
    }

    void Setup()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer == null)
            return;

        if (mapTexture == null)
        {
            mapTexture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32)
            {
                name = "Environment Map Render Texture",
                antiAliasing = 2
            };
            mapTexture.Create();
        }

        if (runtimeMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Texture");
            if (shader == null)
                shader = Shader.Find("Standard");

            runtimeMaterial = new Material(shader)
            {
                name = "Environment Map Panel Material"
            };
            SetMaterialTexture(runtimeMaterial, mapTexture);
            targetRenderer.material = runtimeMaterial;
        }

        if (mapCamera == null)
        {
            var cameraObject = new GameObject("Environment Map View Camera");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            mapCamera = cameraObject.AddComponent<Camera>();
            mapCamera.enabled = false;
            mapCamera.orthographic = true;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = backgroundColor;
            mapCamera.cullingMask = cullingMask;
            mapCamera.targetTexture = mapTexture;
            mapCamera.allowHDR = false;
            mapCamera.allowMSAA = false;
        }

        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = backgroundColor;
        mapCamera.allowHDR = false;
        mapCamera.allowMSAA = false;
        CreateViewSelector();
        UpdateCameraFrame();
    }

    public void ConfigureForEnvironment(string rootName, string channel, bool useBoundsObject, string boundsName = "")
    {
        environmentRoot = null;
        environmentRootName = rootName;
        captureBoundsTransform = null;
        captureBoundsName = boundsName;
        useCaptureBounds = useBoundsObject && !string.IsNullOrWhiteSpace(boundsName);
        useMapCameraAnchor = false;
        mapCameraAnchor = null;
        networkChannel = string.IsNullOrWhiteSpace(channel) ? rootName : channel;
        hasRuntimeBounds = false;
        activeView = MapView.SitePlan;
        UpdateViewLabels();
    }

    public void ConfigureForEnvironment(Transform root, string channel, bool useBoundsObject, string boundsName = "")
    {
        environmentRoot = root;
        environmentRootName = root != null ? root.name : string.Empty;
        captureBoundsTransform = null;
        captureBoundsName = boundsName;
        useCaptureBounds = useBoundsObject && !string.IsNullOrWhiteSpace(boundsName);
        useMapCameraAnchor = false;
        mapCameraAnchor = null;
        networkChannel = string.IsNullOrWhiteSpace(channel) ? environmentRootName : channel;
        hasRuntimeBounds = false;
        activeView = MapView.SitePlan;
        UpdateViewLabels();
    }

    public void ConfigurePlanViewAnchor(Transform anchor, bool lookDown)
    {
        mapCameraAnchor = anchor;
        mapCameraAnchorName = anchor != null ? anchor.name : string.Empty;
        useMapCameraAnchor = anchor != null;
        mapCameraAnchorLooksDown = lookDown;
    }

    public void ShowPlanViewNow(int suppressSelectionFrames = 2)
    {
        activeView = MapView.SitePlan;
        suppressViewSelectionFrames = Mathf.Max(suppressViewSelectionFrames, suppressSelectionFrames);
        UpdateViewLabels();
        UpdateCameraFrame();
    }

    public void ConfigureRuntimeBounds(Bounds bounds)
    {
        runtimeBounds = bounds;
        hasRuntimeBounds = true;
    }

    public void ClearRuntimeBounds()
    {
        hasRuntimeBounds = false;
    }

    public void ConfigureViewTransforms(Transform viewOne, Transform viewTwo, Transform viewThree)
    {
        viewOneTransform = viewOne;
        viewTwoTransform = viewTwo;
        viewThreeTransform = viewThree;
        viewOneName = viewOne != null ? viewOne.name : string.Empty;
        viewTwoName = viewTwo != null ? viewTwo.name : string.Empty;
        viewThreeName = viewThree != null ? viewThree.name : string.Empty;
    }

    void UpdateCameraFrame()
    {
        if (useCaptureBounds && TryGetCaptureBounds(out Bounds captureBounds))
        {
            if (activeView != MapView.SitePlan && TryGetSelectedViewTransform(out Transform viewTransform))
            {
                ApplyTransformView(viewTransform, captureBounds);
                return;
            }

            ApplySitePlanView(captureBounds);
            return;
        }

        if (activeView != MapView.SitePlan &&
            TryGetSelectedViewTransform(out Transform selectedViewTransform) &&
            TryGetViewBounds(out Bounds viewBounds))
        {
            ApplyTransformView(selectedViewTransform, viewBounds);
            return;
        }

        if (useMapCameraAnchor && TryGetMapCameraAnchor(out Transform anchor))
        {
            if (!mapCameraAnchorLooksDown)
            {
                ApplyCameraAnchorView(anchor);
                return;
            }

            mapCamera.orthographic = true;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = backgroundColor;
            mapCamera.orthographicSize = orthographicSize;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = Mathf.Max(500f, anchor.position.y + 250f);
            Quaternion rotation = mapCameraAnchorLooksDown ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : anchor.rotation;
            mapCamera.transform.SetPositionAndRotation(anchor.position, rotation);
            return;
        }

        Vector3 center = mapCenter;
        float size = orthographicSize;
        float height = cameraHeight;
        float farClip = cameraHeight + 200f;

        if (autoFrameEnvironment && TryGetViewBounds(out Bounds bounds))
        {
            center = new Vector3(bounds.center.x, 0f, bounds.center.z);
            size = Mathf.Max(bounds.extents.x, bounds.extents.z) * boundsPadding;
            height = Mathf.Max(cameraHeight, bounds.size.y + 20f);
            farClip = height + bounds.size.y + 50f;
        }

        mapCamera.orthographicSize = size;
        mapCamera.nearClipPlane = 0.1f;
        mapCamera.farClipPlane = farClip;
        mapCamera.transform.SetPositionAndRotation(
            center + Vector3.up * height,
            Quaternion.LookRotation(Vector3.down, Vector3.forward)
        );
    }

    void ApplySitePlanView(Bounds bounds)
    {
        Vector3 center = bounds.center;
        float height = Mathf.Max(cameraHeight, bounds.size.y + 20f);

        mapCamera.orthographic = true;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = backgroundColor;
        mapCamera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z) * captureBoundsZoom;
        mapCamera.nearClipPlane = 0.1f;
        mapCamera.farClipPlane = height + bounds.size.y + 50f;
        mapCamera.transform.SetPositionAndRotation(
            new Vector3(center.x, center.y + height, center.z),
            Quaternion.LookRotation(Vector3.down, Vector3.forward)
        );
    }

    void ApplyTransformView(Transform viewTransform, Bounds bounds)
    {
        Camera sourceCamera = viewTransform.GetComponent<Camera>();

        mapCamera.orthographic = false;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = perspectiveBackgroundColor;
        mapCamera.fieldOfView = sourceCamera != null ? sourceCamera.fieldOfView : viewFieldOfView;
        mapCamera.nearClipPlane = sourceCamera != null ? sourceCamera.nearClipPlane : 0.1f;
        mapCamera.farClipPlane = sourceCamera != null ? sourceCamera.farClipPlane : Mathf.Max(500f, Vector3.Distance(viewTransform.position, bounds.center) + bounds.size.magnitude + 100f);
        mapCamera.transform.SetPositionAndRotation(viewTransform.position, viewTransform.rotation);
    }

    void ApplyCameraAnchorView(Transform anchor)
    {
        Camera sourceCamera = anchor.GetComponent<Camera>();

        mapCamera.orthographic = false;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = perspectiveBackgroundColor;
        mapCamera.fieldOfView = sourceCamera != null ? sourceCamera.fieldOfView : viewFieldOfView;
        mapCamera.nearClipPlane = sourceCamera != null ? sourceCamera.nearClipPlane : 0.1f;
        mapCamera.farClipPlane = sourceCamera != null ? sourceCamera.farClipPlane : Mathf.Max(500f, cameraHeight + 250f);
        mapCamera.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
    }

    void CreateViewSelector()
    {
        if (selectorRoot != null)
            return;

        selectorRoot = new GameObject("Environment Map View Selector").transform;
        selectorRoot.SetParent(transform.parent, false);

        selectorButtonRoot = new GameObject("View Buttons").transform;
        selectorButtonRoot.SetParent(selectorRoot, false);

        GameObject background = GameObject.CreatePrimitive(PrimitiveType.Cube);
        background.name = "View Selector Background";
        background.transform.SetParent(selectorRoot, false);
        background.GetComponent<Renderer>().material = CreateMaterial(new Color(0.05f, 0.055f, 0.065f, 1f));
        Destroy(background.GetComponent<Collider>());
        selectorBackground = background.transform;

        CreateViewButton(MapView.SitePlan, "Plan View", 0);
        CreateViewButton(MapView.ViewOne, "View 1", 1);
        CreateViewButton(MapView.ViewTwo, "View 2", 2);
        CreateViewButton(MapView.ViewThree, "View 3", 3);
        UpdateViewLabels();
    }

    void CreateViewButton(MapView view, string label, int index)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = "Environment Map " + label + " Button";
        button.transform.SetParent(selectorButtonRoot, false);
        Renderer buttonRenderer = button.GetComponent<Renderer>();
        buttonRenderer.enabled = true;
        buttonRenderer.material = CreateMaterial(new Color(0.16f, 0.18f, 0.22f, 1f));

        Collider buttonCollider = button.GetComponent<Collider>();
        viewButtons[buttonCollider] = view;

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(button.transform, false);
        TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = view == MapView.SitePlan ? 2.8f : 3.6f;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.outlineColor = Color.black;
        text.outlineWidth = 0.12f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        labelObject.transform.localPosition = new Vector3(0f, 0f, selectorVisibleSide * 1.15f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        labelObject.transform.localScale = new Vector3(0.66f, 1f, 0.66f);
        viewLabels[view] = text;

        PositionViewButton(button.transform, index);
    }

    void UpdateViewSelector()
    {
        if (selectorRoot == null)
            return;

        selectorRoot.SetPositionAndRotation(transform.position, transform.rotation);
        Vector3 panelScale = transform.localScale;
        selectorRoot.localScale = new Vector3(panelScale.x, panelScale.y, 1f);

        if (selectorBackground != null)
        {
            selectorBackground.localPosition = new Vector3(-0.84f, 0.095f, selectorVisibleSide * selectorSurfaceOffset * 1.3f);
            selectorBackground.localRotation = Quaternion.identity;
            selectorBackground.localScale = new Vector3(0.58f, 0.9f, 0.04f);
        }

        for (int i = 0; i < selectorButtonRoot.childCount; i++)
            PositionViewButton(selectorButtonRoot.GetChild(i), i);
    }

    void PositionViewButton(Transform button, int index)
    {
        float y = 0.4f - index * 0.2f;
        button.localPosition = new Vector3(-0.84f, y, selectorVisibleSide * selectorSurfaceOffset * 2.1f);
        button.localRotation = Quaternion.identity;
        button.localScale = new Vector3(0.52f, 0.18f, 0.06f);
    }

    void HandleViewSelection()
    {
        if (suppressViewSelectionFrames > 0)
        {
            suppressViewSelectionFrames--;
            wasSelectPressedLastFrame = IsViewSelectPressed();
            return;
        }

        bool isPressed = IsViewSelectPressed();
        if (!isPressed)
        {
            wasSelectPressedLastFrame = false;
            return;
        }

        if (!TryGetViewButtonHit(out MapView selectedView))
        {
            wasSelectPressedLastFrame = isPressed;
            return;
        }

        if (!wasSelectPressedLastFrame)
        {
            RequestView(selectedView);
        }

        wasSelectPressedLastFrame = isPressed;
    }

    void RequestView(MapView view)
    {
        ApplyView(view);
        SendViewMessage(view);
    }

    void SendViewMessage(MapView view)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)view);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(ViewMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(ViewMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleViewMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out int viewIndex);
        MapView view = (MapView)Mathf.Clamp(viewIndex, 0, 3);

        ApplyView(view);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastViewMessage(view);
    }

    void BroadcastViewMessage(MapView view)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)view);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(ViewMessageName, writer);
    }

    void ApplyView(MapView view)
    {
        activeView = view;
        UpdateViewLabels();
    }

    bool TryGetNetworkManager(out NetworkManager networkManager)
    {
        networkManager = NetworkManager.Singleton;
        return networkManager != null &&
            networkManager.IsListening &&
            networkManager.CustomMessagingManager != null;
    }

    void TryRegisterNetworkHandlers()
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        if (networkHandlersRegistered && registeredNetworkManager == networkManager)
            return;

        UnregisterNetworkHandlers();
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ViewMessageName, HandleViewMessage);
        registeredNetworkManager = networkManager;
        networkHandlersRegistered = true;
    }

    void UnregisterNetworkHandlers()
    {
        if (!networkHandlersRegistered || registeredNetworkManager == null || registeredNetworkManager.CustomMessagingManager == null)
            return;

        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ViewMessageName);
        registeredNetworkManager = null;
        networkHandlersRegistered = false;
    }

    string ViewMessageName => ViewMessagePrefix + (string.IsNullOrWhiteSpace(networkChannel) ? "Default" : networkChannel);

    bool TryGetViewButtonHit(out MapView selectedView)
    {
        selectedView = activeView;

        if (rayOrigin == null)
            return false;

        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != null && viewButtons.TryGetValue(hits[i].collider, out selectedView))
                return true;
        }

        return false;
    }

    bool IsViewSelectPressed()
    {
        if (selectViewAction.action != null && selectViewAction.action.IsPressed())
            return true;

        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(controllerNode);
        return device.isValid &&
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool triggerPressed) &&
            triggerPressed;
    }

    void UpdateViewLabels()
    {
        foreach (KeyValuePair<MapView, TextMeshPro> pair in viewLabels)
        {
            bool selected = pair.Key == activeView;
            string labelText = GetViewLabel(pair.Key);
            pair.Value.text = labelText;
            pair.Value.color = selected ? Color.black : Color.white;
            pair.Value.outlineWidth = selected ? 0.03f : 0.12f;
            pair.Value.fontStyle = FontStyles.Bold;

            Renderer buttonRenderer = pair.Value.transform.parent != null ? pair.Value.transform.parent.GetComponent<Renderer>() : null;
            if (buttonRenderer != null)
                buttonRenderer.material.color = selected ? new Color(1f, 0.82f, 0.18f, 1f) : new Color(0.16f, 0.18f, 0.22f, 1f);
        }
    }

    string GetViewLabel(MapView view)
    {
        switch (view)
        {
            case MapView.ViewOne:
                return "View 1";
            case MapView.ViewTwo:
                return "View 2";
            case MapView.ViewThree:
                return "View 3";
            default:
                return "Plan View";
        }
    }

    bool TryGetSelectedViewTransform(out Transform viewTransform)
    {
        switch (activeView)
        {
            case MapView.ViewOne:
                return TryGetNamedViewTransform(ref viewOneTransform, viewOneName, out viewTransform);
            case MapView.ViewTwo:
                return TryGetNamedViewTransform(ref viewTwoTransform, viewTwoName, out viewTransform);
            case MapView.ViewThree:
                return TryGetNamedViewTransform(ref viewThreeTransform, viewThreeName, out viewTransform);
            default:
                viewTransform = null;
                return false;
        }
    }

    bool TryGetNamedViewTransform(ref Transform viewTransform, string viewName, out Transform result)
    {
        if (viewTransform == null && !string.IsNullOrWhiteSpace(viewName))
        {
            GameObject viewObject = GameObject.Find(viewName);
            if (viewObject != null)
                viewTransform = viewObject.transform;
        }

        result = viewTransform;
        return result != null;
    }

    bool TryGetMapCameraAnchor(out Transform anchor)
    {
        if (mapCameraAnchor == null && !string.IsNullOrWhiteSpace(mapCameraAnchorName))
        {
            GameObject anchorObject = GameObject.Find(mapCameraAnchorName);
            if (anchorObject != null)
                mapCameraAnchor = anchorObject.transform;
        }

        anchor = mapCameraAnchor;
        return anchor != null;
    }

    bool TryGetEnvironmentBounds(out Bounds bounds)
    {
        bounds = default;

        if (environmentRoot == null && !string.IsNullOrWhiteSpace(environmentRootName))
        {
            GameObject environmentObject = GameObject.Find(environmentRootName);
            if (environmentObject != null)
                environmentRoot = environmentObject.transform;
        }

        if (environmentRoot == null)
            return false;

        Renderer[] renderers = environmentRoot.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || renderer == targetRenderer)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    bool TryGetViewBounds(out Bounds bounds)
    {
        if (hasRuntimeBounds)
        {
            bounds = runtimeBounds;
            return true;
        }

        return TryGetEnvironmentBounds(out bounds);
    }

    bool TryGetCaptureBounds(out Bounds bounds)
    {
        bounds = default;

        if (captureBoundsTransform == null)
            captureBoundsTransform = FindCaptureBoundsTransform();

        if (captureBoundsTransform == null)
            return false;

        Collider[] colliders = captureBoundsTransform.GetComponentsInChildren<Collider>(false);
        bool hasBounds = false;

        foreach (Collider collider in colliders)
        {
            if (collider == null)
                continue;

            if (!hasBounds)
            {
                bounds = collider.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(collider.bounds);
            }
        }

        if (hasBounds)
            return true;

        Renderer[] renderers = captureBoundsTransform.GetComponentsInChildren<Renderer>(false);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    Transform FindCaptureBoundsTransform()
    {
        if (string.IsNullOrWhiteSpace(captureBoundsName))
            return null;

        if (environmentRoot == null && !string.IsNullOrWhiteSpace(environmentRootName))
        {
            GameObject environmentObject = GameObject.Find(environmentRootName);
            if (environmentObject != null)
                environmentRoot = environmentObject.transform;
        }

        if (environmentRoot != null)
        {
            Transform[] children = environmentRoot.GetComponentsInChildren<Transform>(false);
            foreach (Transform child in children)
            {
                if (child != null && child.name == captureBoundsName)
                    return child;
            }
        }

        GameObject boundsObject = GameObject.Find(captureBoundsName);
        return boundsObject != null ? boundsObject.transform : null;
    }

    Renderer[] GetCaptureBoundsRenderers()
    {
        if (!useCaptureBounds || captureBoundsTransform == null)
            return null;

        return captureBoundsTransform.GetComponentsInChildren<Renderer>(false);
    }

    bool[] SetRenderersEnabled(Renderer[] renderers, bool enabled)
    {
        if (renderers == null || renderers.Length == 0)
            return null;

        bool[] previousStates = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;

            previousStates[i] = renderers[i].enabled;
            renderers[i].enabled = enabled;
        }

        return previousStates;
    }

    void RestoreRenderersEnabled(Renderer[] renderers, bool[] previousStates)
    {
        if (renderers == null || previousStates == null)
            return;

        for (int i = 0; i < renderers.Length && i < previousStates.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = previousStates[i];
        }
    }

    void SetMaterialTexture(Material material, Texture texture)
    {
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.white);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", Color.white);

        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", texture);

        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", texture);
    }

    static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Standard");

        Material material = new Material(shader);
        material.color = color;
        return material;
    }

    void ReleaseResources()
    {
        if (selectorRoot != null)
        {
            if (Application.isPlaying)
                Destroy(selectorRoot.gameObject);
            else
                DestroyImmediate(selectorRoot.gameObject);

            selectorRoot = null;
            selectorButtonRoot = null;
            selectorBackground = null;
            viewButtons.Clear();
            viewLabels.Clear();
        }

        if (mapCamera != null)
        {
            if (Application.isPlaying)
                Destroy(mapCamera.gameObject);
            else
                DestroyImmediate(mapCamera.gameObject);

            mapCamera = null;
        }

        if (mapTexture != null)
        {
            mapTexture.Release();
            if (Application.isPlaying)
                Destroy(mapTexture);
            else
                DestroyImmediate(mapTexture);

            mapTexture = null;
        }

        if (runtimeMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(runtimeMaterial);
            else
                DestroyImmediate(runtimeMaterial);

            runtimeMaterial = null;
        }
    }
}
