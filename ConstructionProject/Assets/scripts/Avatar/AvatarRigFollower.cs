using UnityEngine;

public class AvatarRigFollower : MonoBehaviour
{
    [Header("VR Targets")]
    public Transform headTarget;
    public Transform leftHandTarget;
    public Transform rightHandTarget;

    [Header("Avatar Bones")]
    public Transform headBone;
    public Transform leftHandBone;
    public Transform rightHandBone;

    [Header("Offsets")]
    public Vector3 headPositionOffset;
    public Vector3 headRotationOffset;
    public Vector3 handPositionOffset;
    public Vector3 handRotationOffset;

    void LateUpdate()
    {
        if (headTarget && headBone)
        {
            headBone.position = headTarget.position + headTarget.TransformVector(headPositionOffset);
            headBone.rotation = headTarget.rotation * Quaternion.Euler(headRotationOffset);
        }

        if (leftHandTarget && leftHandBone)
        {
            leftHandBone.position = leftHandTarget.position + leftHandTarget.TransformVector(handPositionOffset);
            leftHandBone.rotation = leftHandTarget.rotation * Quaternion.Euler(handRotationOffset);
        }

        if (rightHandTarget && rightHandBone)
        {
            rightHandBone.position = rightHandTarget.position + rightHandTarget.TransformVector(handPositionOffset);
            rightHandBone.rotation = rightHandTarget.rotation * Quaternion.Euler(handRotationOffset);
        }
    }
}
