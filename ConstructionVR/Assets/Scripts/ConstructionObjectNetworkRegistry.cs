using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class ConstructionObjectNetworkRegistry : MonoBehaviour
{
    const string SpawnMessageName = "ConstructionObject.Spawn";
    const string MoveMessageName = "ConstructionObject.Move";
    const string ResourceRoot = "ConstructionObjectPrefabs/";

    static readonly string[] DefaultLabels =
    {
        "Floor",
        "Pillar",
        "Wall",
        "Rebar Wall",
        "Pipe"
    };

    static readonly string[] DefaultResourceNames =
    {
        "SM_Bld_Concrete_Floor_01",
        "SM_Bld_Concrete_Pillar_02",
        "SM_Bld_Concrete_Wall_01",
        "SM_Bld_ConcreteRebar_Wall_01",
        "SM_Prop_Pipe_01"
    };

    public static ConstructionObjectNetworkRegistry Instance { get; private set; }

    [Serializable]
    public class Entry
    {
        public string label;
        public GameObject prefab;
    }

    [SerializeField] Entry[] entries;
    [SerializeField] string spawnParentName = "Props";

    readonly Dictionary<ulong, GameObject> objectsById = new Dictionary<ulong, GameObject>();
    readonly Dictionary<Transform, ulong> idsByObject = new Dictionary<Transform, ulong>();

    NetworkManager registeredNetworkManager;
    bool networkHandlersRegistered;
    uint nextObjectSequence = 1;
    Transform spawnParent;

    public Entry[] Entries => entries;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateRuntimeRegistry()
    {
        if (Instance != null && Instance.gameObject.name == "Construction Object Network Registry")
            return;

        if (Instance != null)
        {
            Instance.UnregisterNetworkHandlers();
            Instance.enabled = false;
            Instance = null;
        }

        GameObject registryObject = new GameObject("Construction Object Network Registry");
        DontDestroyOnLoad(registryObject);
        registryObject.AddComponent<ConstructionObjectNetworkRegistry>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        if (Instance == null)
            Instance = this;

        LoadDefaultEntriesIfNeeded();
    }

    void OnEnable()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        if (Instance == null)
            Instance = this;

        TryRegisterNetworkHandlers();
    }

    void Update()
    {
        if (Instance != this)
            return;

        TryRegisterNetworkHandlers();
    }

    void OnDisable()
    {
        if (Instance == this)
            Instance = null;

        UnregisterNetworkHandlers();
    }

    public GameObject Spawn(int entryIndex, Vector3 position, Quaternion rotation)
    {
        LoadDefaultEntriesIfNeeded();

        if (!IsValidEntry(entryIndex))
            return null;

        ulong objectId = CreateObjectId();
        GameObject spawned = ApplySpawn(objectId, entryIndex, position, rotation);
        SendSpawnMessage(objectId, entryIndex, position, rotation);
        return spawned;
    }

    public void Move(GameObject spawned, Vector3 position)
    {
        if (spawned == null)
            return;

        Transform root = FindRegisteredRoot(spawned.transform);
        if (root == null || !idsByObject.TryGetValue(root, out ulong objectId))
        {
            spawned.transform.position = position;
            return;
        }

        ApplyMove(objectId, position);
        SendMoveMessage(objectId, position);
    }

    public static bool TryRequestSyncedMove(Transform transform, Vector3 position)
    {
        if (Instance == null || transform == null)
            return false;

        Transform root = Instance.FindRegisteredRoot(transform);
        if (root == null || !Instance.idsByObject.ContainsKey(root))
            return false;

        Instance.Move(root.gameObject, position);
        return true;
    }

    GameObject ApplySpawn(ulong objectId, int entryIndex, Vector3 position, Quaternion rotation)
    {
        LoadDefaultEntriesIfNeeded();

        if (objectsById.TryGetValue(objectId, out GameObject existing) && existing != null)
            return existing;

        if (!IsValidEntry(entryIndex))
            return null;

        GameObject spawned = Instantiate(entries[entryIndex].prefab, position, rotation, GetSpawnParent());
        spawned.name = entries[entryIndex].label;
        PrepareSpawnedObject(spawned);

        objectsById[objectId] = spawned;
        idsByObject[spawned.transform] = objectId;
        return spawned;
    }

    void ApplyMove(ulong objectId, Vector3 position)
    {
        if (!objectsById.TryGetValue(objectId, out GameObject spawned) || spawned == null)
            return;

        spawned.transform.position = position;
    }

    void SendSpawnMessage(ulong objectId, int entryIndex, Vector3 position, Quaternion rotation)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp);
        writer.WriteValueSafe(objectId);
        writer.WriteValueSafe(entryIndex);
        writer.WriteValueSafe(position);
        writer.WriteValueSafe(rotation);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(SpawnMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(SpawnMessageName, NetworkManager.ServerClientId, writer);
    }

    void SendMoveMessage(ulong objectId, Vector3 position)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(objectId);
        writer.WriteValueSafe(position);

        if (networkManager.IsServer)
            networkManager.CustomMessagingManager.SendNamedMessageToAll(MoveMessageName, writer);
        else
            networkManager.CustomMessagingManager.SendNamedMessage(MoveMessageName, NetworkManager.ServerClientId, writer);
    }

    void HandleSpawnMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out ulong objectId);
        reader.ReadValueSafe(out int entryIndex);
        reader.ReadValueSafe(out Vector3 position);
        reader.ReadValueSafe(out Quaternion rotation);

        ApplySpawn(objectId, entryIndex, position, rotation);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastSpawnMessage(objectId, entryIndex, position, rotation);
    }

    void BroadcastSpawnMessage(ulong objectId, int entryIndex, Vector3 position, Quaternion rotation)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp);
        writer.WriteValueSafe(objectId);
        writer.WriteValueSafe(entryIndex);
        writer.WriteValueSafe(position);
        writer.WriteValueSafe(rotation);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(SpawnMessageName, writer);
    }

    void HandleMoveMessage(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out ulong objectId);
        reader.ReadValueSafe(out Vector3 position);

        ApplyMove(objectId, position);

        if (TryGetNetworkManager(out NetworkManager networkManager) && networkManager.IsServer && senderClientId != NetworkManager.ServerClientId)
            BroadcastMoveMessage(objectId, position);
    }

    void BroadcastMoveMessage(ulong objectId, Vector3 position)
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        using FastBufferWriter writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(objectId);
        writer.WriteValueSafe(position);
        networkManager.CustomMessagingManager.SendNamedMessageToAll(MoveMessageName, writer);
    }

    bool TryGetNetworkManager(out NetworkManager networkManager)
    {
        networkManager = NetworkManager.Singleton;
        return networkManager != null &&
            networkManager.IsListening &&
            networkManager.CustomMessagingManager != null;
    }

    void TryRegisterNetworkHandlers()
    {
        if (!TryGetNetworkManager(out NetworkManager networkManager))
            return;

        if (networkHandlersRegistered && registeredNetworkManager == networkManager)
            return;

        UnregisterNetworkHandlers();
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SpawnMessageName, HandleSpawnMessage);
        networkManager.CustomMessagingManager.RegisterNamedMessageHandler(MoveMessageName, HandleMoveMessage);
        registeredNetworkManager = networkManager;
        networkHandlersRegistered = true;
    }

    void UnregisterNetworkHandlers()
    {
        if (!networkHandlersRegistered || registeredNetworkManager == null || registeredNetworkManager.CustomMessagingManager == null)
            return;

        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SpawnMessageName);
        registeredNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler(MoveMessageName);
        registeredNetworkManager = null;
        networkHandlersRegistered = false;
    }

    ulong CreateObjectId()
    {
        ulong clientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        return (clientId << 32) | nextObjectSequence++;
    }

    bool IsValidEntry(int entryIndex)
    {
        LoadDefaultEntriesIfNeeded();

        return entries != null &&
            entryIndex >= 0 &&
            entryIndex < entries.Length &&
            entries[entryIndex] != null &&
            entries[entryIndex].prefab != null;
    }

    void LoadDefaultEntriesIfNeeded()
    {
        if (HasValidEntries())
            return;

        entries = new Entry[DefaultLabels.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i] = new Entry
            {
                label = DefaultLabels[i],
                prefab = Resources.Load<GameObject>(ResourceRoot + DefaultResourceNames[i])
            };
        }
    }

    bool HasValidEntries()
    {
        if (entries == null || entries.Length < DefaultLabels.Length)
            return false;

        for (int i = 0; i < DefaultLabels.Length; i++)
        {
            if (entries[i] == null || entries[i].prefab == null)
                return false;
        }

        return true;
    }

    Transform GetSpawnParent()
    {
        if (spawnParent != null)
            return spawnParent;

        GameObject parentObject = GameObject.Find(spawnParentName);
        if (parentObject != null)
            spawnParent = parentObject.transform;

        return spawnParent;
    }

    Transform FindRegisteredRoot(Transform transform)
    {
        Transform current = transform;
        while (current != null)
        {
            if (idsByObject.ContainsKey(current))
                return current;

            current = current.parent;
        }

        return null;
    }

    void PrepareSpawnedObject(GameObject spawned)
    {
        ApplyMovableLayer(spawned);

        if (spawned.GetComponent<Collider>() == null && spawned.GetComponentInChildren<Collider>() == null)
            AddBoundsCollider(spawned);

        if (spawned.GetComponent<NetworkMovableObject>() == null)
            spawned.AddComponent<NetworkMovableObject>();
    }

    void ApplyMovableLayer(GameObject spawned)
    {
        int defaultLayer = LayerMask.NameToLayer("Default");
        if (defaultLayer < 0)
            return;

        SetLayerRecursively(spawned.transform, defaultLayer);
    }

    void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;

        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    void AddBoundsCollider(GameObject spawned)
    {
        Renderer[] renderers = spawned.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        BoxCollider collider = spawned.AddComponent<BoxCollider>();
        collider.center = spawned.transform.InverseTransformPoint(bounds.center);
        Vector3 size = spawned.transform.InverseTransformVector(bounds.size);
        collider.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }
}
