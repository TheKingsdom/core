using System;
using System.Threading;
using Core.Infra.Logging;
using Core.Infra.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Core.Services.Asset
{
    internal static class PrefabInstantiation
    {
        internal static UniTask<T> LoadHandle<T>(string id, Func<string, UniTask<T>> load,
            CancellationToken cancellationToken) where T : IAssetHandle
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!cancellationToken.CanBeCanceled)
            {
                return load(id);
            }

            var result = new UniTaskCompletionSource<T>();
            CompleteLoadAsync(id, load, result, cancellationToken).FireAndForget();

            return result.Task;
        }

        internal static GameObject Create(IAssetService service, IAssetHandle handle, string id,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (handle.Asset is not GameObject prefab)
            {
                throw new InvalidOperationException($"Asset {id} is not a GameObject and can't be instantiated");
            }

            handle.AddInstance();
            GameObject instance;

            try
            {
                instance = Object.Instantiate(prefab);
            }
            catch
            {
                handle.RemoveInstance();
                throw;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                if (instance)
                {
                    instance.SetActive(false);
                }

                service.Destroy(new DefaultInstance<GameObject>(id, instance));
                cancellationToken.ThrowIfCancellationRequested();
            }

            return instance;
        }

        private static async UniTask CompleteLoadAsync<T>(string id, Func<string, UniTask<T>> load,
            UniTaskCompletionSource<T> result, CancellationToken cancellationToken)
        {
            using var registration = cancellationToken.RegisterWithoutCaptureExecutionContext(
                () => CancelWaitAsync(result, cancellationToken).FireAndForget());

            if (cancellationToken.IsCancellationRequested)
            {
                result.TrySetCanceled(cancellationToken);
                return;
            }

            T handle;

            try
            {
                handle = await load(id);
            }
            catch (Exception exception)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    result.TrySetCanceled(cancellationToken);
                }

                if (!result.TrySetException(exception))
                {
                    Log.Exception(exception);
                }

                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                result.TrySetCanceled(cancellationToken);
                return;
            }

            result.TrySetResult(handle);
        }

        private static async UniTask CancelWaitAsync<T>(UniTaskCompletionSource<T> result,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread();
            result.TrySetCanceled(cancellationToken);
        }
    }
}
