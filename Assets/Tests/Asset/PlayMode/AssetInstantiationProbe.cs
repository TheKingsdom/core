using System;
using UnityEngine;

namespace Core.Tests.Asset
{
    internal sealed class AssetInstantiationProbe : MonoBehaviour
    {
        internal static Action<GameObject> Created { get; set; }
        internal static Action<GameObject> Destroyed { get; set; }

        private void Awake() => Created?.Invoke(gameObject);

        private void OnDestroy() => Destroyed?.Invoke(gameObject);
    }
}
