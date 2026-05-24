using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class AvatarSelectionUIManager : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject selectionPanel;
    [SerializeField] private Button maleButton;
    [SerializeField] private Button femaleButton;

    private NetworkAvatarSelector localAvatarSelector;

    private void Awake()
    {
        if (selectionPanel != null)
        {
            selectionPanel.SetActive(false);
        }

        if (maleButton != null)
        {
            maleButton.onClick.AddListener(ChooseMale);
        }

        if (femaleButton != null)
        {
            femaleButton.onClick.AddListener(ChooseFemale);
        }
    }

    private void OnDestroy()
    {
        if (maleButton != null)
        {
            maleButton.onClick.RemoveListener(ChooseMale);
        }

        if (femaleButton != null)
        {
            femaleButton.onClick.RemoveListener(ChooseFemale);
        }
    }

    private void Start()
    {
        StartCoroutine(WaitForLocalPlayer());
    }

    private IEnumerator WaitForLocalPlayer()
    {
        while (NetworkManager.Singleton == null || NetworkManager.Singleton.SpawnManager == null)
        {
            yield return null;
        }

        while (NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject() == null)
        {
            yield return null;
        }

        NetworkObject localPlayerObject = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();

        localAvatarSelector = localPlayerObject.GetComponent<NetworkAvatarSelector>();

        if (localAvatarSelector == null)
        {
            Debug.LogError("NetworkAvatarSelector was not found on the local player prefab.");
            yield break;
        }

        ShowSelectionPanel();
    }

    private void ShowSelectionPanel()
    {
        if (selectionPanel != null)
        {
            selectionPanel.SetActive(true);
        }
    }

    private void HideSelectionPanel()
    {
        if (selectionPanel != null)
        {
            selectionPanel.SetActive(false);
        }
    }

    private void ChooseMale()
    {
        if (localAvatarSelector == null)
        {
            Debug.LogError("No local avatar selector found.");
            return;
        }

        localAvatarSelector.ChooseMale();
        HideSelectionPanel();
    }

    private void ChooseFemale()
    {
        if (localAvatarSelector == null)
        {
            Debug.LogError("No local avatar selector found.");
            return;
        }

        localAvatarSelector.ChooseFemale();
        HideSelectionPanel();
    }
}