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
        NetworkVariableWritePermission.Server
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

        Debug.Log(
            $"ChooseAvatar called on {gameObject.name}: avatarIndex={avatarIndex}, " +
            $"IsOwner={IsOwner}, IsServer={IsServer}, OwnerClientId={OwnerClientId}"
        );

        // Apply immediately for the choosing player.
        // This makes the local avatar change instantly.
        ApplyAvatar(avatarIndex);

        if (IsServer)
        {
            selectedAvatarIndex.Value = avatarIndex;
            ApplyAvatarClientRpc(avatarIndex);
        }
        else
        {
            ChooseAvatarServerRpc(avatarIndex);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void ChooseAvatarServerRpc(int avatarIndex, ServerRpcParams serverRpcParams = default)
    {
        if (avatarIndex != 0 && avatarIndex != 1)
        {
            return;
        }

        Debug.Log(
            $"ChooseAvatarServerRpc received on server for {gameObject.name}: " +
            $"avatarIndex={avatarIndex}, senderClientId={serverRpcParams.Receive.SenderClientId}, OwnerClientId={OwnerClientId}"
        );

        selectedAvatarIndex.Value = avatarIndex;

        // Force all clients to apply the selected avatar.
        ApplyAvatarClientRpc(avatarIndex);
    }

    [ClientRpc]
    private void ApplyAvatarClientRpc(int avatarIndex)
    {
        ApplyAvatar(avatarIndex);
    }

    private void ApplyAvatar(int avatarIndex)
    {
        Debug.Log(
            $"ApplyAvatar on {gameObject.name}: avatarIndex={avatarIndex}, " +
            $"maleAssigned={maleAvatar != null}, femaleAssigned={femaleAvatar != null}, normalAssigned={normalAvatar != null}"
        );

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
}