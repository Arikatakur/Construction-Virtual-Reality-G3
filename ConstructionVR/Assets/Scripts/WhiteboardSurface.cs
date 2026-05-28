using System.Collections.Generic;
using TMPro;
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
    readonly Color markerColor = new Color(1f, 0.86f, 0.05f, 1f);

    Transform layoutRoot;
    Transform buttonRoot;
    Transform drawingRoot;
    Transform backgroundRoot;
    GameObject laserDot;
    LineRenderer currentStroke;
    bool wasPressedLastFrame;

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
    }

    void Start()
    {
        CreateLayout();
        SetActiveTool(activeTool);
    }

    void OnDisable()
    {
        drawAction.action?.Disable();
        SetLaserVisible(false);
    }

    void Update()
    {
        UpdateLayout();

        bool isPressed = IsDrawPressed();

        if (!TryGetRaycastHit(out RaycastHit hit))
        {
            EndStroke();
            SetLaserVisible(false);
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
            SetLaserVisible(false);
            wasPressedLastFrame = isPressed;
            return;
        }

        if (isPressed)
            UseActiveTool(hit);
        else
            EndStroke();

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
        background.GetComponent<Renderer>().material = CreateMaterial(new Color(0.92f, 0.92f, 0.9f, 1f));
        Destroy(background.GetComponent<Collider>());
        backgroundRoot = background.transform;
    }

    void CreateToolButton(WhiteboardTool tool, string label, int index)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = "Whiteboard " + label + " Button";
        button.transform.SetParent(buttonRoot, false);
        Renderer buttonRenderer = button.GetComponent<Renderer>();
        buttonRenderer.enabled = false;

        Collider buttonCollider = button.GetComponent<Collider>();
        toolButtons[buttonCollider] = tool;

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(button.transform, false);
        TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3.8f;
        text.color = Color.black;
        text.enableWordWrapping = false;
        labelObject.transform.localPosition = new Vector3(0f, 0f, visibleSide * 0.62f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        labelObject.transform.localScale = Vector3.one * 0.4f;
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
        backgroundRoot.localPosition = new Vector3(0.85f, 0.095f, visibleSide * surfaceOffset * 1.35f);
        backgroundRoot.localRotation = Quaternion.identity;
        backgroundRoot.localScale = new Vector3(0.42f, 0.86f, 0.035f);
    }

    void PositionButton(Transform button, int index)
    {
        float y = 0.39f - index * 0.2f;
        button.localPosition = new Vector3(0.85f, y, visibleSide * surfaceOffset * 2f);
        button.localRotation = Quaternion.identity;
        button.localScale = new Vector3(0.38f, 0.17f, 0.055f);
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

        SetActiveTool(tool);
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
                AddPoint(localPoint, markerColor, markerWidth);
                SetLaserVisible(false);
                break;
            case WhiteboardTool.Laser:
                EndStroke();
                ShowLaser(localPoint);
                break;
            case WhiteboardTool.Eraser:
                EndStroke();
                EraseNear(localPoint);
                SetLaserVisible(false);
                break;
        }
    }

    void AddPoint(Vector3 localPoint, Color color, float width)
    {
        if (currentStroke == null)
            currentStroke = CreateStroke(color, width);

        int count = currentStroke.positionCount;
        if (count > 0 && Vector3.Distance(currentStroke.GetPosition(count - 1), localPoint) < minPointDistance)
            return;

        currentStroke.positionCount = count + 1;
        currentStroke.SetPosition(count, localPoint);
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
        currentStroke = null;
    }

    void EraseNear(Vector3 localPoint)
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

            Destroy(stroke.gameObject);
            strokes.RemoveAt(i);
            return;
        }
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

    void ShowLaser(Vector3 localPoint)
    {
        if (laserDot == null)
            return;

        laserDot.transform.localPosition = localPoint;
        SetLaserVisible(true);
    }

    void SetLaserVisible(bool visible)
    {
        if (laserDot != null)
            laserDot.SetActive(visible);
    }

    void SetActiveTool(WhiteboardTool tool)
    {
        activeTool = tool;

        if (resizablePanel != null)
            resizablePanel.enabled = activeTool == WhiteboardTool.Resize;

        EndStroke();
        SetLaserVisible(false);
        UpdateButtonHighlights();
    }

    void UpdateButtonHighlights()
    {
        foreach (KeyValuePair<Collider, WhiteboardTool> pair in toolButtons)
        {
            Transform button = pair.Key.transform;
            button.localScale = new Vector3(0.38f, 0.17f, 0.055f);

            if (toolLabels.TryGetValue(pair.Value, out TextMeshPro label))
            {
                string labelText = pair.Value.ToString();
                label.text = pair.Value == activeTool ? "> " + labelText : labelText;
                label.fontStyle = pair.Value == activeTool ? FontStyles.Bold : FontStyles.Normal;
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
