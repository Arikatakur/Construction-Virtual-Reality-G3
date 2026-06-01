using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ConstructionVR.HandPose
{
    /// <summary>
    /// Hides parts of YOUR OWN avatar so first person is comfortable:
    ///   * you stop seeing the inside of your own head when you look up,
    ///   * a too-tall, uncalibrated body no longer fills your view ("camera in the chest").
    ///
    /// Drop this on the avatar root (e.g. MaleAvatar / FemaleAvatar Variant). It detects the
    /// local player via the parent NetworkObject's ownership, so it only hides things for you —
    /// remote players still see your full construction body.
    ///
    /// Default mode collapses the head bone (works even when head + body share one skinned mesh).
    /// Switch to HideWholeBody if the uncalibrated body height still bothers you; that matches the
    /// stock VR-template behaviour where you see only hands + controllers locally.
    /// </summary>
    [DisallowMultipleComponent]
    public class LocalAvatarVisibility : MonoBehaviour
    {
        public enum Mode { HideHeadBone, HideWholeBody }

        [SerializeField] Mode m_Mode = Mode.HideHeadBone;

        [Tooltip("Head bone to collapse. Leave empty to auto-find a bone named 'Head'.")]
        [SerializeField] Transform m_HeadBone;

        [Tooltip("Scale applied to the head bone to hide it (kept tiny, not zero, to avoid NaNs).")]
        [SerializeField] float m_HiddenHeadScale = 0.001f;

        NetworkObject m_NetObj;
        bool m_Applied;

        void Awake() => m_NetObj = GetComponentInParent<NetworkObject>();

        void Update()
        {
            if (m_Applied || m_NetObj == null || !m_NetObj.IsSpawned) return;
            m_Applied = true;

            if (!m_NetObj.IsOwner) return; // only hide for the local player

            if (m_Mode == Mode.HideWholeBody)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
                return;
            }

            var head = m_HeadBone != null ? m_HeadBone : FindHeadBone();
            if (head != null)
                head.localScale = Vector3.one * m_HiddenHeadScale;
            else
                Debug.LogWarning("[LocalAvatarVisibility] No head bone found; assign one manually.");
        }

        Transform FindHeadBone()
        {
            // Prefer an exact 'Head' (Mixamo/CityPeople), then a '...Head' that is not a tip/top marker.
            Transform fallback = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head" || t.name.EndsWith(":Head") || t.name.EndsWith("_Head"))
                    return t;
                if (fallback == null && t.name.Contains("Head") &&
                    !t.name.Contains("Top") && !t.name.Contains("End") && !t.name.Contains("Fore"))
                    fallback = t;
            }
            return fallback;
        }
    }
}
