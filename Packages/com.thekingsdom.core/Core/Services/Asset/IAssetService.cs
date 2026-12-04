using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Core.Services.Asset
{
    public interface IAssetService
    {
        UniTask<GameObject> Instantiate(string id, CancellationToken cancellationToken = default);
        GameObject Instantiate<T>(IInstance<T> instance) where T: Object;
        UniTask<T> Instantiate<T>(string id, CancellationToken cancellationToken = default) where T : MonoBehaviour;
        
        UniTask<T> Load<T>(string id) where T : Object;
        void Destroy<T>(IInstance<T> instance) where T : Object;
        void Unload<T>(IInstance<T> instance) where T : Object;
    }
}