using System;
using System.Collections;
using System.Collections.Generic;
using Iara.Content;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Iara.Application
{
    public sealed class SceneNavigationCoordinator : MonoBehaviour
    {
        public const string MuseumScene = "Museum", ArScene = "ARExperience";
        [SerializeField] private ScriptableObject contentSource;
        [SerializeField] private bool openMuseumOnStart = true;
        private INavigationContent content;
        private ISceneGateway gateway;
        private IMuseumScene museum;
        private IArScene ar;
        private bool transitioning, returnQueued;
        private string museumNotice;
        private float readyTimeout = 5;
        public static SceneNavigationCoordinator Instance { get; private set; }
        public MuseumCatalog Catalog { get; private set; }
        public MuseumVisit Visit { get; private set; }
        public NavigationState State { get; private set; } = NavigationState.Initializing;
        public string Status { get; private set; } = "Opening the offline museum...";
        public bool IsBusy => transitioning;
        public bool CanStartAr => State == NavigationState.ARExperience && gateway.ActiveScene == ArScene && ar != null && ar.IsReady;
        public bool CanReturn => !returnQueued && (State == NavigationState.LoadingAR ||
            (!transitioning && gateway != null && gateway.ActiveScene == ArScene));
        public event Action Changed;

        public void Configure(ScriptableObject source, ISceneGateway scenes = null, bool autoStart = true, float sceneReadyTimeout = 5)
        { contentSource = source; gateway = scenes; openMuseumOnStart = autoStart; readyTimeout = sceneReadyTimeout; }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            gateway = gateway ?? new UnitySceneGateway();
            PrepareCatalog();
        }
        private void Start() { if (Instance == this && openMuseumOnStart && Catalog != null) OpenMuseum(); }
        private bool PrepareCatalog()
        {
            try
            {
                content = contentSource as INavigationContent ?? throw new FormatException("Local navigation content is missing.");
                Catalog = content.LoadCatalog();
                return true;
            }
            catch (Exception exception) { Fail("The bundled catalog could not be opened. " + exception.Message); return false; }
        }
        public void RegisterMuseum(IMuseumScene view) { museum = view; }
        public void UnregisterMuseum(IMuseumScene view) { if (ReferenceEquals(museum, view)) museum = null; }
        public void RegisterAr(IArScene view) { ar = view; }
        public void UnregisterAr(IArScene view) { if (ReferenceEquals(ar, view)) ar = null; }
        public bool CanEnterAr(string id)
        {
            if (transitioning || Catalog == null || gateway == null || gateway.ActiveScene != MuseumScene) return false;
            if (State != NavigationState.Museum && State != NavigationState.Error) return false;
            return HasRegisteredExhibit(id);
        }
        public bool HasRegisteredExhibit(string id)
        {
            if (Catalog == null || content == null) return false;
            try { return content.HasMarker(new MarkerMap(Catalog).MarkerFor(id)); }
            catch (ArgumentException) { return false; }
        }
        public bool OpenAr(string id)
        {
            if (transitioning) return false;
            if (!CanEnterAr(id)) { Fail("AR unavailable: select an exhibit with a registered local marker."); return false; }
            if (!gateway.CanLoad(ArScene)) { Fail("AR scene unavailable in this installation. The catalog remains offline and usable."); return false; }
            if (museum == null || !museum.IsReady) { Fail("The collection is not ready yet."); return false; }
            Visit = museum.CaptureVisit();
            ExhibitSelection.Select(Catalog, id); // Handoff occurs before starting any scene load.
            transitioning = true; returnQueued = false;
            SetState(NavigationState.LoadingAR, "Opening AR diagnostics...");
            StartCoroutine(EnterAr());
            return true;
        }
        public bool OpenMuseum()
        {
            if (transitioning)
            {
                if (State != NavigationState.LoadingAR || returnQueued) return false;
                returnQueued = true; Status = "AR is opening. Return to Museum is queued."; Changed?.Invoke(); return true;
            }
            if (gateway != null && gateway.ActiveScene == MuseumScene && State == NavigationState.Museum) return false;
            if (Catalog == null && !PrepareCatalog()) return false;
            if (!gateway.CanLoad(MuseumScene)) { Fail("Museum scene unavailable in this installation."); return false; }
            transitioning = true;
            if (gateway.ActiveScene == ArScene) StartCoroutine(LeaveAr());
            else StartCoroutine(LoadMuseum());
            return true;
        }
        private IEnumerator EnterAr()
        {
            bool loaded = false;
            yield return LoadScene(ArScene, success => loaded = success);
            if (!loaded) { ExhibitSelection.Clear(); transitioning = false; returnQueued = false; Changed?.Invoke(); yield break; }
            yield return WaitForSceneReady(false);
            if (State == NavigationState.Error || returnQueued)
            {
                if (State == NavigationState.Error) museumNotice = Status;
                // The AR gate is still closed. Release any waiting lifecycle request before returning.
                yield return LeaveAr();
                yield break;
            }
            transitioning = false;
            SetState(NavigationState.ARExperience, "AR diagnostics only / final models and demonstrations are unavailable.");
        }
        private IEnumerator LeaveAr()
        {
            SetState(NavigationState.ReleasingAR, "Stopping tracking and finishing AR cleanup before returning...");
            Exception failure = null;
            if (ar != null) yield return Drain(ar.Release, exception => failure = exception);
            if (failure != null)
            { transitioning = false; Fail("AR cleanup could not finish. Retry Back to Museum. " + failure.Message); yield break; }
            yield return LoadMuseum();
        }
        private IEnumerator LoadMuseum()
        {
            SetState(NavigationState.LoadingMuseum, "Opening the collection and restoring your place...");
            ExhibitSelection.Clear();
            bool loaded = false;
            yield return LoadScene(MuseumScene, success => loaded = success);
            if (loaded) yield return WaitForSceneReady(true);
            transitioning = false; returnQueued = false;
            if (loaded && State != NavigationState.Error)
            { SetState(NavigationState.Museum, museumNotice ?? "Offline collection / diagnostic AR available for registered exhibits."); museumNotice = null; }
            else Changed?.Invoke();
        }
        private IEnumerator LoadScene(string name, Action<bool> completed)
        {
            ISceneLoad operation = null; Exception failure = null;
            try { operation = gateway.Load(name) ?? throw new InvalidOperationException("Scene loading did not start."); }
            catch (Exception exception) { failure = exception; }
            if (failure != null) { Fail("Could not open " + name + ". " + failure.Message); completed(false); yield break; }
            while (!operation.IsDone) yield return null; // Unity scene loads are not safely cancellable.
            if (!string.IsNullOrEmpty(operation.Error) || gateway.ActiveScene != name)
            { Fail("Could not open " + name + ". " + operation.Error); completed(false); yield break; }
            completed(true);
        }
        private IEnumerator WaitForSceneReady(bool collection)
        {
            yield return null; // Allow new scene Start callbacks to register their endpoints.
            if (!collection && !HasRegisteredExhibit(ExhibitSelection.ExhibitId))
            { Fail("AR selection is invalid or missing. Please select an exhibit in Museum."); yield break; }
            var deadline = Time.realtimeSinceStartupAsDouble + readyTimeout;
            while (true)
            {
                var ready = collection ? museum != null && museum.IsReady : ar != null && ar.IsReady;
                var error = collection ? museum?.Error : ar?.Error;
                if (ready) yield break;
                if (!string.IsNullOrEmpty(error) || Time.realtimeSinceStartupAsDouble >= deadline)
                { Fail("Scene initialization failed. " + (error ?? "Required scene components are missing.")); yield break; }
                yield return null;
            }
        }
        private static IEnumerator Drain(Func<IEnumerator> operation, Action<Exception> fail)
        {
            var stack = new Stack<IEnumerator>();
            try { stack.Push(operation()); } catch (Exception exception) { fail(exception); }
            while (stack.Count > 0)
            {
                object value = null; bool moved = false; Exception error = null;
                try { moved = stack.Peek().MoveNext(); if (moved) value = stack.Peek().Current; }
                catch (Exception exception) { error = exception; }
                if (error != null) { fail(error); yield break; }
                if (!moved) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                if (value is IEnumerator nested) stack.Push(nested); else yield return value;
            }
        }
        private void SetState(NavigationState state, string message) { State = state; Status = message; Changed?.Invoke(); }
        private void Fail(string message) { SetState(NavigationState.Error, message); }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { Instance = null; }

        private sealed class UnitySceneGateway : ISceneGateway
        {
            public string ActiveScene => SceneManager.GetActiveScene().name;
            public bool CanLoad(string name) => UnityEngine.Application.CanStreamedLevelBeLoaded(name);
            public ISceneLoad Load(string name) => new UnityLoad(SceneManager.LoadSceneAsync(name, LoadSceneMode.Single));
        }
        private sealed class UnityLoad : ISceneLoad
        {
            private readonly AsyncOperation operation;
            public UnityLoad(AsyncOperation loading) { operation = loading ?? throw new InvalidOperationException("Missing scene operation."); }
            public bool IsDone => operation.isDone;
            public string Error => null;
        }
    }
}
