using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Iara.Application;
using Iara.AR;
using Iara.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.ARFoundation;

namespace Iara.Tests
{
    public sealed class NavigationTests
    {
        private const string SourcePath = "Assets/IARA/AR/Assets/NavigationContent.asset";
        private sealed class Load : ISceneLoad { public bool Done = true; public string Failure; public bool IsDone => Done; public string Error => Failure; }
        private sealed class Gateway : ISceneGateway
        {
            public string ActiveScene { get; set; } = "Museum";
            public bool Available = true, Throw;
            public Load Operation = new Load();
            public readonly List<string> Loads = new List<string>();
            public bool CanLoad(string name) => Available;
            public ISceneLoad Load(string name)
            {
                if (Throw) throw new InvalidOperationException("simulated load failure");
                Loads.Add(name); ActiveScene = name; return Operation;
            }
        }
        private sealed class Museum : IMuseumScene
        {
            public bool IsReady => true; public string Error => null;
            public MuseumVisit CaptureVisit() => new MuseumVisit { CategoryId = "cryptography", ExpandedIds = new[] { "ENC-01" } };
        }
        private sealed class Ar : IArScene
        {
            public bool Ready = true, Gate = true, Released, ThrowRelease;
            public string Failure;
            public bool IsReady => Ready; public string Error => Failure;
            public IEnumerator Release()
            {
                Released = true;
                if (ThrowRelease) throw new InvalidOperationException("simulated cleanup failure");
                while (!Gate) yield return null;
            }
        }
        private sealed class Provider : IArProviderOperations
        {
            public bool Gate, Pending, Unavailable, ThrowShutdown; public int Shutdowns, Starts;
            public IEnumerator Initialize() { yield break; }
            public IEnumerator CheckAvailability()
            { Pending = true; while (!Gate) yield return null; Pending = false; if (Unavailable) throw new InvalidOperationException("Simulated unavailable AR support."); }
            public IEnumerator RequestPermission() { yield break; }
            public void Start() { Starts++; }
            public void Shutdown()
            { Assert.That(Pending, Is.False); Shutdowns++; if (ThrowShutdown) throw new InvalidOperationException("Simulated native shutdown failure."); }
        }
        private static IEnumerable<object> FramesUntil(Func<bool> done)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!done() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(done(), Is.True, "Navigation condition timed out.");
        }
        private static SceneNavigationCoordinator Create(Gateway gateway, ScriptableObject source = null)
        {
            var go = new GameObject("Test navigation"); go.SetActive(false);
            var nav = go.AddComponent<SceneNavigationCoordinator>();
            nav.Configure(source ?? AssetDatabase.LoadAssetAtPath<NavigationContent>(SourcePath), gateway, false, 0.1f);
            go.SetActive(true); nav.RegisterMuseum(new Museum());
            if (SceneNavigationCoordinator.Instance == nav) nav.OpenMuseum();
            return nav;
        }
        private static bool MuseumIsReady => SceneNavigationCoordinator.Instance != null && SceneNavigationCoordinator.Instance.State == NavigationState.Museum && !SceneNavigationCoordinator.Instance.IsBusy;

        [Test]
        public void BuildScenesAndLocalCompositionReferencesAreIntact()
        {
            var scenes = EditorBuildSettings.scenes.Where(item => item.enabled).Select(item => item.path).ToArray();
            CollectionAssert.AreEqual(new[] { "Assets/IARA/Scenes/Bootstrap.unity", "Assets/IARA/Scenes/Museum.unity", "Assets/IARA/Scenes/ARExperience.unity" }, scenes);
            var source = new SerializedObject(AssetDatabase.LoadAssetAtPath<NavigationContent>(SourcePath));
            Assert.That(source.FindProperty("catalogAsset").objectReferenceValue, Is.SameAs(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/IARA/Content/Resources/museum_catalog.json")));
            Assert.That(source.FindProperty("trackingAssets").objectReferenceValue, Is.SameAs(AssetDatabase.LoadAssetAtPath<ImageTrackingAssets>("Assets/IARA/AR/Assets/ImageTrackingAssets.asset")));
        }
        [Test]
        public void MissingRegistryCannotOfferDiagnosticAr()
        {
            var source = ScriptableObject.CreateInstance<NavigationContent>();
            try
            {
                source.Configure(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/IARA/Content/Resources/museum_catalog.json"), null);
                Assert.That(source.LoadCatalog().exhibits.Length, Is.EqualTo(8));
                Assert.That(source.HasMarker("marker_enigma"), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        [Test]
        public void RegisteredContentMatchesAllEightCanonicalIds()
        {
            var source = AssetDatabase.LoadAssetAtPath<NavigationContent>(SourcePath);
            Assert.That(source, Is.Not.Null);
            var catalog = source.LoadCatalog();
            Assert.That(catalog.exhibits.Length, Is.EqualTo(8));
            foreach (var item in catalog.exhibits)
            {
                Assert.That(source.HasMarker(item.markerId), Is.True, item.exhibitId);
                Assert.That(source.HasMarker(item.markerId.ToUpperInvariant()), Is.False);
            }
            Assert.That(source.HasMarker("missing"), Is.False);
        }
        [Test]
        public void VisitRestoreValidatesBeforeMutatingState()
        {
            var state = new MuseumState(AssetDatabase.LoadAssetAtPath<NavigationContent>(SourcePath).LoadCatalog());
            state.Restore("personal-computing", new[] { "PC-01", "ENC-02" });
            Assert.That(state.CategoryId, Is.EqualTo("personal-computing"));
            CollectionAssert.AreEquivalent(new[] { "PC-01", "ENC-02" }, state.ExpandedIds);
            Assert.Throws<ArgumentException>(() => state.Restore("cryptography", new[] { "INVALID" }));
            Assert.That(state.CategoryId, Is.EqualTo("personal-computing"));
            CollectionAssert.AreEquivalent(new[] { "PC-01", "ENC-02" }, state.ExpandedIds);
        }
        [UnityTest]
        public IEnumerator BootstrapRoundTripsAllExhibitsRestoreUiAndAvoidDuplicateObjects()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Bootstrap.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            var nav = SceneNavigationCoordinator.Instance;
            var ids = nav.Catalog.exhibits.Select(item => item.exhibitId).ToArray();
            foreach (var id in ids)
            {
                var screen = UnityEngine.Object.FindFirstObjectByType<MuseumScreen>();
                screen.Filters[""].Button.onClick.Invoke();
                foreach (var entry in screen.Cards.Where(item => !item.Expanded)) entry.ToggleButton.onClick.Invoke();
                screen.Filters[nav.Catalog.exhibits.First(item => item.exhibitId == id).categoryId].Button.onClick.Invoke();
                screen.ExhibitScroll.verticalNormalizedPosition = 0.43f;
                yield return null;
                var visit = screen.CaptureVisit();
                Assert.That(screen.Cards.First(item => item.ExhibitId == id).ArActionEnabled, Is.True);
                screen.Cards.First(item => item.ExhibitId == id).ArActionButton.onClick.Invoke();
                Assert.That(nav.State, Is.EqualTo(NavigationState.LoadingAR));
                Assert.That(ExhibitSelection.ExhibitId, Is.EqualTo(id), "Selection must precede scene loading.");
                Assert.That(nav.OpenAr(id), Is.False, "Rapid taps cannot start a second load.");
                foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience && !nav.IsBusy)) yield return frame;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("ARExperience"));
                Assert.That(UnityEngine.Object.FindObjectsByType<ARSession>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                var controller = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
                Assert.That(controller.State.ExhibitId, Is.EqualTo(id));
                Assert.That(UnityEngine.Object.FindFirstObjectByType<ARSession>().enabled, Is.False, "Editor must not initialize native ARCore.");
                var panel = UnityEngine.Object.FindFirstObjectByType<NavigationPanel>();
                if (id == ids[0])
                {
                    var canvas = panel.GetComponentInParent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
                    foreach (var size in new[] { new Vector2(1440, 3088), new Vector2(1080, 2400), new Vector2(480, 800) })
                    {
                        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1080 * size.y / size.x);
                        yield return null; Canvas.ForceUpdateCanvases();
                        var safe = (RectTransform)canvas.GetComponentInChildren<SafeAreaPanel>().transform;
                        foreach (var label in panel.GetComponentsInChildren<TMPro.TMP_Text>())
                        {
                            var needed = label.GetPreferredValues(label.text, label.rectTransform.rect.width, float.PositiveInfinity).y;
                            Assert.That(needed, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 3), label.name + " at " + size);
                            AssertContained(safe, label.rectTransform);
                        }
                        AssertContained(safe, (RectTransform)panel.transform);
                        Assert.That(((RectTransform)panel.MuseumButton.transform).rect.height, Is.EqualTo(132).Within(1));
                    }
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay; yield return null;
                }
                Assert.That(panel.MuseumButton.interactable, Is.True); panel.MuseumButton.onClick.Invoke();
                Assert.That(nav.OpenMuseum(), Is.False, "No concurrent return.");
                foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame; yield return null;
                screen = UnityEngine.Object.FindFirstObjectByType<MuseumScreen>();
                var restored = screen.CaptureVisit();
                Assert.That(restored.CategoryId, Is.EqualTo(visit.CategoryId));
                CollectionAssert.AreEquivalent(visit.ExpandedIds, restored.ExpandedIds);
                Assert.That(Vector2.Distance(restored.ScrollPosition, visit.ScrollPosition), Is.LessThan(1));
                Assert.That(ExhibitSelection.ExhibitId, Is.Null.Or.Empty);
                Assert.That(UnityEngine.Object.FindObjectsByType<SceneNavigationCoordinator>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(UnityEngine.Object.FindObjectsByType<ARSession>(FindObjectsSortMode.None).Length, Is.Zero);
                Assert.That(UnityEngine.Object.FindObjectsByType<ArTrackingController>(FindObjectsSortMode.None).Length, Is.Zero);
                Assert.That(UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(UnityEngine.Object.FindObjectsByType<MuseumScreen>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            }
            // Inject a changed viewport size into the saved visit, exercising proportional restoration.
            var lastScreen = UnityEngine.Object.FindFirstObjectByType<MuseumScreen>();
            lastScreen.ExhibitScroll.verticalNormalizedPosition = 0.37f; yield return null;
            nav.OpenAr("PC-04");
            foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
            var savedNormalized = nav.Visit.NormalizedPosition; nav.Visit.ViewportSize += new Vector2(0, 200);
            nav.OpenMuseum(); foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            Assert.That(UnityEngine.Object.FindFirstObjectByType<MuseumScreen>().ExhibitScroll.verticalNormalizedPosition, Is.EqualTo(savedNormalized).Within(0.001f));
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator InvalidIdsMissingScenesAndLoadExceptionsKeepCatalogUsable()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. yield return null;
            var gateway = new Gateway(); var nav = Create(gateway);
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            gateway.Loads.Clear();
            foreach (var id in new[] { null, "", "enc-01", "ENC-99" })
            { Assert.That(nav.OpenAr(id), Is.False); Assert.That(gateway.Loads, Is.Empty); }
            gateway.Available = false;
            Assert.That(nav.OpenAr("ENC-01"), Is.False); Assert.That(nav.Status, Does.Contain("scene unavailable"));
            gateway.Available = true; gateway.Throw = true;
            Assert.That(nav.OpenAr("ENC-01"), Is.True);
            foreach (var frame in FramesUntil(() => !nav.IsBusy)) yield return frame;
            Assert.That(nav.State, Is.EqualTo(NavigationState.Error)); Assert.That(nav.Status, Does.Contain("simulated load failure"));
            Assert.That(nav.CanEnterAr("PC-04"), Is.True); Assert.That(ExhibitSelection.ExhibitId, Is.Null.Or.Empty);
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator QueuedBackWaitsForLoadAndReleaseAndIgnoresRapidTaps()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. yield return null;
            var gateway = new Gateway(); var nav = Create(gateway);
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            gateway.Loads.Clear(); gateway.Operation = new Load { Done = false };
            var ar = new Ar { Gate = false }; nav.RegisterAr(ar);
            Assert.That(nav.OpenAr("ENC-01"), Is.True); Assert.That(nav.OpenMuseum(), Is.True); Assert.That(nav.OpenMuseum(), Is.False);
            yield return null; Assert.That(ar.Released, Is.False); Assert.That(nav.CanStartAr, Is.False);
            gateway.Operation.Done = true;
            foreach (var frame in FramesUntil(() => ar.Released)) yield return frame;
            Assert.That(nav.State, Is.EqualTo(NavigationState.ReleasingAR)); Assert.That(gateway.Loads.Count, Is.EqualTo(1));
            ar.Gate = true; foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            CollectionAssert.AreEqual(new[] { "ARExperience", "Museum" }, gateway.Loads);
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator MissingArEndpointAndInvalidSelectionRecoverToMuseum()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. yield return null;
            var gateway = new Gateway(); var nav = Create(gateway);
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            Assert.That(nav.OpenAr("ENC-02"), Is.True);
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame; Assert.That(nav.Status, Does.Contain("Required scene components"));
            var ar = new Ar(); nav.RegisterAr(ar); gateway.Operation = new Load { Done = false };
            Assert.That(nav.OpenAr("EAR-01"), Is.True); ExhibitSelection.Clear(); gateway.Operation.Done = true;
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame; Assert.That(nav.Status, Does.Contain("selection is invalid")); Assert.That(ar.Released, Is.True);
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator CleanupFailureCanBeRetriedWithoutUnloadingAr()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. yield return null;
            var gateway = new Gateway(); var nav = Create(gateway);
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            gateway.Loads.Clear(); var ar = new Ar { ThrowRelease = true }; nav.RegisterAr(ar);
            nav.OpenAr("EAR-02"); foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
            nav.OpenMuseum(); foreach (var frame in FramesUntil(() => !nav.IsBusy)) yield return frame;
            Assert.That(nav.State, Is.EqualTo(NavigationState.Error)); Assert.That(gateway.Loads.Count, Is.EqualTo(1));
            Assert.That(nav.CanStartAr, Is.False); Assert.That(nav.CanReturn, Is.True);
            ar.ThrowRelease = false; nav.OpenMuseum(); foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator DuplicateCoordinatorAndMissingContentFailGracefully()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. yield return null;
            var nav = Create(new Gateway()); var duplicate = Create(new Gateway());
            yield return null; Assert.That(duplicate == null, Is.True); Assert.That(SceneNavigationCoordinator.Instance, Is.SameAs(nav));
            UnityEngine.Object.Destroy(nav.gameObject); yield return null;
            var go = new GameObject("Missing content"); go.SetActive(false);
            var missing = go.AddComponent<SceneNavigationCoordinator>(); missing.Configure(null, new Gateway(), false); go.SetActive(true);
            Assert.That(missing.State, Is.EqualTo(NavigationState.Error)); Assert.That(missing.OpenMuseum(), Is.False);
            Assert.That(missing.Status, Does.Contain("Local navigation content is missing"));
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator BackDuringPendingAvailabilityWaitsForStabilizedWorkerShutdown()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Bootstrap.unity");
            yield return new EnterPlayMode();
            { // Allocate captured test locals after the EnterPlayMode domain reload. foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            var nav = SceneNavigationCoordinator.Instance; nav.OpenAr("ENC-01");
            foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
            var lifecycle = UnityEngine.Object.FindFirstObjectByType<ArProviderLifecycle>(); lifecycle.enabled = false;
            var provider = new Provider(); var host = new GameObject("Navigation test worker").AddComponent<ArLifecycleRunner>();
            var worker = host.Initialize(provider); lifecycle.ConfigureCoordinator(worker); lifecycle.enabled = true;
            foreach (var frame in FramesUntil(() => provider.Pending)) yield return frame;
            nav.OpenMuseum(); yield return null; yield return null;
            Assert.That(nav.State, Is.EqualTo(NavigationState.ReleasingAR)); Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("ARExperience"));
            Assert.That(provider.Shutdowns, Is.Zero); Assert.That(provider.Starts, Is.Zero);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<ArTrackingController>().enabled, Is.False);
            provider.Gate = true; foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            Assert.That(provider.Shutdowns, Is.EqualTo(1)); Assert.That(provider.Starts, Is.Zero);
            nav.OpenAr("PC-01");
            foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
            lifecycle = UnityEngine.Object.FindFirstObjectByType<ArProviderLifecycle>(); lifecycle.enabled = false;
            provider.Unavailable = true; lifecycle.ConfigureCoordinator(worker); lifecycle.enabled = true;
            foreach (var frame in FramesUntil(() => provider.Shutdowns == 2)) yield return frame;
            Assert.That(UnityEngine.Object.FindFirstObjectByType<ArStatusHud>().StatusLabel.text, Does.Contain("Simulated unavailable AR support"));
            Assert.That(nav.CanReturn, Is.True); nav.OpenMuseum();
            foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
            Assert.That(provider.Starts, Is.Zero);
            UnityEngine.Object.Destroy(host.gameObject); yield return null;
            LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator AsyncLoadErrorAndArPrerequisiteFailureRecoverWithGuidance()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Museum.unity");
            yield return new EnterPlayMode();
            {
                var gateway = new Gateway(); var nav = Create(gateway);
                foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
                var ar = new Ar(); nav.RegisterAr(ar);
                gateway.Operation = new Load { Failure = "simulated asynchronous failure" };
                Assert.That(nav.OpenAr("ENC-01"), Is.True);
                foreach (var frame in FramesUntil(() => !nav.IsBusy)) yield return frame;
                Assert.That(nav.State, Is.EqualTo(NavigationState.Error)); Assert.That(nav.Status, Does.Contain("simulated asynchronous failure"));
                Assert.That(nav.CanStartAr, Is.False); Assert.That(nav.CanReturn, Is.True);
                gateway.Operation = new Load(); nav.OpenMuseum();
                foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
                ar.Ready = false; ar.Failure = "simulated missing serialized dependency";
                Assert.That(nav.OpenAr("ENC-02"), Is.True);
                foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
                Assert.That(nav.Status, Does.Contain("simulated missing serialized dependency"));
                Assert.That(ar.Released, Is.True); Assert.That(nav.CanEnterAr("PC-01"), Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator NativeCleanupErrorPreventsMuseumLoadAndRequiresRestart()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Bootstrap.unity");
            yield return new EnterPlayMode();
            {
                foreach (var frame in FramesUntil(() => MuseumIsReady)) yield return frame;
                var nav = SceneNavigationCoordinator.Instance; nav.OpenAr("ENC-01");
                foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
                var lifecycle = UnityEngine.Object.FindFirstObjectByType<ArProviderLifecycle>(); lifecycle.enabled = false;
                var provider = new Provider { ThrowShutdown = true };
                var host = new GameObject("Failed cleanup test worker").AddComponent<ArLifecycleRunner>();
                lifecycle.ConfigureCoordinator(host.Initialize(provider)); lifecycle.enabled = true;
                foreach (var frame in FramesUntil(() => provider.Pending)) yield return frame;
                nav.OpenMuseum(); provider.Gate = true;
                foreach (var frame in FramesUntil(() => nav.State == NavigationState.Error && !nav.IsBusy)) yield return frame;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("ARExperience"));
                Assert.That(nav.Status, Does.Contain("Restart the application")); Assert.That(nav.CanStartAr, Is.False);
                Assert.That(provider.Shutdowns, Is.EqualTo(1)); Assert.That(provider.Starts, Is.Zero);
                Assert.That(UnityEngine.Object.FindFirstObjectByType<ArTrackingController>().enabled, Is.False);
                UnityEngine.Object.Destroy(host.gameObject); yield return null;
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTearDown]
        public IEnumerator Cleanup() { if (UnityEngine.Application.isPlaying) yield return new ExitPlayMode(); }
        private static void AssertContained(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4]; child.GetWorldCorners(corners);
            foreach (var point in corners)
            {
                var local = parent.InverseTransformPoint(point);
                Assert.That(local.x, Is.InRange(parent.rect.xMin - 1, parent.rect.xMax + 1));
                Assert.That(local.y, Is.InRange(parent.rect.yMin - 1, parent.rect.yMax + 1));
            }
        }
    }
}
