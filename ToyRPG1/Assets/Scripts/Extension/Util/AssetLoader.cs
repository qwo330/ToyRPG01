using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

#if UNITY_EDITOR
using UnityEditor;
#endif

public static class AssetLoader
{
    public static T Load<T>(string key) where T : Object
    {
        if (string.IsNullOrEmpty(key))
        {
            MyDebug.LogError("Asset key is empty.");
            return default;
        }

        var isComponent = typeof(Component).IsAssignableFrom(typeof(T));
        var asset = isComponent
            ? GetPrefabComponent<T>(Resources.Load<GameObject>(key))
            : Resources.Load<T>(key);
        if (asset != null)
            return asset;

        asset = LoadAddressable<T>(key);
        if (asset != null)
            return asset;

        if (isComponent)
        {
            asset = GetPrefabComponent<T>(LoadAddressable<GameObject>(key));
            if (asset != null)
                return asset;
        }

#if UNITY_EDITOR
        asset = LoadEditorAsset<T>(key, isComponent);
        if (asset != null)
            return asset;
#endif

        MyDebug.LogError($"Cannot load asset: {key}");
        return default;
    }

    private static T LoadAddressable<T>(string key) where T : Object
    {
        AsyncOperationHandle<T> operation = default;
        try
        {
            operation = Addressables.LoadAssetAsync<T>(key);
            var asset = operation.WaitForCompletion();
            if (operation.Status == AsyncOperationStatus.Succeeded)
                return asset;

            if (operation.IsValid())
                Addressables.Release(operation);
        }
        catch (Exception exception)
        {
            if (operation.IsValid())
                Addressables.Release(operation);

            MyDebug.LogWarning($"Addressable load failed: {key}, {exception.Message}");
        }

        return default;
    }

    private static T GetPrefabComponent<T>(GameObject prefab) where T : Object
        => prefab != null ? prefab.GetComponent(typeof(T)) as T : default;

#if UNITY_EDITOR
    private static T LoadEditorAsset<T>(string key, bool isComponent) where T : Object
    {
        var path = key.StartsWith("Assets/") ? key : $"Assets/Bundles/Prefabs/{key}";
        return isComponent
            ? GetPrefabComponent<T>(AssetDatabase.LoadAssetAtPath<GameObject>(path))
            : AssetDatabase.LoadAssetAtPath<T>(path);
    }
#endif
}
