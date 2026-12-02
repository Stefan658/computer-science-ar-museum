using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace Iara.AR
{
    // Survives scene unload specifically to finish ARSession's shared availability check.
    public sealed class ArLifecycleRunner : MonoBehaviour
    {
        private static ArLifecycleRunner instance;
        private ArLifecycleCoordinator coordinator;
        public static ArLifecycleCoordinator Coordinator
        {
            get
            {
                if (instance == null)
                {
                    var owner = new GameObject("IARA AR lifecycle worker");
                    instance = owner.AddComponent<ArLifecycleRunner>();
                    instance.Initialize(new UnityArProviderOperations());
                }
                return instance.coordinator;
            }
        }
        public ArLifecycleCoordinator Initialize(IArProviderOperations operations)
        {
            if (coordinator != null) throw new InvalidOperationException("Lifecycle worker already initialized.");
            DontDestroyOnLoad(gameObject);
            coordinator = new ArLifecycleCoordinator(operations);
            StartCoroutine(coordinator.Run());
            return coordinator;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { instance = null; }
    }

    internal sealed class UnityArProviderOperations : IArProviderOperations
    {
        private XRManagerSettings manager;
        private bool ownsLoader;
        public IEnumerator Initialize()
        {
            manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (manager == null) throw new InvalidOperationException("XR configuration unavailable.");
            if (manager.activeLoader != null) throw new InvalidOperationException("The XR loader already has an external owner.");
            ownsLoader = true;
            yield return manager.InitializeLoader();
            if (!manager.isInitializationComplete || manager.activeLoader == null)
                throw new InvalidOperationException("ARCore could not initialize. Check device prerequisites.");
        }
        public IEnumerator CheckAvailability()
        {
            yield return ARSession.CheckAvailability();
            if (ARSession.state != ARSessionState.Ready && ARSession.state != ARSessionState.SessionInitializing && ARSession.state != ARSessionState.SessionTracking)
                throw new InvalidOperationException("AR support unavailable. Provision ARCore before offline use.");
        }
        public IEnumerator RequestPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
                var timeout = Time.realtimeSinceStartupAsDouble + 30;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) && Time.realtimeSinceStartupAsDouble < timeout)
                    yield return null;
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
                    throw new InvalidOperationException("Camera permission is required. Grant it in Android settings and reopen AR.");
            }
#endif
            yield break;
        }
        public void Start() { manager.StartSubsystems(); }
        public void Shutdown()
        {
            if (ownsLoader && manager != null && manager.isInitializationComplete) manager.DeinitializeLoader();
            ownsLoader = false; manager = null;
        }
    }
}
