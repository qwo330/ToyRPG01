using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

public class GameSceneManager : SingletonMono<GameSceneManager>
{
    public bool IsLoading { get; private set; }

    public UniTask ReloadCurrentSceneAsync()
    {
        return LoadSceneAsync(UnitySceneManager.GetActiveScene().path);
    }

    public async UniTask LoadSceneAsync(string scenePath)
    {
        if (IsLoading)
            throw new InvalidOperationException("A scene is already loading.");

        if (string.IsNullOrWhiteSpace(scenePath))
            throw new ArgumentException("Scene path must not be empty.", nameof(scenePath));

        IsLoading = true;
        try
        {
#if UNITY_EDITOR
            await UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            await UnitySceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
#endif
        }
        finally
        {
            IsLoading = false;
        }
    }
}
