using System.Collections;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class EnvironmentObjectInfoHotspots : MonoBehaviour
{
    class HotspotInfo
    {
        public string pathHint;
        public string displayName;
        public string details;
    }

    static readonly HotspotInfo[] Hotspots =
    {
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Floor_03 (7)",
            displayName = "Concrete Floor",
            details = "Concrete Floor\nH: 0.3m  W: 4m\nUse: elevated slab/floor area\nSustainability: durable and long-lasting; greener with recycled aggregate or low-carbon cement."
        },
        new HotspotInfo
        {
            pathHint = "props/SM_Prop_Concrete_Slab_Pile_01",
            displayName = "Slab Pile",
            details = "Concrete Slab Pile\nH: 1m  W: 2m\nUse: stored precast slabs\nSustainability: reusable if handled carefully; material impact is high unless reused or made with lower-carbon mix."
        },
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Pillar_03 (1)",
            displayName = "Concrete Pillar",
            details = "Concrete Pillar\nH: 4m  W: 0.6m\nUse: vertical load support\nSustainability: efficient structure with a long service life; greener when optimized for less material."
        },
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Wall_01",
            displayName = "Concrete Wall",
            details = "Concrete Wall\nH: 3m  W: 4m\nUse: enclosure/divider wall\nSustainability: good thermal mass and durability; greener with recycled content and local sourcing."
        },
        new HotspotInfo
        {
            pathHint = "building/SM_Bld_Concrete_Floor_03 (4)",
            displayName = "Concrete Floor",
            details = "Concrete Floor\nH: 0.3m  W: 4m\nUse: floor deck/platform\nSustainability: durable and low-maintenance; best environmental fit when reused or poured with low-carbon cement."
        }
    };

    readonly List<GameObject> createdHotspots = new List<GameObject>();
    Transform fullEnvironment;
    Coroutine buildRoutine;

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
        Vector3 worldPosition = bounds.center + Vector3.up * (bounds.extents.y + 0.45f);

        GameObject canvasObject = new GameObject($"{info.displayName} Info Hotspot", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(EnvironmentInfoBillboard));
        canvasObject.transform.SetParent(target, true);
        canvasObject.transform.position = worldPosition;
        canvasObject.transform.localScale = Vector3.one * 0.01f;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 30;
        if (Camera.main != null)
            canvas.worldCamera = Camera.main;
        TryAddTrackedDeviceRaycaster(canvasObject);

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(280f, 160f);

        GameObject panel = CreatePanel(canvasObject.transform, info.details);
        panel.SetActive(false);

        Button button = CreateArrowButton(canvasObject.transform);
        button.onClick.AddListener(() => panel.SetActive(!panel.activeSelf));

        return canvasObject;
    }

    void TryAddTrackedDeviceRaycaster(GameObject canvasObject)
    {
        Type raycasterType = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
        if (raycasterType != null && canvasObject.GetComponent(raycasterType) == null)
            canvasObject.AddComponent(raycasterType);
    }

    Button CreateArrowButton(Transform parent)
    {
        GameObject buttonObject = new GameObject("Info Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(30f, 30f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.18f, 0.2f, 0.23f, 0.96f);
        image.raycastTarget = true;

        GameObject textObject = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(buttonObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = ">";
        text.fontSize = 20f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        return buttonObject.GetComponent<Button>();
    }

    GameObject CreatePanel(Transform parent, string details)
    {
        GameObject panelObject = new GameObject("Object Info Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(22f, 0f);
        rect.sizeDelta = new Vector2(250f, 112f);

        Image image = panelObject.GetComponent<Image>();
        image.color = new Color(0.02f, 0.025f, 0.03f, 0.96f);
        image.raycastTarget = true;

        GameObject textObject = new GameObject("Details Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panelObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(10f, 8f);
        textRect.offsetMax = new Vector2(-10f, -8f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = details;
        text.fontSize = 10f;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.color = Color.white;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;

        return panelObject;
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
