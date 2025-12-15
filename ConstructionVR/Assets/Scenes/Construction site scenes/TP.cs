using UnityEngine;

public class TP : MonoBehaviour
{
    [SerializeField] private Transform xrOrigin;
    [SerializeField] private Transform cameraOffset;
    [SerializeField] private Vector3 destination; // FEET position

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        var cc = xrOrigin.GetComponent<CharacterController>();
        if (cc == null) return;

        cc.enabled = false;

        // Move Camera Offset so the capsule bottom lands correctly
        Vector3 offset = cameraOffset.position - xrOrigin.position;

        xrOrigin.position = destination + Vector3.up * cc.center.y - offset;

        cc.enabled = true;
    }
}
