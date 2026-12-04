using System.Collections;
using Iara.Application;
using UnityEngine;

namespace Iara.AR
{
    public sealed class ArNavigationBridge : MonoBehaviour, IArScene
    {
        [SerializeField] private ArTrackingController tracking;
        [SerializeField] private ArProviderLifecycle lifecycle;
        private SceneNavigationCoordinator navigation;
        public bool IsReady => tracking != null && tracking.IsReady && lifecycle != null && string.IsNullOrEmpty(lifecycle.InitializationError);
        public string Error => tracking == null || lifecycle == null ? "AR navigation dependencies are missing."
            : !tracking.IsReady ? tracking.StatusMessage : lifecycle.InitializationError;
        public void Configure(ArTrackingController controller, ArProviderLifecycle provider) { tracking = controller; lifecycle = provider; }
        private void Start()
        {
            navigation = SceneNavigationCoordinator.Instance;
            if (navigation != null) navigation.RegisterAr(this);
        }
        public IEnumerator Release()
        {
            if (tracking != null) tracking.enabled = false; // Immediately unsubscribe and hide the sole visualization.
            if (lifecycle != null) yield return lifecycle.ReleaseAndWait();
        }
        private void OnDestroy() { if (navigation != null) navigation.UnregisterAr(this); }
    }
}
