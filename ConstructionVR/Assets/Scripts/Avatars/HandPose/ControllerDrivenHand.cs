using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConstructionVR.HandPose
{
    /// <summary>
    /// Procedurally curls a hand's finger bones so the hand visibly GRIPS a Quest controller
    /// while the controller model stays visible. No Animator and no Humanoid muscles required —
    /// it rotates the finger bone transforms directly, which is mandatory for this project because
    /// the CityPeople / SciFi_LaborWorker avatars are Mixamo-rigged with the Humanoid finger
    /// muscles left UNMAPPED (so Mecanim cannot drive their fingers).
    ///
    /// Input mapping (matches the existing XRHandPoseReplicator contract):
    ///   Trigger 0..1 -> Index finger curl
    ///   Grip    0..1 -> Middle + Ring + Little(Pinky) curl
    ///   Thumb   0..1 -> Thumb curl (thumbstick / face-button touch)
    ///
    /// The same component works on:
    ///   * the local rig hand (reads real controller input, welds itself to the controller model),
    ///   * the networked avatar hand (driven by <see cref="NetworkHandPoseSync"/> via ApplyReplicated).
    /// </summary>
    [DisallowMultipleComponent]
    public class ControllerDrivenHand : MonoBehaviour
    {
        public enum Handedness { Left, Right }
        public enum CurlSource { Trigger, Grip, Thumb }

        [Serializable]
        public class Finger
        {
            public string label = "Index";
            public CurlSource drivenBy = CurlSource.Grip;

            [Tooltip("The finger's joint bones, root first (e.g. Mixamorig_RightHandIndex1, 2, 3).")]
            public Transform[] joints;

            [Tooltip("Local axis each joint rotates around to curl. Mixamo hands usually curl around Z.")]
            public Vector3 curlAxis = new Vector3(0f, 0f, 1f);

            [Tooltip("Max curl angle (deg) applied to each joint at full input. Sign flips per hand if needed.")]
            public float maxAngle = -75f;

            [Range(0f, 1f)]
            [Tooltip("Baseline grip at ZERO input. A hand holding a controller is never fully open: " +
                     "Index ~0.35 (resting on trigger), Middle/Ring/Little ~0.6 (wrapping the grip), " +
                     "Thumb ~0.4 (resting on the face). Input curls FURTHER from here toward a full fist.")]
            public float restCurl = 0.5f;

            [HideInInspector] public Quaternion[] restRotations;
        }

        [Header("Identity")]
        [SerializeField] Handedness m_Handedness = Handedness.Right;

        [Header("Rigid attachment (hand + controller move as one)")]
        [Tooltip("Controller MODEL transform (XRControllerLeftModel / XRControllerRightModel). " +
                 "Leave null if this hand is already parented under the controller in the hierarchy.")]
        [SerializeField] Transform m_ControllerAnchor;
        [SerializeField] bool m_FollowAnchorEveryFrame = true;
        [SerializeField] Vector3 m_GripPositionOffset = new Vector3(0f, -0.02f, -0.03f);
        [SerializeField] Vector3 m_GripEulerOffset = Vector3.zero;

        [Header("Fingers (assign joints, or use the context-menu auto-find)")]
        [Tooltip("Root of the hand used by Auto-Find, e.g. the Mixamorig_RightHand bone.")]
        [SerializeField] Transform m_HandRoot;
        [SerializeField] Finger[] m_Fingers;

        [Header("Motion")]
        [Tooltip("How fast displayed curl chases the input (higher = snappier).")]
        [SerializeField] float m_CurlLerpSpeed = 16f;

        [Header("Input (local hand only — leave empty on remote/avatar copies)")]
        [SerializeField] InputActionProperty m_TriggerAction;
        [SerializeField] InputActionProperty m_GripAction;
        [SerializeField] InputActionProperty m_ThumbTouchAction;

        // Smoothed normalized values — the single source of truth the network layer samples.
        public float Trigger { get; private set; }
        public float Grip { get; private set; }
        public float Thumb { get; private set; }
        public Handedness Hand => m_Handedness;

        bool m_DrivenLocally;

        void Awake()
        {
            CacheRestRotations();
            // If no input actions are wired this is a remote/avatar copy; it waits for ApplyReplicated.
            m_DrivenLocally = m_TriggerAction.action != null
                              || m_GripAction.action != null
                              || m_ThumbTouchAction.action != null;
        }

        void OnEnable()
        {
            EnableAction(m_TriggerAction);
            EnableAction(m_GripAction);
            EnableAction(m_ThumbTouchAction);
        }

        void Update()
        {
            if (m_FollowAnchorEveryFrame && m_ControllerAnchor != null)
            {
                transform.SetPositionAndRotation(
                    m_ControllerAnchor.TransformPoint(m_GripPositionOffset),
                    m_ControllerAnchor.rotation * Quaternion.Euler(m_GripEulerOffset));
            }

            if (!m_DrivenLocally) return; // remote copy: ApplyReplicated drives it instead

            float t = 1f - Mathf.Exp(-m_CurlLerpSpeed * Time.deltaTime);
            Trigger = Mathf.Lerp(Trigger, Read(m_TriggerAction), t);
            Grip = Mathf.Lerp(Grip, Read(m_GripAction), t);
            Thumb = Mathf.Lerp(Thumb, Read(m_ThumbTouchAction), t);

            ApplyCurl();
        }

        /// <summary>Called on remote copies by <see cref="NetworkHandPoseSync"/>.</summary>
        public void ApplyReplicated(float trigger, float grip, float thumb)
        {
            float t = 1f - Mathf.Exp(-m_CurlLerpSpeed * Time.deltaTime);
            Trigger = Mathf.Lerp(Trigger, trigger, t);
            Grip = Mathf.Lerp(Grip, grip, t);
            Thumb = Mathf.Lerp(Thumb, thumb, t);
            ApplyCurl();
        }

        void ApplyCurl()
        {
            if (m_Fingers == null) return;
            foreach (var finger in m_Fingers)
            {
                if (finger?.joints == null || finger.restRotations == null) continue;

                float input = finger.drivenBy switch
                {
                    CurlSource.Trigger => Trigger,
                    CurlSource.Thumb => Thumb,
                    _ => Grip,
                };

                // Curl from the baseline holding pose toward a full fist: idle = restCurl, full input = 1.
                float amount = Mathf.Lerp(finger.restCurl, 1f, input);
                var delta = Quaternion.AngleAxis(amount * finger.maxAngle, finger.curlAxis);
                for (int i = 0; i < finger.joints.Length; i++)
                {
                    if (finger.joints[i] == null) continue;
                    finger.joints[i].localRotation = finger.restRotations[i] * delta;
                }
            }
        }

        void CacheRestRotations()
        {
            if (m_Fingers == null) return;
            foreach (var finger in m_Fingers)
            {
                if (finger?.joints == null) continue;
                finger.restRotations = new Quaternion[finger.joints.Length];
                for (int i = 0; i < finger.joints.Length; i++)
                    finger.restRotations[i] = finger.joints[i] ? finger.joints[i].localRotation : Quaternion.identity;
            }
        }

        static void EnableAction(InputActionProperty p)
        {
            var a = p.action;
            if (a != null && !a.enabled) a.Enable();
        }

        static float Read(InputActionProperty p) => p.action?.ReadValue<float>() ?? 0f;

#if UNITY_EDITOR
        /// <summary>
        /// Auto-populates the five fingers from a hand root. Handles both VRMP
        /// (Proximal/Intermediate/Distal, "Little") and Mixamo (1/2/3, "Pinky") bone naming.
        /// Maps Index->Trigger, Middle/Ring/Little->Grip, Thumb->Thumb, with sensible baseline grips.
        /// </summary>
        [ContextMenu("Auto-Find Fingers")]
        void AutoFindFingers()
        {
            if (m_HandRoot == null) { Debug.LogError("[ControllerDrivenHand] Assign Hand Root first."); return; }

            // key candidates handle both VRMP (Index/Little + Proximal/Intermediate/Distal)
            // and Mixamo (Index/Pinky + 1/2/3) naming. First candidate that matches wins.
            (string[] keys, CurlSource src, float rest)[] defs =
            {
                (new[] { "Thumb" },           CurlSource.Thumb,   0.40f),
                (new[] { "Index" },           CurlSource.Trigger, 0.35f),
                (new[] { "Middle" },          CurlSource.Grip,    0.60f),
                (new[] { "Ring" },            CurlSource.Grip,    0.65f),
                (new[] { "Little", "Pinky" }, CurlSource.Grip,    0.70f),
            };

            var all = m_HandRoot.GetComponentsInChildren<Transform>(true);
            var fingers = new List<Finger>();
            foreach (var (keys, src, rest) in defs)
            {
                Transform[] joints = null;
                string used = null;
                foreach (var key in keys)
                {
                    joints = FindBendChain(all, key);
                    if (joints != null && joints.Length > 0) { used = key; break; }
                }

                if (joints != null && joints.Length > 0)
                    fingers.Add(new Finger { label = used, drivenBy = src, restCurl = rest, joints = joints });
                else
                    Debug.LogWarning($"[ControllerDrivenHand] No bones found for {keys[0]} under {m_HandRoot.name}.");
            }
            m_Fingers = fingers.ToArray();
            Debug.Log($"[ControllerDrivenHand] Auto-found {m_Fingers.Length} fingers under {m_HandRoot.name}. " +
                      "Verify curlAxis/maxAngle in Play mode and flip sign per hand if a finger bends backwards.");
        }

        /// <summary>
        /// Returns a finger's bend joints (proximal -> distal), skipping metacarpal and fingertip,
        /// by walking the first-child chain from the finger root. Works for VRMP and Mixamo naming.
        /// </summary>
        static Transform[] FindBendChain(Transform[] all, string key)
        {
            // Finger root = shallowest transform whose name contains the key but whose parent does not.
            Transform root = null;
            foreach (var tr in all)
            {
                if (!tr.name.Contains(key)) continue;
                if (tr.parent == null || !tr.parent.name.Contains(key)) { root = tr; break; }
            }
            if (root == null) return null;

            var chain = new List<Transform>();
            for (Transform cur = root; cur != null && cur.name.Contains(key);
                 cur = cur.childCount > 0 ? cur.GetChild(0) : null)
            {
                if (cur.name.Contains("Tip") || cur.name.Contains("Metacarpal")) continue;
                chain.Add(cur);
                if (chain.Count >= 3) break; // proximal, intermediate, distal
            }
            return chain.ToArray();
        }
#endif
    }
}
