using System.Collections.Generic;
using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace ConstructionVR.HandPose
{
    /// <summary>
    /// FULLY AUTOMATIC first-person comfort fix for YOUR OWN avatar. You do not add this in the
    /// editor and you wire nothing — it installs itself at runtime (see <see cref="AutoInstall"/>).
    ///
    /// Why it exists: the CityPeople body is bolted under the VRMP head rig, and
    /// <see cref="XRMultiplayer.XRAvatarIK"/> pins the whole body to the HMD camera with offsets that
    /// were tuned for the small stock avatar. With the taller CityPeople body that leaves the camera
    /// down in the chest and your own head floating above you. This fixes it locally:
    ///   * <b>Camera at face level</b> — it slides the local avatar body along Y so its head/eyes sit
    ///     at the HMD camera.
    ///   * <b>Feet on the floor</b> — it never lets the soles drop below the play-area floor, so a body
    ///     that is taller than you (true in VR, where your real eye height is below the model) does not
    ///     sink into the ground. When eyes-at-camera and feet-on-floor can't both hold, it plants the
    ///     feet — the head is hidden anyway, so the eyes sitting a touch high is invisible.
    ///   * <b>Hide your own head</b> — it collapses your head bone so you never see it from inside.
    ///
    /// Owner-only: it only ever touches the LOCAL player's avatar instance, so remote players still
    /// see your full body and head. Both rigs are handled (Male = "bip Head", Female = "Head").
    /// </summary>
    [DisallowMultipleComponent]
    public class LocalFirstPersonAvatar : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInstall()
        {
            if (FindAnyObjectByType<LocalFirstPersonAvatar>() != null) return;
            var go = new GameObject("LocalFirstPersonAvatar (Auto)");
            go.AddComponent<LocalFirstPersonAvatar>();
            DontDestroyOnLoad(go);
        }

        [Header("Camera at face level")]
        [Tooltip("Keep the avatar's eyes aligned to the HMD camera every frame.")]
        [SerializeField] bool m_AlignHeight = true;

        [Tooltip("How far the eyes sit ABOVE the head bone pivot (metres). " +
                 "Raise it if the view feels too low, lower it if too high.")]
        [SerializeField] float m_EyeAboveHeadBone = 0.08f;

        [Header("Keep feet on the floor")]
        [Tooltip("Plant the avatar's soles on the play-area floor (authoritative). Stops the body " +
                 "floating OR sinking regardless of how your height compares to the model.")]
        [SerializeField] bool m_ClampFeetToFloor = true;

        [Tooltip("Vertical offset of the soles vs the floor (metres). Negative pushes the feet down " +
                 "into the ground a touch so they don't hover; positive lifts them. This is the knob " +
                 "to nudge avatar height up/down.")]
        [SerializeField] float m_FootClearance = -0.03f;

        [Header("Hide your own head")]
        [SerializeField] bool m_HideOwnHead = true;

        [Tooltip("Tiny, not zero, to avoid NaNs in the skinning.")]
        [SerializeField] float m_HiddenHeadScale = 0.001f;

        NetworkObject m_LocalPlayer;
        Transform m_Camera;
        Transform m_Floor;        // XR Origin root = play-area floor in Floor tracking mode
        Transform m_AvatarVisuals;
        float m_NextScan;

        Transform m_Body;                       // currently chosen body (Male/Female)
        SkinnedMeshRenderer[] m_Renderers;      // its meshes, for the sole (lowest vertex) height
        readonly HashSet<Transform> m_HeadHidden = new();

        void LateUpdate()
        {
            // (Re)acquire the local player rig + camera + floor + AvatarVisuals, throttled. Handles
            // the networked/late spawn and a scene change.
            if (m_LocalPlayer == null || m_AvatarVisuals == null || m_Camera == null)
            {
                if (Time.unscaledTime < m_NextScan) return;
                m_NextScan = Time.unscaledTime + 0.5f;
                if (!Acquire()) return;
            }

            // Find the chosen CityPeople body (active child of AvatarVisuals) and its head bone.
            if (!TryGetActiveBody(out Transform body, out Transform head)) return;

            // Cache the body's skinned meshes; they change when you switch Male/Female.
            if (body != m_Body)
            {
                m_Body = body;
                m_Renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                // Force bounds to be recomputed from the live skinned vertices. The default precomputed
                // AABB hangs below the real soles, which made the floor-clamp lift the avatar too high
                // (feet hovering above the ground). This makes the sole height accurate.
                foreach (var r in m_Renderers)
                    if (r != null) r.updateWhenOffscreen = true;
            }

            // Plant the avatar. Feet-on-floor is AUTHORITATIVE (deterministic — no floating, no
            // sinking): put the soles on the play-area floor. With the head hidden, the eyes ending up
            // a little above/below the HMD camera is invisible, so this beats eyes-at-camera, which
            // floats the body up when the model is shorter than you. Eye-align is only a fallback for
            // when the floor reference isn't available (or you turn the clamp off).
            float shift = 0f;
            bool any = false;

            if (m_ClampFeetToFloor && m_Floor != null && TryGetSoleY(out float soleY))
            {
                shift = (m_Floor.position.y + m_FootClearance) - soleY;
                any = true;
            }
            else if (m_AlignHeight)
            {
                shift = m_Camera.position.y - (head.position.y + m_EyeAboveHeadBone);
                any = true;
            }

            if (any && Mathf.Abs(shift) > 0.0005f)
                body.position += Vector3.up * shift;

            if (m_HideOwnHead && !m_HeadHidden.Contains(head))
            {
                head.localScale = Vector3.one * m_HiddenHeadScale; // pivot stays put, alignment unaffected
                m_HeadHidden.Add(head);
            }
        }

        // Lowest vertex of the body in world space ≈ the soles of the feet.
        bool TryGetSoleY(out float soleY)
        {
            soleY = float.PositiveInfinity;
            if (m_Renderers == null) return false;
            foreach (var r in m_Renderers)
                if (r != null && r.enabled) soleY = Mathf.Min(soleY, r.bounds.min.y);
            return !float.IsPositiveInfinity(soleY);
        }

        bool Acquire()
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.SpawnManager == null) return false;

            var player = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
            if (player == null || !player.IsOwner) return false;
            m_LocalPlayer = player;

            var cam = Camera.main; // the HMD Main Camera (tagged MainCamera) in the XR Origin rig
            if (cam != null) m_Camera = cam.transform;

            var origin = FindAnyObjectByType<XROrigin>(); // its root sits on the play-area floor (Floor mode)
            if (origin != null) m_Floor = origin.transform;

            m_AvatarVisuals = FindDeepChild(m_LocalPlayer.transform, "AvatarVisuals");
            return m_AvatarVisuals != null && m_Camera != null;
        }

        bool TryGetActiveBody(out Transform body, out Transform head)
        {
            body = null;
            head = null;
            for (int i = 0; i < m_AvatarVisuals.childCount; i++)
            {
                var c = m_AvatarVisuals.GetChild(i);
                if (!c.gameObject.activeInHierarchy) continue;
                var h = FindHeadBone(c);
                if (h == null) continue; // not an avatar body (e.g. some helper child)
                body = c;
                head = h;
                return true;
            }
            return false;
        }

        // Scoped to the avatar body, so it never matches the camera-driven "Head" anchor node that
        // lives elsewhere on the player. Handles "Head" (Female) and "bip Head" (Male Biped).
        static Transform FindHeadBone(Transform root)
        {
            Transform fallback = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head" || t.name.EndsWith(":Head") || t.name.EndsWith("_Head"))
                    return t;
                if (fallback == null && t.name.Contains("Head") &&
                    !t.name.Contains("Top") && !t.name.Contains("End") && !t.name.Contains("end") &&
                    !t.name.Contains("Nub") && !t.name.Contains("Fore"))
                    fallback = t;
            }
            return fallback;
        }

        static Transform FindDeepChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
