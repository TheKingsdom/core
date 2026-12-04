using System;
using System.Collections.Generic;
using System.Threading;
using Core.Infra.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace Core.Services.Asset.Addressable
{
    public class AddressablesAssetService : IAssetService
    {
        private readonly Dictionary<string, IAssetHandle> _handles = new();

        public UniTask<GameObject> Instantiate(string id) => Instantiate(id, CancellationToken.None);

        public async UniTask<GameObject> Instantiate(string id, CancellationToken cancellationToken)
        {
            var handle = await PrefabInstantiation.LoadHandle(id, GetGameObjectHandle, cancellationToken);

            return PrefabInstantiation.Create(this, handle, id, cancellationToken);
        }

        public GameObject Instantiate<T>(IInstance<T> instance) where T : Object
        {
            if (!_handles.TryGetValue(instance.Id, out var handle))
            {
                throw new ArgumentOutOfRangeException($"{nameof(instance.Id)}", $"Handle for asset {instance.Id} not found");
            }

            return PrefabInstantiation.Create(this, handle, instance.Id);
        }

        public UniTask<T> Instantiate<T>(string id) where T : MonoBehaviour =>
            Instantiate<T>(id, CancellationToken.None);

        public async UniTask<T> Instantiate<T>(string id, CancellationToken cancellationToken) where T : MonoBehaviour
        {
            var handle = await PrefabInstantiation.LoadHandle(id, GetGameObjectHandle, cancellationToken);
            var instance = PrefabInstantiation.Create(this, handle, id, cancellationToken);
            var script = instance.GetComponent<T>();

            if (!script)
            {
                handle.RemoveInstance();
                Object.Destroy(instance);

                throw new NullReferenceException($"GameObject {id} is missing {typeof(T).Name}");
            }

            return script;
        }

        public async UniTask<T> Load<T>(string id) where T : Object
        {
            if (_handles.TryGetValue(id, out var handle))
            {
                return handle.Asset as T;
            }

            var operation = Addressables.LoadAssetAsync<T>(id);
            await operation.Task;
            EnsureSucceeded(operation, id);

            if (_handles.TryGetValue(id, out handle))
            {
                Addressables.Release(operation);
                return handle.Asset as T;
            }

            _handles.Add(id, new ObjectAssetHandle<T>(operation, 1));

            return operation.Result;
        }

        public void Destroy<T>(IInstance<T> instance) where T : Object
        {
            if (!_handles.TryGetValue(instance.Id, out var handle))
            {
                throw new ArgumentOutOfRangeException(nameof(instance.Id), $"No handle found for asset {instance.Id}");
            }

            handle.RemoveInstance();
            var value = instance.Value;
            if (value)
            {
                Object.Destroy(value is Component component ? component.gameObject : value);
            }

            if (handle.UnloadRequested)
            {
                Unload(instance);
            }
        }

        public void Unload<T>(IInstance<T> instance) where T : Object
        {
            if (!_handles.TryGetValue(instance.Id, out var handle))
            {
                throw new ArgumentOutOfRangeException(nameof(instance.Id), $"No handle found for asset {instance.Id}");
            }

            if (handle.Count > 0)
            {
                Log.Warning($"There are {handle.Count} undestroyed instances of {instance.Id}, unexpected behavior might follow");
            }

            _handles.Remove(instance.Id);
            handle.Release();
        }

        private async UniTask<IAssetHandle> GetGameObjectHandle(string id)
        {
            if (_handles.TryGetValue(id, out var handle))
            {
                return handle;
            }

            var operation = Addressables.LoadAssetAsync<GameObject>(id);
            await operation.Task;
            EnsureSucceeded(operation, id);

            if (_handles.TryGetValue(id, out handle))
            {
                Addressables.Release(operation);
                return handle;
            }

            handle = new GameObjectAssetHandle(operation, 0);
            _handles.Add(id, handle);

            return handle;
        }

        private static void EnsureSucceeded<T>(AsyncOperationHandle<T> operation, string id)
        {
            if (operation.Status == AsyncOperationStatus.Succeeded)
            {
                return;
            }

            var exception = operation.OperationException;
            Addressables.Release(operation);

            throw new InvalidOperationException($"Failed to load addressable asset {id}", exception);
        }
    }
}
