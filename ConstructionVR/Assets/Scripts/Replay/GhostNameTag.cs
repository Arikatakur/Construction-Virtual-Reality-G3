using TMPro;
using UnityEngine;


public class GhostNameTag : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] Transform head;              // assign in prefab (best)
    [SerializeField] Camera targetCamera;         // optional, auto uses Camera.main

    [Header("Layout")]
    [SerializeField] Vector3 offset = new Vector3(0f, 0.25f, 0f);
    [SerializeField] float fontSize = 0.12f;      // world units for TMP when using TextMeshPro (3D)
    
    TextMeshPro text;

    void OnValidate()
    {
        if (!head) head = FindHeadFallback();
    }

    void Awake()
    {
        if (!head) head = FindHeadFallback();
        if (!targetCamera) targetCamera = Camera.main;

        // Create text
        var go = new GameObject("NameTagText");
        go.transform.SetParent(transform, false);

        text = go.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 5;                 // TMP size (we’ll scale transform for world size)
        text.enableAutoSizing = false;

        // Scale to feel like a small VR label
        go.transform.localScale = Vector3.one * fontSize;
    }

    public void SetName(string displayName)
    {
        if (text) text.text = displayName;
    }

    void LateUpdate()
    {
        if (!head || !text) return;

        // Follow head
        text.transform.position = head.position + offset;

        // Face camera (billboard)
        if (targetCamera)
        {
            var camFwd = targetCamera.transform.forward;
            text.transform.rotation = Quaternion.LookRotation(camFwd, Vector3.up);
        }
    }

    Transform FindHeadFallback()
    {
        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman)
        {
            var humanoidHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (humanoidHead != null) return humanoidHead;
        }

        // Try common names: "Head", "head", "HMD", etc.
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            var n = t.name.ToLower();
            if (n.Contains("head") || n.Contains("hmd")) return t;
        }
        return transform; // fallback
    }

}
