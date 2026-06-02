using System.Collections;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EnvironmentObjectInfoHotspots : MonoBehaviour
{
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    static readonly int GuiZTestModeId = Shader.PropertyToID("unity_GUIZTestMode");
    static Material alwaysVisibleUiMaterial;

    class HotspotInfo
    {
        public string pathHint;
        public string displayName;
        public string details;
        public Vector3 worldOffset;
    }

    static readonly HotspotInfo[] Hotspots =
    {
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Floor_03 (7)",
            displayName = "Concrete Floor",
            details = "Concrete Floor\nH: 0.3m  W: 4m\nUse: elevated slab/floor area\nMade with: cement, sand, gravel and steel reinforcement.\nSustainability: the cement in it is energy-intensive to make and releases CO2, so a fresh pour has a high carbon footprint. Its long, low-maintenance life spreads that cost over decades, and it gets greener with recycled aggregate or low-carbon cement.",
            worldOffset = new Vector3(-1.25f, 1.05f, -0.8f)
        },
        new HotspotInfo
        {
            pathHint = "props/SM_Prop_Concrete_Slab_Pile_01",
            displayName = "Slab Pile",
            details = "Concrete Slab Pile\nH: 1m  W: 2m\nUse: stored precast slabs\nMade with: cement, sand, gravel and steel reinforcement.\nSustainability: cement production releases a lot of CO2, so new slabs have a high carbon footprint. They get greener when reused, made with recycled aggregate, or poured with low-carbon cement.",
            worldOffset = new Vector3(1.15f, 1f, 0.9f)
        },
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Pillar_03 (1)",
            displayName = "Concrete Pillar",
            details = "Concrete Pillar\nH: 4m  W: 0.6m\nUse: vertical load support\nMade with: cement, sand, gravel and steel reinforcement.\nSustainability: making the cement and steel inside it produces a lot of CO2, so it carries a high carbon footprint. Because it carries heavy loads for a very long service life, that impact is spread out, and it gets greener when slimmed down to use less material or cast with low-carbon cement.",
            worldOffset = new Vector3(1.05f, -1.65f, 1.3f)
        },
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Floor_03 (4)",
            displayName = "Concrete Floor",
            details = "Concrete Floor\nH: 0.3m  W: 4m\nUse: floor deck/platform\nMade with: cement, sand, gravel and steel reinforcement.\nSustainability: the cement used to bind it gives off CO2 as it is produced, so a new deck starts with a high carbon footprint. It is durable and low-maintenance, so it lasts for decades, and it is greenest when reused or poured with recycled aggregate or low-carbon cement.",
            worldOffset = new Vector3(1.25f, 1.05f, -1f)
        }
    };

    readonly List<GameObject> createdHotspots = new List<GameObject>();
    Transform fullEnvironment;
    Coroutine buildRoutine;
    EnvironmentFloatingInfoPanel floatingPanel;
    string activeDetails;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateRuntimeInstance()
    {
        if (FindAnyObjectByType<EnvironmentObjectInfoHotspots>() != null)
            return;

        GameObject instance = new GameObject("Environment Object Info Hotspots");
        instance.AddComponent<EnvironmentObjectInfoHotspots>();
        DontDestroyOnLoad(instance);
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ScheduleBuild();
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ScheduleBuild();
    }

    void ScheduleBuild()
    {
        if (buildRoutine != null)
            StopCoroutine(buildRoutine);

        buildRoutine = StartCoroutine(BuildWhenEnvironmentIsReady());
    }

    IEnumerator BuildWhenEnvironmentIsReady()
    {
        for (int i = 0; i < 120; i++)
        {
            fullEnvironment = FindFullEnvironment();
            if (fullEnvironment != null)
                break;

            yield return null;
        }

        if (fullEnvironment == null)
        {
            buildRoutine = null;
            yield break;
        }

        BuildHotspots();
        buildRoutine = null;
    }

    void BuildHotspots()
    {
        ClearHotspots();

        foreach (HotspotInfo info in Hotspots)
        {
            Transform target = FindTarget(info.pathHint);
            if (target == null)
            {
                Debug.LogWarning($"Could not find environment object hotspot target '{info.pathHint}'.", this);
                continue;
            }

            createdHotspots.Add(CreateHotspot(target, info));
        }
    }

    void ClearHotspots()
    {
        foreach (GameObject hotspot in createdHotspots)
        {
            if (hotspot != null)
                Destroy(hotspot);
        }

        createdHotspots.Clear();
    }

    Transform FindFullEnvironment()
    {
        GameObject found = GameObject.Find("FullEnvironment");
        if (found != null)
            return found.transform;

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (Transform candidate in allTransforms)
        {
            if (candidate.name == "FullEnvironment")
                return candidate;
        }

        return null;
    }

    Transform FindTarget(string pathHint)
    {
        if (fullEnvironment == null || string.IsNullOrWhiteSpace(pathHint))
            return null;

        string[] parts = pathHint.Split('/');
        string branchHint = parts.Length > 1 ? parts[0] : string.Empty;
        string objectName = parts[parts.Length - 1];

        Transform exact = null;
        Transform softMatch = null;
        Transform[] children = fullEnvironment.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child == fullEnvironment)
                continue;

            if (!IsInBranch(child, branchHint))
                continue;

            if (child.name == objectName)
                exact = child;
            else if (softMatch == null && NameMatchesWithoutUnitySuffix(child.name, objectName))
                softMatch = child;
        }

        return exact != null ? exact : softMatch;
    }

    bool IsInBranch(Transform candidate, string branchHint)
    {
        if (string.IsNullOrWhiteSpace(branchHint))
            return true;

        Transform current = candidate.parent;
        while (current != null && current != fullEnvironment)
        {
            if (current.name.Equals(branchHint, System.StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.parent;
        }

        return false;
    }

    bool NameMatchesWithoutUnitySuffix(string candidate, string expected)
    {
        string candidateBase = StripUnitySuffix(candidate);
        string expectedBase = StripUnitySuffix(expected);
        return candidateBase == expectedBase || candidate.StartsWith(expectedBase + " (");
    }

    string StripUnitySuffix(string value)
    {
        int suffixStart = value.LastIndexOf(" (", System.StringComparison.Ordinal);
        if (suffixStart < 0 || !value.EndsWith(")", System.StringComparison.Ordinal))
            return value;

        return value.Substring(0, suffixStart);
    }

    GameObject CreateHotspot(Transform target, HotspotInfo info)
    {
        Bounds bounds = CalculateBounds(target);
        Vector3 worldPosition = bounds.center + Vector3.up * (bounds.extents.y + 0.65f) + info.worldOffset;

        GameObject canvasObject = new GameObject($"{info.displayName} Info Hotspot", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(EnvironmentInfoBillboard));
        canvasObject.transform.SetParent(target, true);
        canvasObject.transform.position = worldPosition;
        canvasObject.transform.localScale = Vector3.one * 0.012f;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500;
        if (Camera.main != null)
            canvas.worldCamera = Camera.main;
        TryAddTrackedDeviceRaycaster(canvasObject);

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(330f, 170f);

        Button button = CreateLabelButton(canvasObject.transform, info.displayName);
        button.onClick.AddListener(() => ToggleFloatingPanel(info.details));

        return canvasObject;
    }

    void TryAddTrackedDeviceRaycaster(GameObject canvasObject)
    {
        Type raycasterType = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
        if (raycasterType != null && canvasObject.GetComponent(raycasterType) == null)
            canvasObject.AddComponent(raycasterType);
    }

    Button CreateLabelButton(Transform parent, string label)
    {
        GameObject buttonObject = new GameObject("Info Label Toggle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(170f, 36f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.04f, 0.05f, 0.06f, 0.96f);
        image.material = GetAlwaysVisibleUiMaterial();
        image.raycastTarget = true;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(buttonObject.transform, false);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(10f, 0f);
        labelRect.offsetMax = new Vector2(-42f, 0f);

        TextMeshProUGUI labelText = labelObject.GetComponent<TextMeshProUGUI>();
        labelText.text = label;
        labelText.fontSize = 15f;
        labelText.fontStyle = FontStyles.Bold;
        labelText.alignment = TextAlignmentOptions.MidlineLeft;
        labelText.color = Color.white;
        labelText.enableAutoSizing = true;
        labelText.fontSizeMin = 10f;
        labelText.fontSizeMax = 15f;
        labelText.fontMaterial = CreateAlwaysVisibleMaterial(labelText.fontSharedMaterial);
        labelText.raycastTarget = false;

        GameObject arrowObject = new GameObject("Arrow Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        arrowObject.transform.SetParent(buttonObject.transform, false);

        RectTransform arrowRect = arrowObject.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(1f, 0.5f);
        arrowRect.anchorMax = new Vector2(1f, 0.5f);
        arrowRect.pivot = new Vector2(1f, 0.5f);
        arrowRect.anchoredPosition = new Vector2(-4f, 0f);
        arrowRect.sizeDelta = new Vector2(32f, 28f);

        Image arrowImage = arrowObject.GetComponent<Image>();
        arrowImage.color = new Color(1f, 0.79f, 0.12f, 1f);
        arrowImage.material = GetAlwaysVisibleUiMaterial();
        arrowImage.raycastTarget = false;

        GameObject textObject = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(arrowObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = ">";
        text.fontSize = 20f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.fontMaterial = CreateAlwaysVisibleMaterial(text.fontSharedMaterial);
        text.raycastTarget = false;

        return buttonObject.GetComponent<Button>();
    }

    void ToggleFloatingPanel(string details)
    {
        if (floatingPanel != null && floatingPanel.gameObject.activeSelf && activeDetails == details)
        {
            HideFloatingPanel();
            return;
        }

        if (floatingPanel == null)
            floatingPanel = CreateFloatingPanel();

        activeDetails = details;
        floatingPanel.SetDetails(details);
        floatingPanel.gameObject.SetActive(true);
    }

    void HideFloatingPanel()
    {
        if (floatingPanel != null)
            floatingPanel.gameObject.SetActive(false);

        activeDetails = null;
    }

    EnvironmentFloatingInfoPanel CreateFloatingPanel()
    {
        GameObject canvasObject = new GameObject("Floating Object Info Panel", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(EnvironmentFloatingInfoPanel));
        DontDestroyOnLoad(canvasObject);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 600;
        if (Camera.main != null)
            canvas.worldCamera = Camera.main;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(340f, 200f);
        canvasObject.transform.localScale = Vector3.one * 0.0026f;

        TryAddTrackedDeviceRaycaster(canvasObject);

        GameObject panelObject = new GameObject("Object Info Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(canvasObject.transform, false);

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = panelObject.GetComponent<Image>();
        image.color = new Color(0.02f, 0.025f, 0.03f, 0.96f);
        image.material = GetAlwaysVisibleUiMaterial();
        image.raycastTarget = true;

        Button closeButton = CreateCloseButton(panelObject.transform);
        closeButton.onClick.AddListener(HideFloatingPanel);

        GameObject textObject = new GameObject("Details Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panelObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12f, 10f);
        textRect.offsetMax = new Vector2(-42f, -10f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.name = "Floating Details Text";
        text.fontSize = 18f;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.color = Color.white;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.enableAutoSizing = true;
        text.fontSizeMin = 9f;
        text.fontSizeMax = 18f;
        text.fontMaterial = CreateAlwaysVisibleMaterial(text.fontSharedMaterial);
        text.raycastTarget = false;

        EnvironmentFloatingInfoPanel panel = canvasObject.GetComponent<EnvironmentFloatingInfoPanel>();
        panel.Initialize(text, 1f, -0.08f);
        canvasObject.SetActive(false);
        return panel;
    }

    Button CreateCloseButton(Transform parent)
    {
        GameObject buttonObject = new GameObject("Close Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-8f, -8f);
        rect.sizeDelta = new Vector2(30f, 30f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(1f, 0.79f, 0.12f, 1f);
        image.material = GetAlwaysVisibleUiMaterial();
        image.raycastTarget = true;

        GameObject textObject = new GameObject("X", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(buttonObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = "X";
        text.fontSize = 18f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.black;
        text.fontMaterial = CreateAlwaysVisibleMaterial(text.fontSharedMaterial);
        text.raycastTarget = false;

        return buttonObject.GetComponent<Button>();
    }

    static Material GetAlwaysVisibleUiMaterial()
    {
        if (alwaysVisibleUiMaterial != null)
            return alwaysVisibleUiMaterial;

        Shader shader = Shader.Find("UI/Default");
        if (shader == null)
            return null;

        alwaysVisibleUiMaterial = new Material(shader)
        {
            name = "Hotspot Always Visible UI",
            hideFlags = HideFlags.HideAndDontSave
        };
        ConfigureAlwaysVisibleMaterial(alwaysVisibleUiMaterial);
        return alwaysVisibleUiMaterial;
    }

    static Material CreateAlwaysVisibleMaterial(Material source)
    {
        if (source == null)
            return null;

        Material material = new Material(source)
        {
            name = $"{source.name} Always Visible",
            hideFlags = HideFlags.HideAndDontSave
        };
        ConfigureAlwaysVisibleMaterial(material);
        return material;
    }

    static void ConfigureAlwaysVisibleMaterial(Material material)
    {
        if (material == null)
            return;

        int always = (int)CompareFunction.Always;
        if (material.HasProperty(ZTestId))
            material.SetInt(ZTestId, always);
        if (material.HasProperty(GuiZTestModeId))
            material.SetInt(GuiZTestModeId, always);

        material.renderQueue = (int)RenderQueue.Overlay;
    }

    Bounds CalculateBounds(Transform target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(target.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }
}

public class EnvironmentInfoBillboard : MonoBehaviour
{
    void LateUpdate()
    {
        Camera camera = Camera.main;
        if (camera == null)
            return;

        Vector3 direction = transform.position - camera.transform.position;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }
}

public class EnvironmentFloatingInfoPanel : MonoBehaviour
{
    TextMeshProUGUI detailsText;
    float distance = 1f;
    float verticalOffset = -0.08f;

    public void Initialize(TextMeshProUGUI text, float panelDistance, float panelVerticalOffset)
    {
        detailsText = text;
        distance = panelDistance;
        verticalOffset = panelVerticalOffset;
    }

    public void SetDetails(string details)
    {
        if (detailsText != null)
            detailsText.text = details;
    }

    void LateUpdate()
    {
        Camera camera = Camera.main;
        if (camera == null)
            return;

        Transform cameraTransform = camera.transform;
        transform.position = cameraTransform.position + cameraTransform.forward * distance + cameraTransform.up * verticalOffset;
        transform.rotation = Quaternion.LookRotation(transform.position - cameraTransform.position, cameraTransform.up);
    }
}
