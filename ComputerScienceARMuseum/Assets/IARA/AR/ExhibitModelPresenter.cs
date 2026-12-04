using Iara.Content;
using UnityEngine;

namespace Iara.AR
{
    // Owns one visible instance; geometry is baked by Editor tooling, never generated at runtime.
    public sealed class ExhibitModelPresenter
    {
        private readonly ExhibitModelRegistry registry;
        private readonly GameObject fallback;
        private readonly Transform modelBase, userRoot;
        private GameObject prefab;
        public GameObject Instance { get; private set; }
        public bool IsFallback { get; private set; }
        public string Label { get; private set; }
        public ExhibitModelPresenter(ExhibitModelRegistry models, GameObject diagnostic, Transform baseline, Transform user)
        { registry = models; fallback = diagnostic; modelBase = baseline; userRoot = user; }
        public void Select(string key, string exhibitId)
        {
            ExhibitModelRegistry.Entry entry = null;
            IsFallback = registry == null || !registry.TryResolve(key, out entry);
            var next = IsFallback ? fallback : entry.prefab;
            modelBase.localPosition = IsFallback ? Vector3.zero : entry.basePosition;
            modelBase.localRotation = IsFallback ? Quaternion.identity : Quaternion.Euler(entry.baseEulerAngles);
            modelBase.localScale = Vector3.one * (IsFallback ? 1 : entry.baseScale);
            Label = string.IsNullOrEmpty(exhibitId) ? "Select an exhibit to explore."
                : IsFallback ? exhibitId + " / diagnostic fallback; no exhibit model available."
                : exhibitId + " / " + entry.fidelityLabel;
            if (prefab == next && Instance != null) return;
            if (Instance != null) { Instance.SetActive(false); Object.Destroy(Instance); }
            prefab = next;
            Instance = Object.Instantiate(next, userRoot);
            Instance.SetActive(false);
        }
    }
}
