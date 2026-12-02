using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
using UnityEngine.XR.ARSubsystems;

namespace Iara.Tests
{
    public sealed class StabilizationTests
    {
        private sealed class Provider : IArProviderOperations
        {
            public bool InitializeGate = true, AvailabilityGate = true, PermissionGate = true, Pending;
            public int Initializes, Checks, Permissions, Starts, Shutdowns, Resources, ShutdownWhilePending;
            public string ThrowStage;
            public IEnumerator Initialize()
            {
                if (Resources != 0) throw new InvalidOperationException("Overlapping provider owners.");
                Resources++; Initializes++;
                while (!InitializeGate) yield return null;
                if (ThrowStage == "initialize") throw new InvalidOperationException("initialize failure");
            }
            public IEnumerator CheckAvailability()
            {
                Checks++; Pending = true;
                while (!AvailabilityGate) yield return null;
                Pending = false;
                yield return NestedCheck();
            }
            private IEnumerator NestedCheck()
            { if (ThrowStage == "availability") throw new InvalidOperationException("availability failure"); yield break; }
            public IEnumerator RequestPermission()
            {
                Permissions++;
                while (!PermissionGate) yield return null;
                if (ThrowStage == "permission") throw new InvalidOperationException("permission failure");
            }
            public void Start() { if (Pending) throw new InvalidOperationException("Started while pending."); Starts++; }
            public void Shutdown()
            {
                if (Pending) { ShutdownWhilePending++; throw new InvalidOperationException("Abandoned shared availability."); }
                Shutdowns++; Resources = 0;
            }
        }
        private sealed class Client
        {
            public bool Ready = true;
            public int Enables, Disables;
            public readonly List<string> Reports = new List<string>();
            public ArLifecycleCoordinator.Request Acquire(ArLifecycleCoordinator coordinator) => coordinator.Acquire(
                () => Ready, () => Enables++, () => Disables++, message => Reports.Add(message));
        }
        private sealed class Pump : IDisposable
        {
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            public Pump(IEnumerator root) { stack.Push(root); }
            public void Frame()
            {
                for (var budget = 0; budget < 500 && stack.Count > 0; budget++)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                    if (top.Current is IEnumerator child) stack.Push(child); else return;
                }
                Assert.Fail("Lifecycle worker did not yield.");
            }
            public void Until(Func<bool> condition)
            { for (var i = 0; i < 80 && !condition(); i++) Frame(); Assert.That(condition(), Is.True, "Lifecycle condition timed out."); }
            public void Dispose() { while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose(); }
        }

        [Test]
        public void DelayedAvailabilityShutdownCompletionAndLatestReentryAreSerialized()
        {
            var provider = new Provider { AvailabilityGate = false };
            var coordinator = new ArLifecycleCoordinator(provider);
            using (var pump = new Pump(coordinator.Run()))
            {
                var first = new Client(); var old = first.Acquire(coordinator);
                pump.Until(() => provider.Pending);
                old.Release(); var reportCount = first.Reports.Count;
                var skipped = new Client(); skipped.Acquire(coordinator);
                var latest = new Client(); var next = latest.Acquire(coordinator);
                for (var i = 0; i < 10; i++) pump.Frame();
                Assert.That(provider.Initializes, Is.EqualTo(1)); Assert.That(provider.Shutdowns, Is.Zero);
                provider.AvailabilityGate = true;
                pump.Until(() => latest.Enables == 1);
                Assert.That(first.Enables, Is.Zero); Assert.That(skipped.Enables, Is.Zero);
                Assert.That(first.Reports.Count, Is.EqualTo(reportCount));
                Assert.That(old.Completed, Is.True); Assert.That(provider.Shutdowns, Is.EqualTo(1));
                Assert.That(provider.Initializes, Is.EqualTo(2)); Assert.That(provider.Resources, Is.EqualTo(1));
                next.Release(); pump.Until(() => next.Completed);
                Assert.That(provider.ShutdownWhilePending, Is.Zero); Assert.That(provider.Resources, Is.Zero);
            }
        }
        [TestCase("initialize")]
        [TestCase("permission")]
        public void ShutdownDuringOtherAsyncStagesDoesNotEnableStaleClient(string stage)
        {
            var provider = new Provider { InitializeGate = stage != "initialize", PermissionGate = stage != "permission" };
            var coordinator = new ArLifecycleCoordinator(provider);
            using (var pump = new Pump(coordinator.Run()))
            {
                var first = new Client(); var request = first.Acquire(coordinator);
                pump.Until(() => stage == "initialize" ? provider.Initializes == 1 : provider.Permissions == 1);
                request.Release(); var second = new Client(); var next = second.Acquire(coordinator);
                pump.Frame(); Assert.That(provider.Initializes, Is.EqualTo(1));
                provider.InitializeGate = provider.PermissionGate = true;
                pump.Until(() => second.Enables == 1);
                Assert.That(first.Enables, Is.Zero); Assert.That(provider.Starts, Is.EqualTo(1));
                next.Release(); pump.Until(() => next.Completed);
                Assert.That(provider.Shutdowns, Is.EqualTo(2));
            }
        }
        [Test]
        public void RepeatedStartsAndReleasesAreIdempotentAndWaitForSelection()
        {
            var provider = new Provider(); var coordinator = new ArLifecycleCoordinator(provider);
            using (var pump = new Pump(coordinator.Run()))
            {
                for (var cycle = 0; cycle < 5; cycle++)
                {
                    var client = new Client { Ready = false }; var request = client.Acquire(coordinator);
                    pump.Frame(); pump.Frame(); Assert.That(provider.Initializes, Is.EqualTo(cycle));
                    client.Ready = true; pump.Until(() => client.Enables == 1);
                    request.Release(); request.Release(); pump.Until(() => request.Completed);
                    Assert.That(client.Disables, Is.EqualTo(1)); Assert.That(provider.Resources, Is.Zero);
                }
                Assert.That(provider.Initializes, Is.EqualTo(5)); Assert.That(provider.Shutdowns, Is.EqualTo(5));
            }
        }
        [TestCase("initialize")]
        [TestCase("availability")]
        [TestCase("permission")]
        public void NestedProviderFailureCleansUpAndAllowsAnotherRequest(string stage)
        {
            var provider = new Provider { ThrowStage = stage }; var coordinator = new ArLifecycleCoordinator(provider);
            using (var pump = new Pump(coordinator.Run()))
            {
                var first = new Client(); var request = first.Acquire(coordinator);
                pump.Until(() => request.Completed);
                Assert.That(provider.Resources, Is.Zero); Assert.That(first.Enables, Is.Zero);
                Assert.That(first.Reports.Last(), Does.Contain(stage + " failure"));
                provider.ThrowStage = null;
                var second = new Client(); var next = second.Acquire(coordinator);
                pump.Until(() => second.Enables == 1); next.Release(); pump.Until(() => next.Completed);
                Assert.That(provider.Shutdowns, Is.EqualTo(2));
            }
        }
        [Test]
        public void CancelledWaitingRequestCompletesWithoutStartingProvider()
        {
            var provider = new Provider(); var coordinator = new ArLifecycleCoordinator(provider);
            using (var pump = new Pump(coordinator.Run()))
            {
                var client = new Client { Ready = false }; var request = client.Acquire(coordinator);
                pump.Frame(); request.Release(); pump.Until(() => request.Completed);
                Assert.That(provider.Initializes, Is.Zero); Assert.That(client.Enables, Is.Zero);
                var replacement = new Client(); var next = replacement.Acquire(coordinator);
                pump.Until(() => replacement.Enables == 1); next.Release(); pump.Until(() => next.Completed);
                Assert.That(provider.Shutdowns, Is.EqualTo(1));
            }
        }
        [UnityTest]
        public IEnumerator PersistentWorkerCompletesAvailabilityAcrossSceneUnload()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity");
            yield return new EnterPlayMode(); yield return null;
            var provider = new Provider { AvailabilityGate = false };
            var host = new GameObject("Stabilization fake provider worker").AddComponent<ArLifecycleRunner>();
            var coordinator = host.Initialize(provider);
            var first = new Client(); var request = first.Acquire(coordinator);
            for (var i = 0; i < 80 && !provider.Pending; i++) yield return null;
            Assert.That(provider.Pending, Is.True);
            request.Release();
            yield return SceneManager.LoadSceneAsync("Museum", LoadSceneMode.Single);
            Assert.That(host != null, Is.True); Assert.That(provider.Shutdowns, Is.Zero);
            var second = new Client(); var next = second.Acquire(coordinator);
            provider.AvailabilityGate = true;
            for (var i = 0; i < 80 && second.Enables == 0; i++) yield return null;
            Assert.That(second.Enables, Is.EqualTo(1)); Assert.That(first.Enables, Is.Zero);
            Assert.That(provider.ShutdownWhilePending, Is.Zero); Assert.That(provider.Shutdowns, Is.EqualTo(1));
            next.Release(); for (var i = 0; i < 80 && !next.Completed; i++) yield return null;
            Assert.That(next.Completed, Is.True); Assert.That(provider.Shutdowns, Is.EqualTo(2));
            UnityEngine.Object.Destroy(host.gameObject); yield return null;
            LogAssert.NoUnexpectedReceived(); yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator SameLifecycleComponentCanBeEnabledDisabledAndEnabledAgain()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity");
            yield return new EnterPlayMode(); yield return null; yield return null;
            ExhibitSelection.Clear();
            var lifecycle = UnityEngine.Object.FindFirstObjectByType<ArProviderLifecycle>();
            var provider = new Provider(); var coordinator = new ArLifecycleCoordinator(provider);
            lifecycle.enabled = false; lifecycle.ConfigureCoordinator(coordinator);
            for (var i = 1; i <= 3; i++)
            {
                lifecycle.enabled = true; yield return null;
                Assert.That(lifecycle.InitializationError, Is.Null);
                Assert.That(coordinator.Revision, Is.EqualTo(i));
                lifecycle.enabled = false; lifecycle.enabled = false;
            }
            Assert.That(provider.Initializes, Is.Zero, "No selection must not start a provider.");
            LogAssert.NoUnexpectedReceived(); yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator MissingTrackingDependenciesFailWithoutOrphanVisualsOrExceptions()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity");
            yield return new EnterPlayMode(); yield return null;
            var original = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
            var serialized = new SerializedObject(original);
            var catalog = (TextAsset)serialized.FindProperty("catalogAsset").objectReferenceValue;
            var assets = (ImageTrackingAssets)serialized.FindProperty("assets").objectReferenceValue;
            var images = UnityEngine.Object.FindFirstObjectByType<ARTrackedImageManager>();
            foreach (var missing in new[] { "catalog", "assets", "images", "pose", "user", "library", "prefab", "library-mismatch" })
            {
                var fixture = new GameObject("Missing " + missing); fixture.SetActive(false);
                var pose = new GameObject("Pose").transform; pose.SetParent(fixture.transform);
                var user = new GameObject("User").transform; user.SetParent(pose);
                var references = assets;
                ImageTrackingAssets alternate = null; XRReferenceImageLibrary library = null;
                if (missing == "library-mismatch" || missing == "library" || missing == "prefab")
                {
                    if (missing == "library-mismatch") library = UnityEngine.Object.Instantiate(assets.ReferenceLibrary);
                    alternate = ScriptableObject.CreateInstance<ImageTrackingAssets>();
                    alternate.Configure(missing == "library" ? null : library != null ? library : assets.ReferenceLibrary,
                        missing == "prefab" ? null : assets.DiagnosticPrefab);
                    references = alternate;
                }
                var tracking = fixture.AddComponent<ArTrackingController>();
                tracking.Configure(missing == "catalog" ? null : catalog, missing == "assets" ? null : references,
                    missing == "images" ? null : images, missing == "pose" ? null : pose, missing == "user" ? null : user);
                fixture.SetActive(true); yield return null;
                Assert.That(tracking.IsReady, Is.False); Assert.That(tracking.enabled, Is.False);
                Assert.That(tracking.Visualization, Is.Null); Assert.That(fixture.GetComponentsInChildren<MeshRenderer>(true), Is.Empty);
                StringAssert.Contains("AR content unavailable", tracking.StatusMessage);
                UnityEngine.Object.Destroy(fixture);
                if (alternate != null) UnityEngine.Object.Destroy(alternate);
                if (library != null) UnityEngine.Object.Destroy(library);
                yield return null;
            }
            LogAssert.NoUnexpectedReceived(); yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator MissingLifecycleDependenciesFailBeforeAnyProviderStartup()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity");
            yield return new EnterPlayMode(); yield return null;
            var session = UnityEngine.Object.FindFirstObjectByType<ARSession>();
            var images = UnityEngine.Object.FindFirstObjectByType<ARTrackedImageManager>();
            var camera = UnityEngine.Object.FindFirstObjectByType<ARCameraManager>();
            var background = UnityEngine.Object.FindFirstObjectByType<ARCameraBackground>();
            var tracking = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
            var input = UnityEngine.Object.FindFirstObjectByType<ARInputManager>();
            foreach (var missing in new[] { "session", "images", "camera", "background", "controller", "input" })
            {
                var fixture = new GameObject("Missing lifecycle " + missing); fixture.SetActive(false);
                var lifecycle = fixture.AddComponent<ArProviderLifecycle>();
                var provider = new Provider(); var coordinator = new ArLifecycleCoordinator(provider);
                lifecycle.ConfigureCoordinator(coordinator);
                lifecycle.Configure(missing == "session" ? null : session, missing == "images" ? null : images,
                    missing == "camera" ? null : camera, missing == "background" ? null : background, missing == "controller" ? null : tracking);
                lifecycle.ConfigureInput(missing == "input" ? null : input);
                fixture.SetActive(true); yield return null;
                Assert.That(lifecycle.InitializationError, Is.Not.Null);
                Assert.That(coordinator.Revision, Is.Zero); Assert.That(provider.Initializes, Is.Zero);
                UnityEngine.Object.Destroy(fixture); yield return null;
            }
            LogAssert.NoUnexpectedReceived(); yield return new ExitPlayMode();
        }

        [TestCase("PavilionFilterView")]
        [TestCase("ExhibitCardView")]
        public void IncompatiblePrefabGuardPreservesContentMetadataAndGuid(string component)
        {
            // Editor utilities live in Assembly-CSharp-Editor; avoid moving assemblies just for this regression.
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("Iara.Editor.MuseumUiBuilder"))
                .First(candidate => candidate != null);
            var method = type.GetMethod("RequireCompatiblePrefab", BindingFlags.Public | BindingFlags.Static)
                .MakeGenericMethod(component == "PavilionFilterView" ? typeof(PavilionFilterView) : typeof(ExhibitCardView));
            var folder = "Assets/__IaraStabilizationTests_" + Guid.NewGuid().ToString("N");
            var path = folder + "/Authored.prefab";
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            var authored = new GameObject("Authored content must survive");
            try
            {
                PrefabUtility.SaveAsPrefabAsset(authored, path);
                var bytes = File.ReadAllBytes(path); var metadata = File.ReadAllBytes(path + ".meta");
                var guid = AssetDatabase.AssetPathToGUID(path);
                var error = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, new object[] { path }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
                CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
                CollectionAssert.AreEqual(metadata, File.ReadAllBytes(path + ".meta"));
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(authored);
                Assert.That(AssetDatabase.DeleteAsset(folder), Is.True, "Remove only this test's newly created fixture.");
            }
        }
        [TestCase("PavilionFilter.prefab", "PavilionFilterView")]
        [TestCase("ExhibitCard.prefab", "ExhibitCardView")]
        public void CompatiblePrefabGuardPreservesExistingAssetAndMetadata(string filename, string component)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("Iara.Editor.MuseumUiBuilder"))
                .First(candidate => candidate != null);
            var method = type.GetMethod("RequireCompatiblePrefab", BindingFlags.Public | BindingFlags.Static)
                .MakeGenericMethod(component == "PavilionFilterView" ? typeof(PavilionFilterView) : typeof(ExhibitCardView));
            var path = "Assets/IARA/Presentation/Prefabs/" + filename;
            var bytes = File.ReadAllBytes(path); var metadata = File.ReadAllBytes(path + ".meta");
            var guid = AssetDatabase.AssetPathToGUID(path);
            Assert.That(method.Invoke(null, new object[] { path }), Is.Not.Null);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(metadata, File.ReadAllBytes(path + ".meta"));
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
        }
        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        { if (UnityEngine.Application.isPlaying) { ExhibitSelection.Clear(); yield return new ExitPlayMode(); } }
    }
}
