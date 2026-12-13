using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTA.Core
{
    public interface ISceneLoader
    {
        bool IsLoading { get; }
        float Progress { get; }
        void LoadScene(string sceneName, Action onLoaded = null);
    }

    /// <summary>Asynchronous single-scene loader that lives in the persistent Bootstrap object.</summary>
    public sealed class SceneLoader : MonoBehaviour, ISceneLoader
    {
        public bool IsLoading { get; private set; }
        public float Progress { get; private set; }

        public void LoadScene(string sceneName, Action onLoaded = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] Already loading, ignoring request for '{sceneName}'.");
                return;
            }
            StartCoroutine(LoadRoutine(sceneName, onLoaded));
        }

        IEnumerator LoadRoutine(string sceneName, Action onLoaded)
        {
            IsLoading = true;
            Progress = 0f;
            var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[SceneLoader] Scene '{sceneName}' is not in the Build Profile scene list.");
                IsLoading = false;
                yield break;
            }
            while (!op.isDone)
            {
                Progress = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }
            Progress = 1f;
            IsLoading = false;
            onLoaded?.Invoke();
        }
    }
}
