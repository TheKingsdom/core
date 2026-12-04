using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Core.Services.Asset
{
    public interface IAssetService
    {
        UniTask<GameObject> Instantiate(string id);
        UniTask<GameObject> Instantiate(string id, CancellationToken cancellationToken);
        GameObject Instantiate<T>(IInstance<T> instance) where T: Object;
        UniTask<T> Instantiate<T>(string id) where T : MonoBehaviour;
        UniTask<T> Instantiate<T>(string id, CancellationToken cancellationToken) where T : MonoBehaviour;
        
        UniTask<T> Load<T>(string id) where T : Object;
        void Destroy<T>(IInstance<T> instance) where T : Object;
        void Unload<T>(IInstance<T> instance) where T : Object;
    }
}