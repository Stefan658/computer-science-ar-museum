using System;
using UnityEngine;

namespace Iara.Content
{
    [CreateAssetMenu(menuName = "IARA/Exhibit model registry")]
    public sealed class ExhibitModelRegistry : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string modelKey;
            public GameObject prefab;
            public string fidelityLabel;
            public Vector3 basePosition, baseEulerAngles;
            public float baseScale = 1;
        }
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        public void Configure(params Entry[] values) { entries = values ?? Array.Empty<Entry>(); }
        public bool TryResolve(string key, out Entry result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(key) || entries == null) return false;
            var matches = 0;
            foreach (var entry in entries)
                if (entry != null && string.Equals(entry.modelKey, key, StringComparison.Ordinal)) { result = entry; matches++; }
            if (matches != 1 || result.prefab == null || string.IsNullOrWhiteSpace(result.fidelityLabel) ||
                !HasGeometry(result.prefab) || !Finite(result.basePosition) ||
                !Finite(result.baseEulerAngles) || !Finite(result.baseScale) || result.baseScale <= 0)
            { result = null; return false; }
            return true;
        }
        private static bool HasGeometry(GameObject prefab)
        {
            if (!prefab.activeSelf) return false;
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || renderer.sharedMaterial == null) continue;
                var active = true;
                for (var node = renderer.transform; node != null; node = node.parent)
                { if (!node.gameObject.activeSelf) active = false; if (node == prefab.transform) break; }
                if (!active) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (mesh != null && mesh.vertexCount > 0 && mesh.subMeshCount > 0) return true;
            }
            return false;
        }
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
