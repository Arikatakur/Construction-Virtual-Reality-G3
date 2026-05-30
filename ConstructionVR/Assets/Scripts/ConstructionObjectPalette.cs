using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ConstructionObjectPalette : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string label;
        public GameObject prefab;
    }

    [SerializeField] Entry[] entries;
    [SerializeField] float spawnDistance = 2.5f;
    [SerializeField] string spawnParentName = "Props";
    [SerializeField] Vector2 tileSize = new Vector2(145f, 112f);
    [SerializeField] Vector2 previewSize = new Vector2(108f, 64f);
    [SerializeField] int previewTextureSize = 256;

    RectTransform contentRoot;
    Transform spawnParent;
    Transform previewRoot;
    ConstructionObjectNetworkRegistry networkRegistry;

    void Awake()
    {
        Build();
    }

    void OnEnable()
    {
        if (contentRoot == null)
            Build();
    }

    public GameObject Spawn(int entryIndex, Entry entry, PointerEventData eventData)
    {
        if (entry == null || entry.prefab == null)
            return null;

        Vector3 position = GetSpawnPosition(eventData);
        Quaternion rotation = Quaternion.identity;

        if (Camera.main != null)
        {
            Vector3 forward = Camera.main.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.001f)
                rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        ConstructionObjectNetworkRegistry registry = GetNetworkRegistry();
        if (registry != null)
            return registry.Spawn(entryIndex, position, rotation);

        Transform parent = GetSpawnParent();
        GameObject spawned;
        try
        {
            spawned = Instantiate(entry.prefab, position, rotation, parent);
        }
        catch (InvalidCastException exception)
        {
            Debug.LogError($"Could not spawn construction object '{entry.label}'. Reassign the entry to the prefab root GameObject in the inspector. {exception.Message}", this);
            return null;
        }

        spawned.name = entry.label;
        PrepareSpawnedObject(spawned);
        return spawned;
    }

    public void MoveSpawnedObject(GameObject spawned, PointerEventData eventData)
    {
        if (spawned == null)
            return;

        Vector3 position = GetSpawnPosition(eventData);
        MoveSpawnedObject(spawned, position);
    }

    public void MoveSpawnedObject(GameObject spawned, Vector3 position)
    {
        if (spawned == null)
            return;

        ConstructionObjectNetworkRegistry registry = GetNetworkRegistry();
        if (registry != null)
            registry.Move(spawned, position);
        else
            spawned.transform.position = position;
    }

    void Build()
    {
        if (contentRoot != null)
            return;

        RectTransform panelRect = transform as RectTransform;
        contentRoot = new GameObject("Objects Content", typeof(RectTransform)).GetComponent<RectTransform>();
        contentRoot.SetParent(transform, false);
        contentRoot.anchorMin = new Vector2(0.5f, 1f);
        contentRoot.anchorMax = new Vector2(0.5f, 1f);
        contentRoot.pivot = new Vector2(0.5f, 1f);
        contentRoot.anchoredPosition = new Vector2(0f, -48f);
        contentRoot.sizeDelta = new Vector2(320f, 460f);

        if (panelRect != null)
            panelRect.gameObject.SetActive(gameObject.activeSelf);

        for (int i = 0; i < entries.Length; i++)
            CreateTile(entries[i], i);
    }

    void CreateTile(Entry entry, int index)
    {
        GameObject tile = new GameObject($"{entry.label} Tile", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ConstructionObjectPaletteTile));
        tile.transform.SetParent(contentRoot, false);
        RectTransform tileRect = tile.GetComponent<RectTransform>();
        int column = index % 2;
        int row = index / 2;
        tileRect.anchorMin = new Vector2(0f, 1f);
        tileRect.anchorMax = new Vector2(0f, 1f);
        tileRect.pivot = new Vector2(0f, 1f);
        tileRect.sizeDelta = tileSize;
        tileRect.anchoredPosition = new Vector2(column * (tileSize.x + 12f), -row * (tileSize.y + 12f));

        Image background = tile.GetComponent<Image>();
        background.color = new Color(0.08f, 0.09f, 0.1f, 0.95f);
        background.raycastTarget = true;

        ConstructionObjectPaletteTile tileBehaviour = tile.GetComponent<ConstructionObjectPaletteTile>();
        tileBehaviour.Initialize(this, entry, index);

        GameObject preview = new GameObject("Prefab Preview", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        preview.transform.SetParent(tile.transform, false);
        RectTransform previewRect = preview.GetComponent<RectTransform>();
        previewRect.anchorMin = new Vector2(0.5f, 1f);
        previewRect.anchorMax = new Vector2(0.5f, 1f);
        previewRect.anchoredPosition = new Vector2(0f, -42f);
        previewRect.sizeDelta = previewSize;
        previewRect.pivot = new Vector2(0.5f, 0.5f);

        RawImage previewImage = preview.GetComponent<RawImage>();
        previewImage.texture = LoadThumbnail(entry) ?? CreatePreviewTextureSafe(entry, index);
        previewImage.color = Color.white;
        previewImage.raycastTarget = false;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(tile.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 28f);
        labelRect.sizeDelta = new Vector2(-12f, 42f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = entry.label;
        label.fontSize = 12f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
    }

    Texture2D LoadThumbnail(Entry entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.label))
            return null;

        string resourceName = entry.label.Replace(" ", string.Empty);
        return Resources.Load<Texture2D>($"ConstructionObjectThumbnails/{resourceName}");
    }

    Texture CreatePreviewTextureSafe(Entry entry, int index)
    {
        try
        {
            return CreatePreviewTexture(entry, index);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Could not build construction object preview for {entry?.label}: {exception.Message}", this);
            return Texture2D.blackTexture;
        }
    }

    RenderTexture CreatePreviewTexture(Entry entry, int index)
    {
        RenderTexture texture = new RenderTexture(previewTextureSize, previewTextureSize, 16, RenderTextureFormat.ARGB32);
        texture.name = $"{entry.label} Preview";
        texture.Create();

        if (entry == null || entry.prefab == null)
            return texture;

        Transform root = GetPreviewRoot();
        GameObject holder = new GameObject($"{entry.label} Preview Rig");
        holder.transform.SetParent(root, false);
        holder.transform.position = new Vector3(10000f + index * 40f, -10000f, 10000f);

        GameObject previewObject = Instantiate(entry.prefab, holder.transform);
        previewObject.name = $"{entry.label} Preview Object";
        StripPreviewBehaviours(previewObject);

        Bounds bounds = CalculateBounds(previewObject);
        Vector3 centerOffset = bounds.center - previewObject.transform.position;
        float maxSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.1f);
        float scale = 2.4f / maxSize;
        previewObject.transform.localScale *= scale;
        previewObject.transform.localPosition -= centerOffset * scale;
        previewObject.transform.localRotation = Quaternion.Euler(18f, -35f, 0f);

        GameObject cameraObject = new GameObject($"{entry.label} Preview Camera", typeof(Camera));
        cameraObject.transform.SetParent(holder.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0.35f, -4f);
        cameraObject.transform.localRotation = Quaternion.identity;

        Camera previewCamera = cameraObject.GetComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0.08f, 0.09f, 0.1f, 0f);
        previewCamera.orthographic = true;
        previewCamera.orthographicSize = 1.45f;
        previewCamera.nearClipPlane = 0.01f;
        previewCamera.farClipPlane = 20f;
        previewCamera.targetTexture = texture;
        previewCamera.Render();

        return texture;
    }

    Transform GetPreviewRoot()
    {
        if (previewRoot != null)
            return previewRoot;

        GameObject root = new GameObject("Construction Object Palette Previews");
        root.hideFlags = HideFlags.HideInHierarchy;
        previewRoot = root.transform;
        return previewRoot;
    }

    void StripPreviewBehaviours(GameObject previewObject)
    {
        foreach (Collider collider in previewObject.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        foreach (Behaviour behaviour in previewObject.GetComponentsInChildren<Behaviour>(true))
        {
            if (behaviour is Camera)
                continue;

            behaviour.enabled = false;
        }
    }

    Bounds CalculateBounds(GameObject previewObject)
    {
        Renderer[] renderers = previewObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(previewObject.transform.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    Vector3 GetSpawnPosition(PointerEventData eventData)
    {
        if (TryGetPointerRay(eventData, out Ray ray))
        {
            if (Physics.Raycast(ray, out RaycastHit hit, 20f))
                return hit.point;

            return ray.origin + ray.direction * spawnDistance;
        }

        return transform.position + transform.forward * spawnDistance;
    }

    public bool TryGetPointerRay(PointerEventData eventData, out Ray ray)
    {
        if (eventData != null)
        {
            Camera eventCamera = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
            if (eventCamera != null)
            {
                ray = eventCamera.ScreenPointToRay(eventData.position);
                return true;
            }

            if (eventData.pointerCurrentRaycast.worldPosition != Vector3.zero)
            {
                Vector3 origin = Camera.main != null ? Camera.main.transform.position : transform.position;
                Vector3 direction = eventData.pointerCurrentRaycast.worldPosition - origin;
                if (direction.sqrMagnitude > 0.001f)
                {
                    ray = new Ray(origin, direction.normalized);
                    return true;
                }
            }
        }

        if (Camera.main != null)
        {
            ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            return true;
        }

        ray = new Ray(transform.position, transform.forward);
        return false;
    }

    Transform GetSpawnParent()
    {
        if (spawnParent != null)
            return spawnParent;

        GameObject parentObject = GameObject.Find(spawnParentName);
        if (parentObject != null)
            spawnParent = parentObject.transform;

        return spawnParent;
    }

    ConstructionObjectNetworkRegistry GetNetworkRegistry()
    {
        if (ConstructionObjectNetworkRegistry.Instance != null)
            return ConstructionObjectNetworkRegistry.Instance;

        if (networkRegistry != null)
            return networkRegistry;

        networkRegistry = GetComponentInParent<ConstructionObjectNetworkRegistry>(true);
        if (networkRegistry == null)
            networkRegistry = ConstructionObjectNetworkRegistry.Instance;

        return networkRegistry;
    }

    void PrepareSpawnedObject(GameObject spawned)
    {
        ApplyMovableLayer(spawned);

        if (spawned.GetComponent<Collider>() == null && spawned.GetComponentInChildren<Collider>() == null)
            AddBoundsCollider(spawned);

        if (spawned.GetComponent<NetworkMovableObject>() == null)
            spawned.AddComponent<NetworkMovableObject>();
    }

    void ApplyMovableLayer(GameObject spawned)
    {
        int defaultLayer = LayerMask.NameToLayer("Default");
        if (defaultLayer < 0)
            return;

        SetLayerRecursively(spawned.transform, defaultLayer);
    }

    void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;

        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    void AddBoundsCollider(GameObject spawned)
    {
        Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        BoxCollider collider = spawned.AddComponent<BoxCollider>();
        collider.center = spawned.transform.InverseTransformPoint(bounds.center);
        collider.size = spawned.transform.InverseTransformVector(bounds.size);
    }
}

public class ConstructionObjectPaletteTile : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    ConstructionObjectPalette palette;
    ConstructionObjectPalette.Entry entry;
    int entryIndex;
    GameObject spawned;
    PointerEventData lastEventData;
    float holdDistance;

    public void Initialize(ConstructionObjectPalette sourcePalette, ConstructionObjectPalette.Entry sourceEntry, int sourceEntryIndex)
    {
        palette = sourcePalette;
        entry = sourceEntry;
        entryIndex = sourceEntryIndex;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        lastEventData = eventData;
        SpawnOrMove(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        lastEventData = null;
        spawned = null;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        eventData.useDragThreshold = false;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        lastEventData = eventData;
        SpawnOrMove(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        lastEventData = eventData;
        SpawnOrMove(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        lastEventData = null;
        spawned = null;
    }

    void Update()
    {
        if (spawned == null || lastEventData == null)
            return;

        if (palette.TryGetPointerRay(lastEventData, out Ray ray))
            palette.MoveSpawnedObject(spawned, ray.origin + ray.direction * holdDistance);
    }

    void SpawnOrMove(PointerEventData eventData)
    {
        if (spawned == null)
        {
            spawned = palette.Spawn(entryIndex, entry, eventData);
            holdDistance = spawned != null && palette.TryGetPointerRay(eventData, out Ray ray)
                ? Mathf.Max(Vector3.Dot(spawned.transform.position - ray.origin, ray.direction), 0.5f)
                : 2.5f;
        }
        else
            palette.MoveSpawnedObject(spawned, eventData);
    }
}
