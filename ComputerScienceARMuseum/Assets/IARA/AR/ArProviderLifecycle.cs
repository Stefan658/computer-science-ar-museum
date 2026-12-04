using System;
using System.Collections;
using Iara.Application;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Iara.AR
{
    // Scene adapter only. Shared asynchronous XR work belongs to ArLifecycleRunner.
    public sealed class ArProviderLifecycle : MonoBehaviour
    {
        [SerializeField] private ARSession session;
        [SerializeField] private ARTrackedImageManager images;
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private ARCameraBackground background;
        [SerializeField] private ArTrackingController controller;
        [SerializeField] private ARInputManager inputManager;
        public void ConfigureInput(ARInputManager input) { inputManager = input; }
        private ArLifecycleCoordinator injectedCoordinator;
        private ArLifecycleCoordinator.Request request;
        private ArLifecycleCoordinator.Request lastReleased;
        private bool started;
        public string InitializationError { get; private set; }
        public void Configure(ARSession value, ARTrackedImageManager imageManager, ARCameraManager camera,
            ARCameraBackground cameraBackground, ArTrackingController tracking)
        { session = value; images = imageManager; cameraManager = camera; background = cameraBackground; controller = tracking; }
        public void ConfigureCoordinator(ArLifecycleCoordinator coordinator)
        {
            if (isActiveAndEnabled) throw new InvalidOperationException("Configure an inactive lifecycle component.");
            injectedCoordinator = coordinator;
        }
        private void Start() { started = true; BeginRequest(); }
        private void OnEnable()
        {
            ExhibitSelection.Changed += OnSelectionChanged;
            if (started) BeginRequest();
        }
        private void OnSelectionChanged() { if (started) BeginRequest(); }
        private void BeginRequest()
        {
            if (request != null && !request.Completed) return;
            InitializationError = null;
            if (session == null || images == null || cameraManager == null || background == null || inputManager == null || controller == null || !controller.IsReady)
            {
                InitializationError = "AR scene dependencies are missing or unavailable.";
                if (controller != null) controller.SetProviderStatus(InitializationError);
                DisableComponents();
                return;
            }
            session.attemptUpdate = false;
            if (injectedCoordinator == null && UnityEngine.Application.isEditor)
            { controller.SetProviderStatus("Editor / simulated observations only; no camera tracking."); return; }
            if (injectedCoordinator == null && UnityEngine.Application.platform != RuntimePlatform.Android)
            { controller.SetProviderStatus("The configured AR provider requires Android."); return; }
            var coordinator = injectedCoordinator ?? ArLifecycleRunner.Coordinator;
            request = coordinator.Acquire(
                () => this != null && isActiveAndEnabled && controller != null && controller.IsReady && !string.IsNullOrEmpty(ExhibitSelection.ExhibitId)
                    && (SceneNavigationCoordinator.Instance == null || SceneNavigationCoordinator.Instance.CanStartAr),
                EnableComponents, DisableComponents,
                message => { if (this != null && isActiveAndEnabled && controller != null) controller.SetProviderStatus(message); });
        }
        private void EnableComponents()
        {
            if (this == null || !isActiveAndEnabled) return;
            inputManager.enabled = true;
            cameraManager.enabled = true; background.enabled = true; images.enabled = true; session.enabled = true;
        }
        private void DisableComponents()
        {
            if (images != null) images.enabled = false;
            if (session != null) session.enabled = false;
            if (background != null) background.enabled = false;
            if (cameraManager != null) cameraManager.enabled = false;
            if (inputManager != null) inputManager.enabled = false;
        }
        private void OnDisable()
        {
            ExhibitSelection.Changed -= OnSelectionChanged;
            if (request != null) lastReleased = request;
            request?.Release();
            request = null;
            DisableComponents();
        }
        public IEnumerator ReleaseAndWait()
        {
            var pending = request ?? lastReleased;
            enabled = false;
            pending?.Release();
            while (pending != null && !pending.Completed) yield return null;
            if (pending?.CleanupError != null)
                throw new InvalidOperationException("Native AR cleanup failed. Restart the application before entering AR again.", pending.CleanupError);
        }
    }
}
