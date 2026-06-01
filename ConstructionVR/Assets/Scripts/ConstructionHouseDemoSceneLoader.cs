using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ConstructionHouseDemoSceneLoader : MonoBehaviour
{
    [SerializeField] string scenePath = "Assets/Synty/PolygonConstruction/Scenes/Construction_House_Demo.unity";
    [SerializeField] bool disableImportedCameras = true;
    [SerializeField] bool disableImportedAudioListeners = true;
    [SerializeField] bool unloadSourceSceneAfterImport = true;

    bool loading;
    bool imported;

    IEnumerator Start()
    {
        if (imported || loading || HasImportedChildren())
            yield break;

        loading = true;
        AsyncOperation load = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
        if (load == null)
        {
            Debug.LogError($"Could not load construction house demo scene. Make sure '{scenePath}' is enabled in Build Settings.", this);
            loading = false;
            yield break;
        }

        while (!load.isDone)
            yield return null;

        Scene loadedScene = SceneManager.GetSceneByPath(scenePath);
        if (!loadedScene.IsValid())
        {
            Debug.LogError($"Loaded construction house demo scene was not found at '{scenePath}'.", this);
            loading = false;
            yield break;
        }

        GameObject[] roots = loadedScene.GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            PrepareImportedRoot(root);
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            root.transform.SetParent(transform, false);
        }

        if (unloadSourceSceneAfterImport)
            yield return SceneManager.UnloadSceneAsync(loadedScene);

        imported = true;
        loading = false;
    }

    bool HasImportedChildren()
    {
        return transform.childCount > 0;
    }

    void PrepareImportedRoot(GameObject root)
    {
        if (root == null)
            return;

        if (disableImportedCameras)
        {
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                camera.enabled = false;
        }

        if (disableImportedAudioListeners)
        {
            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                listener.enabled = false;
        }
    }
}
