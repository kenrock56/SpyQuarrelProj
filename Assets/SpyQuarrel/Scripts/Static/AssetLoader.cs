using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public static class AssetLoader
{
   //caching already loaded assets, mostly because loading UXML / UI Assets seems to be buggy
    private static readonly Dictionary<string, AsyncOperationHandle> _handles = new Dictionary<string, AsyncOperationHandle>();

    public static async Task<T> Get<T>(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            Debug.LogError("AssetLoader: Asset path is empty");
            return default;
        }

        if (!_handles.TryGetValue(assetPath, out var handle) || !handle.IsValid())
        {
            handle = Addressables.LoadAssetAsync<T>(assetPath);
            _handles[assetPath] = handle;
        }

        await handle.Task;

        if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result is T result)
        {
            return result;
        }

        Debug.LogError($"Failed to load addressable asset: {assetPath}");
        Release(assetPath);
        return default;
    }

    public static void Release(string assetPath)
    {
        if (!_handles.TryGetValue(assetPath, out var handle))return;

        if (handle.IsValid())
        {
            Addressables.Release(handle);
        }

        _handles.Remove(assetPath);
    }
}
