using UnityEngine;

public class EnvironmentMapPanel : MonoBehaviour
{
    [SerializeField] Renderer targetRenderer;
    [SerializeField] Transform mapCameraAnchor;
    [SerializeField] string mapCameraAnchorName = "camera";
    [SerializeField] bool useMapCameraAnchor = true;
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
    [SerializeField] LayerMask cullingMask = ~0;

    Camera mapCamera;
    RenderTexture mapTexture;
    Material runtimeMaterial;

    void Awake()
    {
        Setup();
    }

    void OnEnable()
    {
        Setup();
    }

    void LateUpdate()
    {
        if (mapCamera == null || mapTexture == null)
            return;

        UpdateCameraFrame();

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
            var cameraObject = new GameObject("Environment Map Camera");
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
        UpdateCameraFrame();
    }

    void UpdateCameraFrame()
    {
        if (useCaptureBounds && TryGetCaptureBounds(out Bounds captureBounds))
        {
            float captureHeight = Mathf.Max(cameraHeight, captureBounds.size.y + 20f);
            mapCamera.orthographicSize = Mathf.Max(captureBounds.extents.x, captureBounds.extents.z) * captureBoundsZoom;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = captureHeight + captureBounds.size.y + 50f;
            mapCamera.transform.SetPositionAndRotation(
                new Vector3(captureBounds.center.x, captureBounds.center.y + captureHeight, captureBounds.center.z),
                Quaternion.LookRotation(Vector3.down, Vector3.forward)
            );
            return;
        }

        if (useMapCameraAnchor && TryGetMapCameraAnchor(out Transform anchor))
        {
            mapCamera.orthographicSize = orthographicSize;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = Mathf.Max(500f, anchor.position.y + 250f);
            mapCamera.transform.SetPositionAndRotation(
                anchor.position,
                Quaternion.LookRotation(Vector3.down, Vector3.forward)
            );
            return;
        }

        Vector3 center = mapCenter;
        float size = orthographicSize;
        float height = cameraHeight;
        float farClip = cameraHeight + 200f;

        if (autoFrameEnvironment && TryGetEnvironmentBounds(out Bounds bounds))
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

    void ReleaseResources()
    {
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
