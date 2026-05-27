using Unity.Netcode;
using UnityEngine;

public class NetworkAvatarSelector : NetworkBehaviour
{
    [Header("Avatar Visuals")]
    [SerializeField] private GameObject normalAvatar;
    [SerializeField] private GameObject maleAvatar;
    [SerializeField] private GameObject femaleAvatar;

    [Header("Settings")]
    [SerializeField] private bool showNormalUntilChosen = false;

    /*
     * -1 = not chosen yet / normal avatar
     *  0 = male
     *  1 = female
     */
    private readonly NetworkVariable<int> selectedAvatarIndex = new NetworkVariable<int>(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    public override void OnNetworkSpawn()
    {
        selectedAvatarIndex.OnValueChanged += OnAvatarChanged;
        ApplyAvatar(selectedAvatarIndex.Value);
    }

    public override void OnNetworkDespawn()
    {
        selectedAvatarIndex.OnValueChanged -= OnAvatarChanged;
    }

    private void OnAvatarChanged(int previousValue, int newValue)
    {
        ApplyAvatar(newValue);
    }

    public void ChooseMale()
    {
        ChooseAvatar(0);
    }

    public void ChooseFemale()
    {
        ChooseAvatar(1);
    }

    private void ChooseAvatar(int avatarIndex)
    {
        if (avatarIndex != 0 && avatarIndex != 1)
        {
            return;
        }

        if (!IsOwner)
        {
            Debug.LogWarning(
                $"ChooseAvatar ignored on {gameObject.name}: only the owning player can change their avatar."
            );
            return;
        }

        // Apply immediately for the choosing player.
        // This makes the local avatar change instantly.
        ApplyAvatar(avatarIndex);
        selectedAvatarIndex.Value = avatarIndex;
    }

    private void ApplyAvatar(int avatarIndex)
    {
        bool hasChosen = avatarIndex == 0 || avatarIndex == 1;

        if (normalAvatar != null)
        {
            normalAvatar.SetActive(!hasChosen && showNormalUntilChosen);
        }

        if (maleAvatar != null)
        {
            maleAvatar.SetActive(avatarIndex == 0);
        }

        if (femaleAvatar != null)
        {
            femaleAvatar.SetActive(avatarIndex == 1);
        }
    }

    public bool HasChosenAvatar()
    {
        return selectedAvatarIndex.Value == 0 || selectedAvatarIndex.Value == 1;
    }

    public int SelectedAvatarIndex => selectedAvatarIndex.Value;
}
