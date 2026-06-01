using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class WhiteboardSurface : MonoBehaviour
{
    enum WhiteboardTool
    {
        Marker,
        Laser,
        Eraser,
        Resize
    }

    [Header("Ray Settings")]
    [SerializeField] Transform rayOrigin;
    [SerializeField] float maxRayDistance = 100f;

    [Header("Input")]
    [SerializeField] XRNode controllerNode = XRNode.RightHand;
    [SerializeField] InputActionProperty drawAction;

    [Header("Tools")]
    [SerializeField] WhiteboardTool activeTool = WhiteboardTool.Marker;
    [SerializeField] ResizablePanelWithControllers resizablePanel;
    [SerializeField] float markerWidth = 0.035f;
    [SerializeField] float minPointDistance = 0.015f;
    [SerializeField] float eraserRadius = 0.12f;
    [SerializeField] float surfaceOffset = 0.015f;
    [SerializeField] float visibleSide = 1f;

    readonly Dictionary<Collider, WhiteboardTool> toolButtons = new Dictionary<Collider, WhiteboardTool>();
    readonly Dictionary<WhiteboardTool, TextMeshPro> toolLabels = new Dictionary<WhiteboardTool, TextMeshPro>();
    readonly List<LineRenderer> strokes = new List<LineRenderer>();
    readonly Dictionary<int, LineRenderer> networkStrokes = new Dictionary<int, LineRenderer>();
    readonly Dictionary<LineRenderer, int> strokeIds = new Dictionary<LineRenderer, int>();
    readonly Dictionary<int, Vector3> lastStrokePoints = new Dictionary<int, Vector3>();
    readonly Color markerColor = new Color(1f, 0.86f, 0.05f, 1f);
    const string ToolMessageName = "ConstructionVR.Whiteboard.Tool";
    const string MarkerMessageName = "ConstructionVR.Whiteboard.Marker";
    const string EraseMessageName = "ConstructionVR.Whiteboard.Erase";
    const string LaserMessageName = "ConstructionVR.Whiteboard.Laser";
    const string ScaleMessageName = "ConstructionVR.Whiteboard.Scale";

    Transform layoutRoot;
    Transform buttonRoot;
    Transform drawingRoot;
    Transform backgroundRoot;
    GameObject laserDot;
    int activeStrokeId = -1;
    int nextStrokeId;
    bool wasPressedLastFrame;
    bool localLaserActive;
    bool laserVisible;
    Vector3 lastRequestedLaserPoint;
    Vector3 lastLaserPoint;
    Vector3 lastSyncedScale;
    bool networkHandlersRegistered;
    NetworkManager registeredNetworkManager;

    void Reset()
    {
        rayOrigin = transform;
        resizablePanel = GetComponent<ResizablePanelWithControllers>();
    }

    void Awake()
    {
        if (resizablePanel == null)
            resizablePanel = GetComponent<ResizablePanelWithControllers>();
    }

    void OnEnable()
    {
        drawAction.action?.Enable();
        TryRegisterNetworkHandlers();
    }

    void Start()
    {
        CreateLayout();
        ApplyActiveTool(activeTool);
        lastSyncedScale = transform.localScale;
    }

    void OnDisable()
    {
        drawAction.action?.Disable();
        UnregisterNetworkHandlers();
        SetLaserVisible(false);
    }

    void Update()
    {
        TryRegisterNetworkHandlers();
        UpdateLayout();
        SyncScaleIfChanged();

        bool isPressed = IsDrawPressed();

        if (!TryGetRaycastHit(out RaycastHit hit))
        {
            EndStroke();
            RequestLaser(Vector3.zero, false);
            wasPressedLastFrame = isPressed;
            return;
        }

        if (isPressed && TrySelectTool(hit.collider))
        {
            EndStroke();
            wasPressedLastFrame = isPressed;
            return;
        }

        if (!IsHitOnBoard(hit))
        {
            EndStroke();
            RequestLaser(Vector3.zero, false);
            wasPressedLastFrame = isPressed;
            return;
        }

        if (isPressed)
            UseActiveTool(hit);
        else
            EndStroke();

        SyncScaleIfChanged();
        wasPressedLastFrame = isPressed;
    }

    void CreateLayout()
    {
        layoutRoot = new GameObject("Whiteboard Tools").transform;
        layoutRoot.SetParent(transform.parent, false);

        buttonRoot = new GameObject("Tool Buttons").transform;
        buttonRoot.SetParent(layoutRoot, false);

        drawingRoot = new GameObject("Whiteboard Strokes").transform;
        drawingRoot.SetParent(layoutRoot, false);

        CreateToolBackground();
        CreateToolButton(WhiteboardTool.Marker, "Marker", 0);
        CreateToolButton(WhiteboardTool.Laser, "Laser", 1);
        CreateToolButton(WhiteboardTool.Eraser, "Eraser", 2);
        CreateToolButton(WhiteboardTool.Resize, "Size", 3);

        laserDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        laserDot.name = "Whiteboard Laser Dot";
        laserDot.transform.SetParent(layoutRoot, false);
        laserDot.transform.localScale = Vector3.one * 0.05f;
        Destroy(laserDot.GetComponent<Collider>());
        laserDot.GetComponent<Renderer>().material = CreateMaterial(new Color(1f, 0.04f, 0.03f, 1f));
        SetLaserVisible(false);
    }

    void CreateToolBackground()
    {
        GameObject background = GameObject.CreatePrimitive(PrimitiveType.Cube);
        background.name = "Whiteboard Tool Background";
        background.transform.SetParent(layoutRoot, false);
        background.GetComponent<Renderer>().material = CreateMaterial(new Color(0.05f, 0.055f, 0.065f, 1f));
        Destroy(background.GetComponent<Collider>());
        backgroundRoot = background.transform;
    }

    void CreateToolButton(WhiteboardTool tool, string label, int index)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = "Whiteboard " + label + " Button";
        button.transform.SetParent(buttonRoot, false);
        Renderer buttonRenderer = button.GetComponent<Renderer>();
        buttonRenderer.enabled = true;
        buttonRenderer.material = CreateMaterial(new Color(0.16f, 0.18f, 0.22f, 1f));

        Collider buttonCollider = button.GetComponent<Collider>();
        toolButtons[buttonCollider] = tool;

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(button.transform, false);
        TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3.8f;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.outlineColor = Color.black;
        text.outlineWidth = 0.12f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        labelObject.transform.localPosition = new Vector3(0f, 0f, visibleSide * 1.15f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        labelObject.transform.localScale = new Vector3(0.72f, 1f, 0.72f);
        toolLabels[tool] = text;

        PositionButton(button.transform, index);
    }

    void UpdateLayout()
    {
        if (layoutRoot == null)
            return;

        layoutRoot.SetPositionAndRotation(transform.position, transform.rotation);

        Vector3 panelScale = transform.localScale;
        layoutRoot.localScale = new Vector3(panelScale.x, panelScale.y, 1f);
        drawingRoot.localPosition = Vector3.zero;
        drawingRoot.localRotation = Quaternion.identity;
        drawingRoot.localScale = Vector3.one;

        if (backgroundRoot != null)
            PositionToolBackground();

        for (int i = 0; i < buttonRoot.childCount; i++)
            PositionButton(buttonRoot.GetChild(i), i);

        UpdateButtonHighlights();
    }

    void PositionToolBackground()
    {
        backgroundRoot.localPosition = new Vector3(0.83f, 0.095f, visibleSide * surfaceOffset * 1.3f);
        backgroundRoot.localRotation = Quaternion.identity;
        backgroundRoot.localScale = new Vector3(0.52f, 0.9f, 0.04f);
    }

    void PositionButton(Transform button, int index)
    {
        float y = 0.39f - index * 0.2f;
        button.localPosition = new Vector3(0.83f, y, visibleSide * surfaceOffset * 2.1f);
        button.localRotation = Quaternion.identity;
        button.localScale = new Vector3(0.46f, 0.18f, 0.06f);
    }

    bool TryGetRaycastHit(out RaycastHit hit)
    {
        hit = default;

        if (rayOrigin == null)
            return false;

        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            if (TryGetToolButton(hits[i].collider, out _) || IsHitOnBoard(hits[i]))
            {
                hit = hits[i];
                return true;
            }
        }

        return false;
    }

    bool IsDrawPressed()
    {
        if (drawAction.action != null && drawAction.action.IsPressed())
            return true;

        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(controllerNode);
        return device.isValid &&
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool triggerPressed) &&
            triggerPressed;
    }

    bool TrySelectTool(Collider hitCollider)
    {
        if (!TryGetToolButton(hitCollider, out WhiteboardTool tool))
            return false;

        RequestActiveTool(tool);
        return true;
    }

    bool TryGetToolButton(Collider hitCollider, out WhiteboardTool tool)
    {
        if (hitCollider != null && toolButtons.TryGetValue(hitCollider, out tool))
            return true;

        tool = WhiteboardTool.Marker;
        return false;
    }

    bool IsHitOnBoard(RaycastHit hit)
    {
        if (hit.collider == null)
            return false;

        Transform hitTransform = hit.collider.transform;
        return hitTransform == transform || hitTransform.IsChildOf(transform);
    }

    void UseActiveTool(RaycastHit hit)
    {
        if (activeTool == WhiteboardTool.Resize)
            return;

        Vector3 localPoint = transform.InverseTransformPoint(hit.point);
        localPoint.z = visibleSide * surfaceOffset;

        switch (activeTool)
        {
            case WhiteboardTool.Marker:
                AddMarkerPoint(localPoint);
                RequestLaser(Vector3.zero, false);
                break;
            case WhiteboardTool.Laser:
                EndStroke();
                RequestLaser(localPoint, true);
                break;
            case WhiteboardTool.Eraser:
                EndStroke();
                RequestEraseNear(localPoint);
                RequestLaser(Vector3.zero, false);
                break;
        }
    }

    void AddMarkerPoint(Vector3 localPoint)
    {
        if (activeStrokeId < 0)
            activeStrokeId = CreateStrokeId();

        if (lastStrokePoints.TryGetValue(activeStrokeId, out Vector3 lastPoint) &&
            Vector3.Distance(lastPoint, localPoint) < minPointDistance)
            return;

        lastStrokePoints[activeStrokeId] = localPoint;
        RequestMarkerPoint(activeStrokeId, localPoint);
    }

    int CreateStrokeId()
    {
        ulong clientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        unchecked
        {
            return ((int)clientId * 100000) + nextStrokeId++;
        }
    }

    void RequestMarkerPoint(int strokeId, Vector3 localPoint)
    {
        ApplyMarkerPoint(strokeId, localPoint);
        SendMarkerMessage(strokeId, localPoint);
    }

    void SendMarkerMessage(int strokeId, Vector3 localPoint)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(strokeId);
        writer.WriteValueSafe(localPoint);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(MarkerMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(MarkerMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleMarkerMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out int strokeId);
        reader.ReadValueSafe(out Vector3 localPoint);
        ApplyMarkerPoint(strokeId, localPoint);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastMarkerMessage(strokeId, localPoint);
    }

    void BroadcastMarkerMessage(int strokeId, Vector3 localPoint)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(strokeId);
        writer.WriteValueSafe(localPoint);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(MarkerMessageName, writer);
    }

    void ApplyMarkerPoint(int strokeId, Vector3 localPoint)
    {
        LineRenderer stroke = GetOrCreateStroke(strokeId, markerColor, markerWidth);
        int count = stroke.positionCount;

        if (count > 0 && Vector3.Distance(stroke.GetPosition(count - 1), localPoint) < minPointDistance)
            return;

        stroke.positionCount = count + 1;
        stroke.SetPosition(count, localPoint);
    }

    LineRenderer GetOrCreateStroke(int strokeId, Color color, float width)
    {
        if (networkStrokes.TryGetValue(strokeId, out LineRenderer existingStroke) && existingStroke != null)
            return existingStroke;

        LineRenderer line = CreateStroke(color, width);
        networkStrokes[strokeId] = line;
        strokeIds[line] = strokeId;
        return line;
    }

    LineRenderer CreateStroke(Color color, float width)
    {
        GameObject strokeObject = new GameObject(activeTool + " Stroke");
        strokeObject.transform.SetParent(drawingRoot, false);

        LineRenderer line = strokeObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.positionCount = 0;
        line.material = CreateMaterial(color);
        line.startColor = color;
        line.endColor = color;
        line.startWidth = width;
        line.endWidth = width;
        line.numCapVertices = 6;
        line.numCornerVertices = 6;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        strokes.Add(line);
        return line;
    }

    void EndStroke()
    {
        activeStrokeId = -1;
    }

    void RequestEraseNear(Vector3 localPoint)
    {
        if (!TryGetStrokeNear(localPoint, out int strokeId))
            return;

        ApplyEraseStroke(strokeId);
        SendEraseMessage(strokeId);
    }

    void SendEraseMessage(int strokeId)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe(strokeId);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(EraseMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(EraseMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleEraseMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out int strokeId);
        ApplyEraseStroke(strokeId);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastEraseMessage(strokeId);
    }

    void BroadcastEraseMessage(int strokeId)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe(strokeId);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(EraseMessageName, writer);
    }

    bool TryGetStrokeNear(Vector3 localPoint, out int strokeId)
    {
        for (int i = strokes.Count - 1; i >= 0; i--)
        {
            LineRenderer stroke = strokes[i];
            if (stroke == null)
            {
                strokes.RemoveAt(i);
                continue;
            }

            if (!StrokeHasPointNear(stroke, localPoint))
                continue;

            if (strokeIds.TryGetValue(stroke, out strokeId))
                return true;
        }

        strokeId = -1;
        return false;
    }

    void ApplyEraseStroke(int strokeId)
    {
        if (!networkStrokes.TryGetValue(strokeId, out LineRenderer stroke) || stroke == null)
            return;

        strokes.Remove(stroke);
        strokeIds.Remove(stroke);
        networkStrokes.Remove(strokeId);
        lastStrokePoints.Remove(strokeId);
        Destroy(stroke.gameObject);
    }

    bool StrokeHasPointNear(LineRenderer stroke, Vector3 localPoint)
    {
        for (int i = 0; i < stroke.positionCount; i++)
        {
            if (Vector3.Distance(stroke.GetPosition(i), localPoint) <= eraserRadius)
                return true;
        }

        return false;
    }

    void RequestLaser(Vector3 localPoint, bool visible)
    {
        if (!visible && !localLaserActive)
            return;

        if (visible && localLaserActive && Vector3.Distance(lastRequestedLaserPoint, localPoint) < minPointDistance)
            return;

        lastRequestedLaserPoint = localPoint;
        localLaserActive = visible;

        ApplyLaser(localPoint, visible);
        SendLaserMessage(localPoint, visible);
    }

    void SendLaserMessage(Vector3 localPoint, bool visible)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(localPoint);
        writer.WriteValueSafe(visible);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(LaserMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(LaserMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleLaserMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out Vector3 localPoint);
        reader.ReadValueSafe(out bool visible);
        ApplyLaser(localPoint, visible);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastLaserMessage(localPoint, visible);
    }

    void BroadcastLaserMessage(Vector3 localPoint, bool visible)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(localPoint);
        writer.WriteValueSafe(visible);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(LaserMessageName, writer);
    }

    void ApplyLaser(Vector3 localPoint, bool visible)
    {
        if (laserDot == null)
            return;

        laserVisible = visible;

        if (visible)
        {
            laserDot.transform.localPosition = localPoint;
            lastLaserPoint = localPoint;
        }

        SetLaserVisible(visible);
    }

    void SetLaserVisible(bool visible)
    {
        if (laserDot != null)
            laserDot.SetActive(visible);
    }

    void RequestActiveTool(WhiteboardTool tool)
    {
        ApplyActiveTool(tool);
        SendToolMessage(tool);
    }

    void SendToolMessage(WhiteboardTool tool)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)tool);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(ToolMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(ToolMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleToolMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out int toolIndex);
        WhiteboardTool tool = (WhiteboardTool)Mathf.Clamp(toolIndex, 0, 3);

        ApplyActiveTool(tool);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastToolMessage(tool);
    }

    void BroadcastToolMessage(WhiteboardTool tool)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)tool);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(ToolMessageName, writer);
    }

    void ApplyActiveTool(WhiteboardTool tool)
    {
        activeTool = tool;

        if (resizablePanel != null)
            resizablePanel.enabled = activeTool == WhiteboardTool.Resize;

        localLaserActive = false;
        laserVisible = false;
        EndStroke();
        SetLaserVisible(false);
        UpdateButtonHighlights();
    }

    void SyncScaleIfChanged()
    {
        Vector3 currentScale = transform.localScale;
        if (Vector3.Distance(currentScale, lastSyncedScale) < 0.001f)
            return;

        lastSyncedScale = currentScale;

        SendScaleMessage(currentScale);
    }

    void SendScaleMessage(Vector3 scale)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(scale);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(ScaleMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(ScaleMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleScaleMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out Vector3 scale);
        ApplyScale(scale);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastScaleMessage(scale);
    }

    void BroadcastScaleMessage(Vector3 scale)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(scale);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(ScaleMessageName, writer);
    }

    void ApplyScale(Vector3 scale)
    {
        transform.localScale = scale;
        lastSyncedScale = scale;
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
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ToolMessageName, HandleToolMessage);
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(MarkerMessageName, HandleMarkerMessage);
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(EraseMessageName, HandleEraseMessage);
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(LaserMessageName, HandleLaserMessage);
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ScaleMessageName, HandleScaleMessage);
        registeredNetworkManager = networkManager;
        networkHandlersRegistered = true;
    }

    void UnregisterNetworkHandlers()
    {
        if (!networkHandlersRegistered || registeredNetworkManager == null || registeredNetworkManager.CustomMessagingManager == null)
            return;

        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ToolMessageName);
        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(MarkerMessageName);
        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(EraseMessageName);
        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(LaserMessageName);
        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ScaleMessageName);
        registeredNetworkManager = null;
        networkHandlersRegistered = false;
    }

    void UpdateButtonHighlights()
    {
        foreach (KeyValuePair<Collider, WhiteboardTool> pair in toolButtons)
        {
            Transform button = pair.Key.transform;
            button.localScale = new Vector3(0.46f, 0.18f, 0.06f);
            bool selected = pair.Value == activeTool;

            if (button.TryGetComponent(out Renderer buttonRenderer))
                buttonRenderer.material.color = selected ? new Color(1f, 0.82f, 0.18f, 1f) : new Color(0.16f, 0.18f, 0.22f, 1f);

            if (toolLabels.TryGetValue(pair.Value, out TextMeshPro label))
            {
                string labelText = pair.Value.ToString();
                label.text = labelText;
                label.color = selected ? Color.black : Color.white;
                label.outlineWidth = selected ? 0.03f : 0.12f;
                label.fontStyle = FontStyles.Bold;
            }
        }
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
}
