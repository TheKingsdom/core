using System;
using System.Collections.Generic;
using System.Threading;
using Core.Infra.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Core.Services.Asset.Resource
{
    public class ResourcesAssetService : IAssetService
    {
        private readonly Dictionary<string, ResourceAssetHandle> _handles = new();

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

            var asset = await Resources.LoadAsync<T>(id);
            EnsureLoaded(asset, id);

            if (_handles.TryGetValue(id, out handle))
            {
                return handle.Asset as T;
            }

            _handles.Add(id, new ResourceAssetHandle(asset, 1));

            return asset as T;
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

        private async UniTask<ResourceAssetHandle> GetGameObjectHandle(string id)
        {
            if (_handles.TryGetValue(id, out var handle))
            {
                return handle;
            }

            var asset = await Resources.LoadAsync<GameObject>(id);
            EnsureLoaded(asset, id);

            if (_handles.TryGetValue(id, out handle))
            {
                return handle;
            }

            handle = new ResourceAssetHandle(asset, 0);
            _handles.Add(id, handle);

            return handle;
        }

        private static void EnsureLoaded(Object asset, string id)
        {
            if (!asset)
            {
                throw new InvalidOperationException($"Failed to load resource {id}");
            }
        }
    }
}
