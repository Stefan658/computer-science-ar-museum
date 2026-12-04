using System;
using Iara.Application;
using Iara.Content;
using UnityEngine;

namespace Iara.AR
{
    // Composition asset: Application consumes the interface, never the XR library type.
    public sealed class NavigationContent : ScriptableObject, INavigationContent
    {
        [SerializeField] private TextAsset catalogAsset;
        [SerializeField] private ImageTrackingAssets trackingAssets;
        public void Configure(TextAsset catalog, ImageTrackingAssets assets) { catalogAsset = catalog; trackingAssets = assets; }
        public MuseumCatalog LoadCatalog() => catalogAsset != null ? MuseumCatalog.Parse(catalogAsset.text)
            : throw new FormatException("The local catalog TextAsset is missing.");
        public bool HasMarker(string markerId)
        {
            if (trackingAssets == null || trackingAssets.ReferenceLibrary == null || trackingAssets.DiagnosticPrefab == null) return false;
            var matches = 0;
            foreach (var image in trackingAssets.ReferenceLibrary)
                if (string.Equals(image.name, markerId, StringComparison.Ordinal) && image.texture != null &&
                    image.specifySize && image.width > 0 && image.height > 0) matches++;
            return matches == 1;
        }
    }
}
