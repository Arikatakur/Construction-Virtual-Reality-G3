using UnityEngine;

public class AvatarButtonPreviewUI : MonoBehaviour
{
    [Header("Preview Anchors")]
    [SerializeField] private Transform malePreviewAnchor;
    [SerializeField] private Transform femalePreviewAnchor;

    [Header("Preview Prefabs")]
    [SerializeField] private GameObject malePreviewPrefab;
    [SerializeField] private GameObject femalePreviewPrefab;

    [Header("Preview Transform")]
    [SerializeField] private Vector3 malePreviewScale = new Vector3(85f, 80f, 85f);
    [SerializeField] private Vector3 femalePreviewScale = new Vector3(40f, 35f, 40f);
    [SerializeField] private Vector3 previewRotation = new Vector3(0f, 180f, 0f);
    [SerializeField] private Vector3 previewLocalPosition = Vector3.zero;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = false;

    private void Start()
    {
        CreatePreview("Male", malePreviewPrefab, malePreviewAnchor, malePreviewScale);
        CreatePreview("Female", femalePreviewPrefab, femalePreviewAnchor, femalePreviewScale);
    }

    private void CreatePreview(string label, GameObject prefab, Transform anchor, Vector3 scale)
    {
        if (prefab == null)
        {
            Debug.LogWarning($"{label} preview prefab is missing.");
            return;
        }

        if (anchor == null)
        {
            Debug.LogWarning($"{label} preview anchor is missing.");
            return;
        }

        GameObject preview = Instantiate(prefab, anchor);

        preview.SetActive(true);
        ForceChildrenActive(preview.transform);

        preview.transform.localPosition = previewLocalPosition;
        preview.transform.localRotation = Quaternion.Euler(previewRotation);
        preview.transform.localScale = scale;

        PreparePreviewObject(label, preview);

        if (enableDebugLogs)
        {
            Debug.Log($"{label} preview created: {preview.name}");
            Debug.Log($"{label} root activeSelf: {preview.activeSelf}, activeInHierarchy: {preview.activeInHierarchy}");
            Debug.Log($"{label} world position: {preview.transform.position}");
            Debug.Log($"{label} local scale: {preview.transform.localScale}");
            Debug.Log($"{label} lossy scale: {preview.transform.lossyScale}");

            DebugParentChain(label, preview.transform);
        }
    }

    private void ForceChildrenActive(Transform root)
    {
        root.gameObject.SetActive(true);

        foreach (Transform child in root)
        {
            ForceChildrenActive(child);
        }
    }

    private void PreparePreviewObject(string label, GameObject preview)
    {
        Renderer[] renderers = preview.GetComponentsInChildren<Renderer>(true);

        if (enableDebugLogs)
        {
            Debug.Log($"{label} renderer count: {renderers.Length}");
        }

        foreach (Renderer renderer in renderers)
        {
            renderer.enabled = true;
            renderer.gameObject.SetActive(true);

            if (enableDebugLogs)
            {
                Debug.Log(
                    $"{label} renderer: {renderer.name}, " +
                    $"type: {renderer.GetType().Name}, " +
                    $"enabled: {renderer.enabled}, " +
                    $"active: {renderer.gameObject.activeInHierarchy}, " +
                    $"bounds center: {renderer.bounds.center}, " +
                    $"bounds size: {renderer.bounds.size}, " +
                    $"layer: {LayerMask.LayerToName(renderer.gameObject.layer)}"
                );
            }
        }

        foreach (Rigidbody rb in preview.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        foreach (Collider col in preview.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }

        foreach (MonoBehaviour behaviour in preview.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null)
                continue;

            string scriptName = behaviour.GetType().Name.ToLower();

            if (
                scriptName.Contains("network") ||
                scriptName.Contains("player") ||
                scriptName.Contains("input") ||
                scriptName.Contains("xr") ||
                scriptName.Contains("locomotion") ||
                scriptName.Contains("grab") ||
                scriptName.Contains("interactor") ||
                scriptName.Contains("rigbuilder")
            )
            {
                behaviour.enabled = false;
            }
        }

        Animator animator = preview.GetComponentInChildren<Animator>(true);

        if (animator != null)
        {
            animator.enabled = false;

            if (enableDebugLogs)
            {
                Debug.Log($"{label} animator found and disabled: {animator.name}");
            }
        }
        else if (enableDebugLogs)
        {
            Debug.Log($"{label} animator not found.");
        }
    }

    private void DebugParentChain(string label, Transform transform)
    {
        Debug.Log($"===== {label} Parent Chain =====");

        Transform current = transform;

        while (current != null)
        {
            Debug.Log(
                $"{current.name} | " +
                $"activeSelf: {current.gameObject.activeSelf}, " +
                $"activeInHierarchy: {current.gameObject.activeInHierarchy}, " +
                $"localScale: {current.localScale}, " +
                $"lossyScale: {current.lossyScale}"
            );

            current = current.parent;
        }
    }
}