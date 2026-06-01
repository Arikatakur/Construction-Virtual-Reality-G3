using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConstructionVR.HandPose
{
    /// <summary>
    /// FULLY AUTOMATIC first-person hand grip. You do not add this in the editor and you do not
    /// wire anything — it installs itself at runtime (see <see cref="AutoInstall"/>), finds the
    /// LOCAL rig's hands, binds the Quest controller inputs in code, and curls the fingers.
    ///
    /// How it finds the right hands:
    ///   * searches the scene for wrist bones (L_Wrist / R_Wrist) that are NOT under a
    ///     NetworkObject — i.e. your local XR Origin rig hands, never another player's avatar.
    ///   * retries (throttled) until the rig exists (handles late / networked spawn).
    ///
    /// GRIP ALIGNMENT (the main fix): every frame in Application.onBeforeRender — which runs AFTER
    /// XRI's hand driver, so we win and the hand doesn't snap back — it places the hand's PALM bone
    /// on the controller's grip pose. Hand and controller then move as one rigid system. Position is
    /// solved automatically from the palm bone; only a per-hand rotation (gripEuler) may need tuning.
    /// It also holds a baseline finger grip and curls from trigger/grip/thumb input.
    /// </summary>
    [DisallowMultipleComponent]
    public class AutoControllerHands : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInstall()
        {
            if (FindAnyObjectByType<AutoControllerHands>() != null) return;
            var go = new GameObject("AutoControllerHands (Auto)");
            go.AddComponent<AutoControllerHands>();
            DontDestroyOnLoad(go);
        }

        [Header("Curl tuning (sane defaults; tweak only if needed)")]
        [Tooltip("Max bend per joint at full grip. Sign is auto-flipped per hand.")]
        [SerializeField] float m_MaxAngle = 80f;
        [Tooltip("Local axis each joint rotates around. Z works for the VRMP/XRI hand.")]
        [SerializeField] Vector3 m_CurlAxis = new Vector3(0f, 0f, 1f);
        [SerializeField] float m_LerpSpeed = 16f;

        [Header("Grip alignment (hand wraps the controller)")]
        [Tooltip("Aligns the PALM bone to the controller's grip pose so the hand + controller move as one.")]
        [SerializeField] bool m_SnapToController = true;

        [Tooltip("Fine position nudge of the palm on the controller, per hand (metres).")]
        [SerializeField] Vector3 m_LeftGripPos = Vector3.zero;
        [SerializeField] Vector3 m_RightGripPos = Vector3.zero;

        [Tooltip("Rotation of the hand around the controller grip, per hand (degrees). " +
                 "THIS is what you tune live: select 'AutoControllerHands (Auto)' during Play and drag these.")]
        [SerializeField] Vector3 m_LeftGripEuler = new Vector3(0f, 0f, 90f);
        [SerializeField] Vector3 m_RightGripEuler = new Vector3(0f, 0f, -90f);

        [Tooltip("While calibrating the grip rotation, turn this OFF so open fingers don't distract you.")]
        [SerializeField] bool m_DriveFingers = true;

        // Public smoothed values for an optional network layer to read.
        public float LeftTrigger { get; private set; }
        public float LeftGrip { get; private set; }
        public float LeftThumb { get; private set; }
        public float RightTrigger { get; private set; }
        public float RightGrip { get; private set; }
        public float RightThumb { get; private set; }

        enum Src { Trigger, Grip, Thumb }

        class Finger
        {
            public Transform[] joints;
            public Quaternion[] rest;
            public Src src;
            public float restCurl;
        }

        class HandRig
        {
            public Transform wrist;
            public Transform controller;
            public Transform palm;
            public Vector3 palmLocalPos;   // palm position in wrist-local space (constant — palm is rigid to wrist)
            public bool isLeft;
            public float maxAngleSign;
            public readonly List<Finger> fingers = new();
        }

        HandRig m_LeftRig, m_RightRig;
        bool m_Ready;
        float m_NextDiscoverTime;

        InputAction m_LTrigger, m_LGrip, m_LThumb, m_RTrigger, m_RGrip, m_RThumb;

        void Start() => BuildInputs();

        void OnEnable() => Application.onBeforeRender += ApplyPose;
        void OnDisable() => Application.onBeforeRender -= ApplyPose;

        void OnDestroy()
        {
            m_LTrigger?.Dispose(); m_LGrip?.Dispose(); m_LThumb?.Dispose();
            m_RTrigger?.Dispose(); m_RGrip?.Dispose(); m_RThumb?.Dispose();
        }

        void LateUpdate()
        {
            // Keep trying to find the local rig until both hands exist (and re-find after a scene change).
            if (!m_Ready || m_LeftRig?.wrist == null || m_RightRig?.wrist == null)
            {
                if (Time.unscaledTime < m_NextDiscoverTime) return; // throttle the scene scan
                m_NextDiscoverTime = Time.unscaledTime + 0.5f;
                m_Ready = TryDiscover();
                if (!m_Ready) return;
            }

            // Sample + smooth the controller inputs here; the actual pose is written in
            // ApplyPose (onBeforeRender) so it lands AFTER XRI's hand driver, not before.
            float t = 1f - Mathf.Exp(-m_LerpSpeed * Time.deltaTime);
            LeftTrigger = Mathf.Lerp(LeftTrigger, Read(m_LTrigger), t);
            LeftGrip = Mathf.Lerp(LeftGrip, Read(m_LGrip), t);
            LeftThumb = Mathf.Lerp(LeftThumb, Read(m_LThumb), t);
            RightTrigger = Mathf.Lerp(RightTrigger, Read(m_RTrigger), t);
            RightGrip = Mathf.Lerp(RightGrip, Read(m_RGrip), t);
            RightThumb = Mathf.Lerp(RightThumb, Read(m_RThumb), t);
        }

        void ApplyPose()
        {
            if (!m_Ready || m_LeftRig?.wrist == null || m_RightRig?.wrist == null) return;
            Drive(m_LeftRig, LeftTrigger, LeftGrip, LeftThumb);
            Drive(m_RightRig, RightTrigger, RightGrip, RightThumb);
        }

        void Drive(HandRig rig, float trigger, float grip, float thumb)
        {
            if (m_SnapToController && rig.controller != null)
            {
                // Read the serialized per-hand offsets every frame so live Inspector tweaks apply.
                Vector3 gripEuler = rig.isLeft ? m_LeftGripEuler : m_RightGripEuler;
                Vector3 gripPos = rig.isLeft ? m_LeftGripPos : m_RightGripPos;

                // Place the PALM bone on the controller's grip pose; the wrist follows from it.
                Quaternion rot = rig.controller.rotation * Quaternion.Euler(gripEuler);
                Vector3 desiredPalm = rig.controller.TransformPoint(gripPos);
                rig.wrist.SetPositionAndRotation(desiredPalm - rot * rig.palmLocalPos, rot);
            }

            if (!m_DriveFingers) return;

            foreach (var f in rig.fingers)
            {
                float input = f.src switch { Src.Trigger => trigger, Src.Thumb => thumb, _ => grip };
                float amount = Mathf.Lerp(f.restCurl, 1f, input);
                var delta = Quaternion.AngleAxis(amount * m_MaxAngle * rig.maxAngleSign, m_CurlAxis);
                for (int i = 0; i < f.joints.Length; i++)
                    if (f.joints[i]) f.joints[i].localRotation = f.rest[i] * delta;
            }
        }

        // ---- discovery ------------------------------------------------------

        bool TryDiscover()
        {
            Transform left = null, right = null;
            foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!tr.name.Contains("Wrist")) continue;                       // L_Wrist / R_Wrist
                if (tr.GetComponentInParent<NetworkObject>() != null) continue; // skip networked avatars
                bool isLeft = tr.name.StartsWith("L_") || tr.name.Contains("Left");
                if (isLeft && left == null) left = tr;
                else if (!isLeft && right == null) right = tr;
            }
            if (left == null || right == null) return false;

            m_LeftRig = MakeRig(left, +1f);
            m_LeftRig.isLeft = true;

            m_RightRig = MakeRig(right, -1f);
            m_RightRig.isLeft = false;

            Debug.Log($"[AutoControllerHands] Bound local hands: {left.name} (palm={(m_LeftRig.palm ? m_LeftRig.palm.name : "none")}, " +
                      $"ctrl={(m_LeftRig.controller ? m_LeftRig.controller.name : "NULL")}), " +
                      $"{right.name} (palm={(m_RightRig.palm ? m_RightRig.palm.name : "none")}, " +
                      $"ctrl={(m_RightRig.controller ? m_RightRig.controller.name : "NULL")}).");
            return m_LeftRig.controller != null && m_RightRig.controller != null;
        }

        HandRig MakeRig(Transform wrist, float sign)
        {
            var rig = new HandRig { wrist = wrist, maxAngleSign = sign, controller = FindController(wrist) };
            var all = wrist.GetComponentsInChildren<Transform>(true);

            // Palm bone marks where the controller sits in the hand (OpenXR grip pose = palm).
            foreach (var tr in all)
                if (tr.name.Contains("Palm")) { rig.palm = tr; break; }
            Transform palmRef = rig.palm != null ? rig.palm : wrist;
            rig.palmLocalPos = wrist.InverseTransformPoint(palmRef.position);

            (string[] keys, Src src, float rest)[] defs =
            {
                (new[] { "Thumb" },           Src.Thumb,   0.40f),
                (new[] { "Index" },           Src.Trigger, 0.35f),
                (new[] { "Middle" },          Src.Grip,    0.60f),
                (new[] { "Ring" },            Src.Grip,    0.65f),
                (new[] { "Little", "Pinky" }, Src.Grip,    0.70f),
            };
            foreach (var (keys, src, rest) in defs)
            {
                Transform[] joints = null;
                foreach (var key in keys) { joints = FindBendChain(all, key); if (joints?.Length > 0) break; }
                if (joints == null || joints.Length == 0) continue;
                var f = new Finger { joints = joints, src = src, restCurl = rest, rest = new Quaternion[joints.Length] };
                for (int i = 0; i < joints.Length; i++) f.rest[i] = joints[i].localRotation;
                rig.fingers.Add(f);
            }
            return rig;
        }

        static Transform FindController(Transform wrist)
        {
            bool isLeft = wrist.name.StartsWith("L_") || wrist.name.Contains("Left");
            string want = isLeft ? "XRControllerLeftModel" : "XRControllerRightModel";
            foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (tr.name == want && tr.GetComponentInParent<NetworkObject>() == null) return tr;
            return null;
        }

        static Transform[] FindBendChain(Transform[] all, string key)
        {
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
                if (chain.Count >= 3) break;
            }
            return chain.ToArray();
        }

        // ---- input ----------------------------------------------------------

        void BuildInputs()
        {
            m_LTrigger = Bind("<XRController>{LeftHand}/trigger");
            m_RTrigger = Bind("<XRController>{RightHand}/trigger");
            m_LGrip = Bind("<XRController>{LeftHand}/grip");
            m_RGrip = Bind("<XRController>{RightHand}/grip");
            m_LThumb = Bind("<XRController>{LeftHand}/thumbstickTouched",
                            "<XRController>{LeftHand}/primaryTouched",
                            "<XRController>{LeftHand}/secondaryTouched");
            m_RThumb = Bind("<XRController>{RightHand}/thumbstickTouched",
                            "<XRController>{RightHand}/primaryTouched",
                            "<XRController>{RightHand}/secondaryTouched");
        }

        static InputAction Bind(params string[] paths)
        {
            // No expectedControlType: trigger/grip are axes, thumb bindings are buttons; both are
            // float-readable, and leaving it unset lets all of them resolve without type warnings.
            var a = new InputAction(type: InputActionType.Value);
            foreach (var p in paths) a.AddBinding(p);
            a.Enable();
            return a;
        }

        static float Read(InputAction a) => a == null ? 0f : Mathf.Clamp01(a.ReadValue<float>());
    }
}
