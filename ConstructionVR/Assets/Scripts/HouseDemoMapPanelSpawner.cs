using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class HouseDemoMapPanelSpawner : MonoBehaviour
{
    enum Site
    {
        ConstructionSite,
        HouseDemo
    }

    [SerializeField] string panelName = "Meeting Table Square Panel";
    [SerializeField] string constructionRootName = "FullEnvironment";
    [SerializeField] string constructionBoundsName = "Cube";
    [SerializeField] string houseRootName = "House_const";
    [SerializeField] Transform housePlanCamera;
    [SerializeField] string housePlanCameraName = "cam4";
    [SerializeField] Transform houseViewOneCamera;
    [SerializeField] string houseViewOneName = "cam1";
    [SerializeField] Transform houseViewTwoCamera;
    [SerializeField] string houseViewTwoName = "cam2";
    [SerializeField] Transform houseViewThreeCamera;
    [SerializeField] string houseViewThreeName = "cam3";
    [SerializeField] Transform rayOrigin;
    [SerializeField] float maxRayDistance = 100f;
    [SerializeField] XRNode controllerNode = XRNode.RightHand;
    [SerializeField] InputActionProperty selectSiteAction;
    [SerializeField] float titleVisibleSide = 1f;
    [SerializeField] float titleSurfaceOffset = 0.015f;

    readonly Dictionary<Collider, Site> siteButtons = new Dictionary<Collider, Site>();
    readonly Dictionary<Site, TextMeshPro> siteLabels = new Dictionary<Site, TextMeshPro>();
    const string SiteMessageName = "ConstructionVR.SiteMapPanel.Site";

    Transform panel;
    EnvironmentMapPanel mapPanel;
    Transform selectorRoot;
    Transform titleButton;
    Transform dropdownRoot;
    TextMeshPro titleText;
    bool dropdownOpen;
    bool wasSelectPressedLastFrame;
    bool networkHandlersRegistered;
    NetworkManager registeredNetworkManager;
    Site activeSite = Site.ConstructionSite;

    IEnumerator Start()
    {
        yield return WaitAndInitialize();
    }

    void LateUpdate()
    {
        TryRegisterNetworkHandlers();
        UpdateSelectorLayout();
        HandleSiteSelection();
    }

    void OnEnable()
    {
        selectSiteAction.action?.Enable();
    }

    void OnDisable()
    {
        selectSiteAction.action?.Disable();
        UnregisterNetworkHandlers();
        DestroySelector();
    }

    void OnDestroy()
    {
        UnregisterNetworkHandlers();
        DestroySelector();
    }

    IEnumerator WaitAndInitialize()
    {
        for (int i = 0; i < 240; i++)
        {
            GameObject panelObject = GameObject.Find(panelName);
            if (panelObject != null)
            {
                panel = panelObject.transform;
                mapPanel = panelObject.GetComponent<EnvironmentMapPanel>();
                if (mapPanel == null)
                    mapPanel = panelObject.AddComponent<EnvironmentMapPanel>();

                if (rayOrigin == null)
                    rayOrigin = FindRayOrigin();

                CreateSelector();
                ApplySite(activeSite);
                yield break;
            }

            yield return null;
        }
    }

    void CreateSelector()
    {
        if (selectorRoot != null || panel == null)
            return;

        selectorRoot = new GameObject("Site Map Selector").transform;
        selectorRoot.SetParent(panel.parent, false);

        titleButton = CreateButton(selectorRoot, "Site Title Button", Site.ConstructionSite, true);
        titleText = titleButton.GetComponentInChildren<TextMeshPro>();

        dropdownRoot = new GameObject("Site Dropdown").transform;
        dropdownRoot.SetParent(selectorRoot, false);
        CreateButton(dropdownRoot, "Construction Site Button", Site.ConstructionSite, false);
        CreateButton(dropdownRoot, "House Demo Button", Site.HouseDemo, false);
        dropdownRoot.gameObject.SetActive(false);

        UpdateSelectorLabels();
    }

    Transform CreateButton(Transform parent, string name, Site site, bool isTitle)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = name;
        button.transform.SetParent(parent, false);
        button.GetComponent<Renderer>().material = CreateMaterial(isTitle ? new Color(1f, 0.82f, 0.18f, 1f) : new Color(0.16f, 0.18f, 0.22f, 1f));

        Collider buttonCollider = button.GetComponent<Collider>();
        siteButtons[buttonCollider] = site;

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(button.transform, false);
        TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
        text.text = GetSiteLabel(site);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = isTitle ? 1.8f : 3.4f;
        text.fontStyle = FontStyles.Bold;
        text.color = isTitle ? Color.black : Color.white;
        text.outlineColor = Color.black;
        text.outlineWidth = isTitle ? 0.03f : 0.12f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        labelObject.transform.localPosition = new Vector3(0f, 0f, titleVisibleSide * 1.15f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        float labelScale = isTitle ? 0.48f : GetDropdownLabelScale(site);
        labelObject.transform.localScale = new Vector3(labelScale, 1f, labelScale);

        if (!isTitle)
            siteLabels[site] = text;

        return button.transform;
    }

    void UpdateSelectorLayout()
    {
        if (selectorRoot == null || panel == null)
            return;

        selectorRoot.SetPositionAndRotation(panel.position, panel.rotation);
        Vector3 panelScale = panel.localScale;
        selectorRoot.localScale = new Vector3(panelScale.x, panelScale.y, 1f);

        if (titleButton != null)
        {
            titleButton.localPosition = new Vector3(0f, 0.67f, titleVisibleSide * titleSurfaceOffset * 2.1f);
            titleButton.localRotation = Quaternion.identity;
            titleButton.localScale = new Vector3(0.9f, 0.17f, 0.06f);
        }

        if (dropdownRoot != null)
        {
            dropdownRoot.localPosition = Vector3.zero;
            dropdownRoot.localRotation = Quaternion.identity;

            for (int i = 0; i < dropdownRoot.childCount; i++)
            {
                Transform child = dropdownRoot.GetChild(i);
                child.localPosition = new Vector3(0f, 0.48f - i * 0.17f, titleVisibleSide * titleSurfaceOffset * 2.25f);
                child.localRotation = Quaternion.identity;
                child.localScale = new Vector3(0.84f, 0.15f, 0.06f);
            }
        }
    }

    void HandleSiteSelection()
    {
        bool isPressed = IsSelectPressed();
        if (!isPressed)
        {
            wasSelectPressedLastFrame = false;
            return;
        }

        if (!wasSelectPressedLastFrame && TryGetSiteButtonHit(out Collider hitCollider, out Site selectedSite))
        {
            if (titleButton != null && hitCollider == titleButton.GetComponent<Collider>())
            {
                SetDropdownOpen(!dropdownOpen);
            }
            else
            {
                RequestSite(selectedSite);
                SetDropdownOpen(false);
            }
        }

        wasSelectPressedLastFrame = true;
    }

    bool TryGetSiteButtonHit(out Collider hitCollider, out Site selectedSite)
    {
        hitCollider = null;
        selectedSite = activeSite;

        if (rayOrigin == null)
            return false;

        Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider collider = hits[i].collider;
            if (collider != null && siteButtons.TryGetValue(collider, out selectedSite))
            {
                hitCollider = collider;
                return true;
            }
        }

        return false;
    }

    void RequestSite(Site site)
    {
        ApplySite(site);
        SendSiteMessage(site);
    }

    void ApplySite(Site site)
    {
        activeSite = site;
        UpdateSelectorLabels();

        if (mapPanel == null)
            return;

        if (site == Site.ConstructionSite)
        {
            mapPanel.ClearRuntimeBounds();
            mapPanel.ConfigureForEnvironment(FindTransform(constructionRootName), "SiteMap", true, constructionBoundsName);
            mapPanel.ConfigurePlanViewAnchor(null, true);
            mapPanel.ConfigureViewTransforms(FindTransform("1"), FindTransform("2"), FindTransform("3"));
            return;
        }

        ConfigureHouseSite();
    }

    void ConfigureHouseSite()
    {
        if (activeSite != Site.HouseDemo || mapPanel == null)
            return;

        Transform renderRoot = FindTransform(houseRootName);
        Transform planView = housePlanCamera != null ? housePlanCamera : FindTransform(housePlanCameraName);
        Transform viewOne = houseViewOneCamera != null ? houseViewOneCamera : FindTransform(houseViewOneName);
        Transform viewTwo = houseViewTwoCamera != null ? houseViewTwoCamera : FindTransform(houseViewTwoName);
        Transform viewThree = houseViewThreeCamera != null ? houseViewThreeCamera : FindTransform(houseViewThreeName);

        if (renderRoot == null)
        {
            Debug.LogWarning($"House Demo map could not find the permanent house root '{houseRootName}'.", this);
            return;
        }

        mapPanel.ConfigureForEnvironment(renderRoot, "SiteMap", false);
        if (TryCalculateBounds(renderRoot, out Bounds houseBounds))
            mapPanel.ConfigureRuntimeBounds(houseBounds);
        else
            mapPanel.ClearRuntimeBounds();

        mapPanel.ConfigurePlanViewAnchor(planView, false);
        mapPanel.ConfigureViewTransforms(viewOne, viewTwo, viewThree);
        mapPanel.ShowPlanViewNow();

        if (planView == null || viewOne == null || viewTwo == null || viewThree == null)
        {
            Debug.LogWarning(
                $"House Demo map selected, but one or more camera anchor objects were not found in SampleScene. " +
                $"Expected '{housePlanCameraName}', '{houseViewOneName}', '{houseViewTwoName}', '{houseViewThreeName}'. " +
                $"Found: plan={FormatFound(planView)}, view1={FormatFound(viewOne)}, view2={FormatFound(viewTwo)}, view3={FormatFound(viewThree)}.",
                this);
        }

        Debug.Log(
            $"House Demo map configured. Root={renderRoot.name}, plan={FormatFound(planView)}, view1={FormatFound(viewOne)}, view2={FormatFound(viewTwo)}, view3={FormatFound(viewThree)}.",
            this);
    }

    bool NamesMatch(string actualName, string expectedName)
    {
        if (string.Equals(actualName, expectedName, System.StringComparison.OrdinalIgnoreCase))
            return true;

        string normalizedActual = actualName.Replace(" ", string.Empty);
        string normalizedExpected = expectedName.Replace(" ", string.Empty);
        return string.Equals(normalizedActual, normalizedExpected, System.StringComparison.OrdinalIgnoreCase);
    }

    Transform FindRayOrigin()
    {
        GameObject rightController = GameObject.Find("Right Controller");
        if (rightController != null)
            return rightController.transform;

        GameObject rightHand = GameObject.Find("RightHand Controller");
        return rightHand != null ? rightHand.transform : null;
    }

    Transform FindTransform(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        GameObject found = GameObject.Find(objectName);
        if (found != null)
            return found.transform;

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (Transform candidate in allTransforms)
        {
            if (candidate != null && NamesMatch(candidate.name, objectName))
                return candidate;
        }

        return null;
    }

    bool TryCalculateBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;
        bounds = new Bounds(root.position, Vector3.one);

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

    void SetDropdownOpen(bool open)
    {
        dropdownOpen = open;
        if (dropdownRoot != null)
            dropdownRoot.gameObject.SetActive(open);
    }

    void UpdateSelectorLabels()
    {
        if (titleText != null)
        {
            titleText.text = GetSiteLabel(activeSite);
            titleText.fontStyle = FontStyles.Bold;
        }

        foreach (KeyValuePair<Site, TextMeshPro> pair in siteLabels)
        {
            bool selected = pair.Key == activeSite;
            pair.Value.text = GetSiteLabel(pair.Key);
            pair.Value.color = selected ? Color.black : Color.white;
            pair.Value.outlineWidth = selected ? 0.03f : 0.12f;
            pair.Value.fontStyle = FontStyles.Bold;

            Renderer buttonRenderer = pair.Value.transform.parent != null ? pair.Value.transform.parent.GetComponent<Renderer>() : null;
            if (buttonRenderer != null)
                buttonRenderer.material.color = selected ? new Color(1f, 0.82f, 0.18f, 1f) : new Color(0.16f, 0.18f, 0.22f, 1f);
        }
    }

    string GetSiteLabel(Site site)
    {
        return site == Site.HouseDemo ? "House Demo" : "Construction Site";
    }

    float GetDropdownLabelScale(Site site)
    {
        return site == Site.HouseDemo ? 0.4f : 0.3f;
    }

    string FormatFound(Transform found)
    {
        return found != null ? found.name : "missing";
    }

    bool IsSelectPressed()
    {
        if (selectSiteAction.action != null && selectSiteAction.action.IsPressed())
            return true;

        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(controllerNode);
        return device.isValid &&
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool triggerPressed) &&
            triggerPressed;
    }

    void SendSiteMessage(Site site)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)site);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(SiteMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(SiteMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleSiteMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out int siteIndex);
        Site site = (Site)Mathf.Clamp(siteIndex, 0, 1);
        ApplySite(site);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastSiteMessage(site);
    }

    void BroadcastSiteMessage(Site site)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
        writer.WriteValueSafe((int)site);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(SiteMessageName, writer);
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
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SiteMessageName, HandleSiteMessage);
        registeredNetworkManager = networkManager;
        networkHandlersRegistered = true;
    }

    void UnregisterNetworkHandlers()
    {
        if (!networkHandlersRegistered || registeredNetworkManager == null || registeredNetworkManager.CustomMessagingManager == null)
            return;

        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SiteMessageName);
        registeredNetworkManager = null;
        networkHandlersRegistered = false;
    }

    void DestroySelector()
    {
        if (selectorRoot == null)
            return;

        if (Application.isPlaying)
            Destroy(selectorRoot.gameObject);
        else
            DestroyImmediate(selectorRoot.gameObject);

        selectorRoot = null;
        titleButton = null;
        dropdownRoot = null;
        titleText = null;
        siteButtons.Clear();
        siteLabels.Clear();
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
