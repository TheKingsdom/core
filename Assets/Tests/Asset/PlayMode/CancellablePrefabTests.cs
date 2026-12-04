#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Core.Services.Asset;
using Core.Services.Asset.Addressable;
using Core.Services.Asset.Resource;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Core.Tests.Asset
{
    public sealed class CancellablePrefabTests
    {
        private string _folder;
        private string _resourceId;
        private string _addressId;
        private string _oldRuntimeData;
        private GameObject _prefab;
        private ResourceLocationMap _locator;
        private DelayedPrefabProvider _provider;
        private IAssetService _service;
        private GameObject _ownedInstance;

        [OneTimeSetUp]
        public void CreateFixture()
        {
            _resourceId = "CorePrefabCancellation_" + Guid.NewGuid().ToString("N");
            _folder = "Assets/" + _resourceId;
            AssetDatabase.CreateFolder("Assets", _resourceId);
            AssetDatabase.CreateFolder(_folder, "Resources");

            var source = new GameObject(_resourceId);
            try
            {
                source.AddComponent<AssetInstantiationProbe>();
                _prefab = PrefabUtility.SaveAsPrefabAsset(source, _folder + "/Resources/" + _resourceId + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(source);
            }

            var settings = AddressableAssetSettings.Create(_folder, "Addressables", true, true);
            _oldRuntimeData = SessionState.GetString(Addressables.kAddressablesRuntimeDataPath, null);
            SessionState.SetString(Addressables.kAddressablesRuntimeDataPath,
                "GUID:" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(settings)));
        }

        [UnityTearDown]
        public IEnumerator ReleaseRequest()
        {
            AssetInstantiationProbe.Created = null;
            AssetInstantiationProbe.Destroyed = null;

            if (_ownedInstance)
            {
                _service.Destroy(new DefaultInstance<GameObject>(Id, _ownedInstance));
            }

            if (_service != null && Handles.Contains(Id))
            {
                _service.Unload(new DefaultInstance<GameObject>(Id, null));
            }

            if (_locator != null)
            {
                Addressables.RemoveResourceLocator(_locator);
                Addressables.ResourceManager.ResourceProviders.Remove(_provider);
            }

            _ownedInstance = null;
            _service = null;
            _locator = null;
            _provider = null;
            yield return null;
        }

        [OneTimeTearDown]
        public void DeleteFixture()
        {
            if (_oldRuntimeData == null)
            {
                SessionState.EraseString(Addressables.kAddressablesRuntimeDataPath);
            }
            else
            {
                SessionState.SetString(Addressables.kAddressablesRuntimeDataPath, _oldRuntimeData);
            }

            if (!string.IsNullOrEmpty(_folder))
            {
                AssetDatabase.DeleteAsset(_folder);
            }
        }

        [UnityTest]
        public IEnumerator PreCanceledRequestDoesNotLoad([Values] bool addressable) => UniTask.ToCoroutine(async () =>
        {
            await UseService(addressable);
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();

            await AssertCanceled(_service.Instantiate(Id, cancel.Token), cancel.Token);
            await AssertCanceled(_service.Instantiate<AssetInstantiationProbe>(Id, cancel.Token), cancel.Token);

            Assert.That(Handles.Contains(Id), Is.False);
            if (addressable)
            {
                Assert.That(_provider.ProvideCount, Is.Zero);
            }
        });

        [UnityTest]
        public IEnumerator SuccessfulRequestTransfersOwnership([Values] bool addressable) => UniTask.ToCoroutine(async () =>
        {
            await UseService(addressable);
            using var cancel = new CancellationTokenSource();
            var view = await _service.Instantiate<AssetInstantiationProbe>(Id, cancel.Token);
            _ownedInstance = view.gameObject;
            cancel.Cancel();

            Assert.That(_ownedInstance.activeSelf, Is.True);
            Assert.That(Count, Is.EqualTo(1));
            _service.Destroy(new DefaultInstance<AssetInstantiationProbe>(Id, view));
            Assert.That(Count, Is.Zero);
            await UniTask.NextFrame();
            Assert.That(!_ownedInstance, Is.True);
        });

        [UnityTest]
        public IEnumerator CancellationDuringAwakeReleasesOnlyTheNewInstance([Values] bool addressable) =>
            UniTask.ToCoroutine(async () =>
            {
                await UseService(addressable);
                _ownedInstance = await _service.Instantiate(Id);
                using var cancel = new CancellationTokenSource();
                GameObject late = null;
                var destroyed = 0;
                AssetInstantiationProbe.Created = instance =>
                {
                    late = instance;
                    cancel.Cancel();
                };
                AssetInstantiationProbe.Destroyed = instance =>
                {
                    if (ReferenceEquals(instance, late))
                    {
                        destroyed++;
                    }
                };

                await AssertCanceled(_service.Instantiate<AssetInstantiationProbe>(Id, cancel.Token), cancel.Token);

                Assert.That(late, Is.Not.Null);
                Assert.That(late.activeSelf, Is.False);
                Assert.That(_ownedInstance.activeSelf, Is.True);
                Assert.That(Count, Is.EqualTo(1));
                await UniTask.NextFrame();
                Assert.That(!late, Is.True);
                Assert.That(destroyed, Is.EqualTo(1));
            });

        [UnityTest]
        public IEnumerator CloneDestroyedDuringAwakeDoesNotChangeInstanceCount([Values] bool addressable) =>
            UniTask.ToCoroutine(async () =>
            {
                await UseService(addressable);
                AssetInstantiationProbe.Created = instance => Object.DestroyImmediate(instance);

                try
                {
                    _ownedInstance = await _service.Instantiate(Id);
                    Assert.Fail("Unity must reject a clone destroyed during its creation.");
                }
                catch (UnityException exception)
                {
                    Assert.That(exception.Message, Does.Contain("destroyed during creation"));
                }

                Assert.That(Count, Is.Zero);

                AssetInstantiationProbe.Created = null;
                _ownedInstance = await _service.Instantiate(Id);
                Assert.That(_ownedInstance, Is.Not.Null);
                Assert.That(Count, Is.EqualTo(1));
            });

        [UnityTest]
        public IEnumerator CancelWhileLoadingDoesNotCreateAnInstanceOrCancelAnotherCaller() =>
            UniTask.ToCoroutine(async () =>
            {
                await UseService(true, deferLoad: true);
                using var cancel = new CancellationTokenSource();
                var created = 0;
                AssetInstantiationProbe.Created = _ => created++;
                var first = _service.Instantiate(Id, cancel.Token);
                var second = _service.Instantiate(Id);

                await WaitUntil(() => _provider.ProvideCount > 0);
                var mainThread = Thread.CurrentThread.ManagedThreadId;
                var canceled = AssertCanceledOnThread(first, cancel.Token, mainThread);
                await Task.Run(cancel.Cancel);
                await canceled;

                Assert.That(second.Status, Is.EqualTo(UniTaskStatus.Pending));
                Assert.That(created, Is.Zero);
                _provider.Complete();

                _ownedInstance = await second;
                Assert.That(created, Is.EqualTo(1));
                Assert.That(Count, Is.EqualTo(1));
                Assert.That(_provider.ProvideCount, Is.EqualTo(1));
            });

        [UnityTest]
        public IEnumerator FailedLoadIsNotTurnedIntoCancellation([Values] bool addressable) =>
            UniTask.ToCoroutine(async () =>
            {
                await UseService(addressable, deferLoad: true);
                using var cancel = new CancellationTokenSource();
                var oldHandler = ResourceManager.ExceptionHandler;
                ResourceManager.ExceptionHandler = null;
                try
                {
                    var unknownId = Id + "_missing";
                    try
                    {
                        await _service.Instantiate(unknownId, cancel.Token);
                        Assert.Fail("An unknown prefab must fail.");
                    }
                    catch (InvalidOperationException exception)
                    {
                        Assert.That(exception.Message, Does.Contain(unknownId));
                    }

                    Assert.That(Handles.Count, Is.Zero);
                }
                finally
                {
                    ResourceManager.ExceptionHandler = oldHandler;
                }
            });

        private string Id => _provider == null ? _resourceId : _addressId;

        private IDictionary Handles => (IDictionary)_service.GetType()
            .GetField("_handles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_service);

        private int Count => ((IAssetHandle)Handles[Id]).Count;

        private async UniTask UseService(bool addressable, bool deferLoad = false)
        {
            if (!addressable)
            {
                _service = new ResourcesAssetService();
                return;
            }

            var initialize = Addressables.InitializeAsync(false);
            try
            {
                await initialize.Task;
                Assert.That(initialize.Status, Is.EqualTo(AsyncOperationStatus.Succeeded),
                    initialize.OperationException?.ToString());
            }
            finally
            {
                Addressables.Release(initialize);
            }

            _addressId = "CorePrefabCancellation_" + Guid.NewGuid().ToString("N");
            _provider = new DelayedPrefabProvider(_prefab, deferLoad);
            _provider.Initialize(_addressId, null);
            _locator = new ResourceLocationMap(_addressId);
            _locator.Add(_addressId, new ResourceLocationBase(_addressId, _addressId, _provider.ProviderId, typeof(GameObject)));
            Addressables.ResourceManager.ResourceProviders.Add(_provider);
            Addressables.AddResourceLocator(_locator);
            _service = new AddressablesAssetService();
        }

        private static async UniTask AssertCanceled<T>(UniTask<T> request, CancellationToken token)
        {
            try
            {
                await request;
                Assert.Fail("The request must report cancellation.");
            }
            catch (OperationCanceledException exception)
            {
                Assert.That(exception.CancellationToken, Is.EqualTo(token));
            }
        }

        private static async UniTask AssertCanceledOnThread<T>(UniTask<T> request, CancellationToken token, int thread)
        {
            await AssertCanceled(request, token);
            Assert.That(Thread.CurrentThread.ManagedThreadId, Is.EqualTo(thread));
        }

        private static async UniTask WaitUntil(Func<bool> ready)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                await UniTask.NextFrame();
            }
        }

        private sealed class DelayedPrefabProvider : ResourceProviderBase
        {
            private readonly GameObject _prefab;
            private readonly bool _deferLoad;
            private ProvideHandle _pending;

            internal int ProvideCount { get; private set; }

            internal DelayedPrefabProvider(GameObject prefab, bool deferLoad)
            {
                _prefab = prefab;
                _deferLoad = deferLoad;
            }

            public override Type GetDefaultType(IResourceLocation location) => typeof(GameObject);

            public override void Provide(ProvideHandle handle)
            {
                ProvideCount++;
                _pending = handle;
                if (!_deferLoad)
                {
                    Complete();
                }
            }

            internal void Complete() => _pending.Complete(_prefab, true, null);
        }
    }
}
#endif
