using System;
using System.Collections;
using System.Linq;
using Iara.Application;
using Iara.AR;
using Iara.Content;
using Iara.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Iara.Tests
{
    public sealed class ModelFoundationTests
    {
        private const string RegistryPath = "Assets/IARA/Content/Models/ExhibitModels.asset";
        private static MuseumCatalog Catalog() => MuseumCatalog.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/IARA/Content/Resources/museum_catalog.json").text);
        private static ExhibitModelRegistry Registry() => AssetDatabase.LoadAssetAtPath<ExhibitModelRegistry>(RegistryPath);
        private static GestureContact Contact(float x, float y = 0, int id = 1, bool ui = false) => new GestureContact(id, new Vector2(x, y), ui);
        [Test]
        public void OnlyEnigmaResolvesAndGeometryHasARecordedLightweightBudget()
        {
            var registry = Registry(); Assert.That(registry, Is.Not.Null);
            foreach (var exhibit in Catalog().exhibits)
                Assert.That(registry.TryResolve(exhibit.modelKey, out _), Is.EqualTo(exhibit.exhibitId == "ENC-01"), exhibit.exhibitId);
            Assert.That(registry.TryResolve("ENIGMA", out _), Is.False); Assert.That(registry.TryResolve(null, out _), Is.False);
            Assert.That(registry.TryResolve("enigma", out var entry), Is.True);
            StringAssert.Contains("not an exact reconstruction", entry.fidelityLabel);
            var filters = entry.prefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length, Is.EqualTo(5)); Assert.That(entry.prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(entry.prefab.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
            var triangles = filters.Sum(item => item.sharedMesh.triangles.Length / 3);
            Assert.That(triangles, Is.LessThan(5000)); Assert.That(filters.Sum(item => item.sharedMesh.vertexCount), Is.LessThan(12000));
            var bounds = filters[0].sharedMesh.bounds;
            foreach (var filter in filters.Skip(1)) bounds.Encapsulate(filter.sharedMesh.bounds);
            Assert.That(bounds.size.x, Is.EqualTo(0.24f).Within(0.001f)); Assert.That(bounds.size.y, Is.InRange(0.2f, 0.26f));
            Assert.That(bounds.size.z, Is.InRange(0.3f, 0.4f));
            Debug.Log("IARA_I7_MODEL_METRICS: triangles=" + triangles + "; vertices=" + filters.Sum(item => item.sharedMesh.vertexCount) + "; bounds(m)=" + bounds.size.ToString("F4"));
        }
        [TestCase("prefab")][TestCase("empty-mesh")][TestCase("duplicate")][TestCase("zero-scale")]
        [TestCase("nan-scale")][TestCase("position")][TestCase("rotation")][TestCase("label")]
        [TestCase("disabled-renderer")][TestCase("inactive")]
        public void InvalidRegistryEntriesResolveToNoModel(string condition)
        {
            var registry = ScriptableObject.CreateInstance<ExhibitModelRegistry>(); var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var entry = new ExhibitModelRegistry.Entry { modelKey = "test", prefab = model, fidelityLabel = "Test geometry" };
                registry.Configure(entry); Assert.That(registry.TryResolve("test", out _), Is.True, "Fixture must begin valid.");
                switch (condition)
                {
                    case "prefab": entry.prefab = null; break;
                    case "empty-mesh": model.GetComponent<MeshFilter>().sharedMesh = null; break;
                    case "duplicate": registry.Configure(entry, entry); break;
                    case "zero-scale": entry.baseScale = 0; break;
                    case "nan-scale": entry.baseScale = float.NaN; break;
                    case "position": entry.basePosition = new Vector3(float.PositiveInfinity, 0, 0); break;
                    case "rotation": entry.baseEulerAngles = new Vector3(0, float.NaN, 0); break;
                    case "label": entry.fidelityLabel = ""; break;
                    case "disabled-renderer": model.GetComponent<MeshRenderer>().enabled = false; break;
                    case "inactive": model.SetActive(false); break;
                }
                Assert.That(registry.TryResolve("test", out var result), Is.False); Assert.That(result, Is.Null);
            }
            finally { UnityEngine.Object.DestroyImmediate(model); UnityEngine.Object.DestroyImmediate(registry); }
        }
        [TestCase(0, 2)][TestCase(-1, 2)][TestCase(1.1f, 2)][TestCase(.5f, .9f)][TestCase(float.NaN, 2)][TestCase(.5f, float.PositiveInfinity)]
        public void InvalidScaleBoundsAreRejected(float min, float max) => Assert.Throws<ArgumentOutOfRangeException>(() => new ModelTransformState(min, max));
        [Test]
        public void RotationScaleClampsAndResetHaveFiniteUniformSemantics()
        {
            var state = new ModelTransformState(.25f, 3); state.Rotate(90); state.Rotate(-180);
            Assert.That(state.Yaw, Is.EqualTo(270)); state.ScaleBy(100); Assert.That(state.Scale, Is.EqualTo(3));
            state.ScaleBy(.0001f); Assert.That(state.Scale, Is.EqualTo(.25f));
            state.ScaleBy(float.NaN); state.ScaleBy(-2); state.Rotate(float.PositiveInfinity);
            Assert.That(state.Scale, Is.EqualTo(.25f)); Assert.That(state.Yaw, Is.EqualTo(270));
            state.Reset(); Assert.That(state.Scale, Is.EqualTo(1)); Assert.That(state.Yaw, Is.Zero);
        }
        [Test]
        public void SwipePinchAndContactTransitionsDoNotJump()
        {
            var gesture = new ModelGestureState();
            Assert.That(gesture.Process(1, Contact(100), default, 1000, true).Yaw, Is.Zero);
            Assert.That(gesture.Process(1, Contact(350, 800), default, 1000, true).Yaw, Is.EqualTo(45));
            Assert.That(gesture.Process(2, Contact(350), Contact(550, id:2), 1000, true).ScaleRatio, Is.EqualTo(1));
            var pinch = gesture.Process(2, Contact(250), Contact(650, id:2), 1000, true);
            Assert.That(pinch.Yaw, Is.Zero); Assert.That(pinch.ScaleRatio, Is.EqualTo(2));
            Assert.That(gesture.Process(1, Contact(650, id:2), default, 1000, true).Yaw, Is.Zero);
            Assert.That(gesture.Process(1, Contact(700, id:3), default, 1000, true).Yaw, Is.Zero);
        }
        [TestCase(true)][TestCase(false)]
        public void UiOwnershipBlocksUntilAllContactsRelease(bool beginsOnUi)
        {
            var gesture = new ModelGestureState(); gesture.Process(1, Contact(0, ui:beginsOnUi), default, 1000, true);
            gesture.Process(1, Contact(100, ui:true), default, 1000, true);
            Assert.That(gesture.Process(1, Contact(500), default, 1000, true).Yaw, Is.Zero);
            gesture.Process(0, default, default, 1000, true); gesture.Process(1, Contact(0), default, 1000, true);
            Assert.That(gesture.Process(1, Contact(500), default, 1000, true).Yaw, Is.EqualTo(90));
        }
        [Test]
        public void TrackingCancellationAndThreeFingerInputCannotResumeAMidSequenceGesture()
        {
            var gesture = new ModelGestureState(); gesture.Process(1, Contact(0), default, 1000, true);
            gesture.Process(1, Contact(100), default, 1000, false);
            Assert.That(gesture.Process(1, Contact(500), default, 1000, true).Yaw, Is.Zero);
            gesture.Process(0, default, default, 1000, true); gesture.Process(3, Contact(0), Contact(100, id:2), 1000, true);
            Assert.That(gesture.Process(2, Contact(0), Contact(500, id:2), 1000, true).ScaleRatio, Is.EqualTo(1));
        }
        [Test]
        public void SerializedSceneSeparatesPoseBaseAndUserAndReferencesTheRegistry()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity");
            var tracking = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
            Assert.That(tracking.ModelBase.parent, Is.SameAs(tracking.TrackedPose)); Assert.That(tracking.UserTransform.parent, Is.SameAs(tracking.ModelBase));
            Assert.That(new SerializedObject(tracking).FindProperty("modelRegistry").objectReferenceValue, Is.SameAs(Registry()));
            Assert.That(UnityEngine.Object.FindObjectsByType<ModelControls>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(UnityEngine.Object.FindObjectsByType<ModelGestureInput>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator SelectedModelFallbackLossAndResetWorkWithOneActiveInstance()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity"); yield return new EnterPlayMode();
            {
                yield return null; var controller = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
                var controls = UnityEngine.Object.FindFirstObjectByType<ModelControls>();
                foreach (var exhibit in Catalog().exhibits)
                {
                    ExhibitSelection.Select(Catalog(), exhibit.exhibitId); yield return null;
                    Assert.That(controller.IsDiagnostic, Is.EqualTo(exhibit.exhibitId != "ENC-01"));
                    StringAssert.Contains(exhibit.exhibitId == "ENC-01" ? "not an exact reconstruction" : "diagnostic fallback", controls.ModelLabel.text);
                    Assert.That(controller.UserTransform.localScale, Is.EqualTo(Vector3.one));
                    var now = Time.realtimeSinceStartupAsDouble;
                    controller.ApplyObservation("wrong", Catalog().exhibits.First(item => item.exhibitId != exhibit.exhibitId).markerId, true, Pose.identity, now);
                    Assert.That(controller.Visualization.activeSelf, Is.False); controller.RemoveObservation("wrong", now);
                    controller.ApplyObservation("selected", exhibit.markerId, true, new Pose(Vector3.one, Quaternion.Euler(0, 20, 0)), now);
                    controller.ApplyObservation("duplicate", exhibit.markerId, true, Pose.identity, now);
                    Assert.That(controller.State.ActiveTrackableId, Is.EqualTo("selected"));
                    Assert.That(controller.UserTransform.Cast<Transform>().Count(item => item.gameObject.activeSelf), Is.EqualTo(1));
                    controller.Rotate(45); controller.ScaleBy(1.5f);
                    var rotation = controller.UserTransform.localRotation; var scale = controller.UserTransform.localScale;
                    controller.ApplyObservation("selected", exhibit.markerId, false, Pose.identity, now);
                    controller.RemoveObservation("duplicate", now); controller.Advance(now + .199);
                    Assert.That(controller.Visualization.activeSelf, Is.True); controller.Advance(now + .2);
                    Assert.That(controller.Visualization.activeSelf, Is.False); Assert.That(controller.CanManipulate, Is.False);
                    controller.Rotate(80); controller.ScaleBy(2);
                    Assert.That(controller.UserTransform.localScale, Is.EqualTo(scale));
                    controller.ApplyObservation("selected", exhibit.markerId, true, new Pose(Vector3.zero, Quaternion.identity), now + .3);
                    Assert.That(Quaternion.Angle(rotation, controller.UserTransform.localRotation), Is.LessThan(.01f));
                    Assert.That(controller.UserTransform.localScale, Is.EqualTo(scale));
                    for (var i = 0; i < 3; i++) { controls.enabled = false; controls.enabled = true; }
                    var revision = controller.InputRevision; controls.ResetButton.onClick.Invoke();
                    Assert.That(controller.InputRevision, Is.EqualTo(revision + 1), "Exactly one Reset listener.");
                    Assert.That(controller.UserTransform.localScale, Is.EqualTo(Vector3.one)); Assert.That(Quaternion.Angle(controller.UserTransform.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    Assert.That(controller.TrackedPose.position, Is.EqualTo(Vector3.zero));
                    Assert.That(controls.ResetButton.GetComponents<UiGestureGuard>().Length, Is.EqualTo(1));
                    controller.RemoveObservation("selected", now + .4); controller.Advance(now + 1);
                }
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator TouchscreenInputRotatesPinchesAndCannotClickUiFromAGesture()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity"); yield return new EnterPlayMode();
            {
                yield return null; var controller = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
                var controls = UnityEngine.Object.FindFirstObjectByType<ModelControls>(); var input = UnityEngine.Object.FindFirstObjectByType<ModelGestureInput>();
                controls.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                ExhibitSelection.Select(Catalog(), "ENC-01"); controller.ApplyObservation("a", "marker_enigma", true, Pose.identity, Time.realtimeSinceStartupAsDouble);
                // EditMode tests execute from Editor updates, while gestures execute in Player Update.
                // Route this isolated virtual device to the Player even without a focused Game View.
                var originalSettings = InputSystem.settings;
                var originalRouting = originalSettings.editorInputBehaviorInPlayMode;
                var originalBackground = originalSettings.backgroundBehavior;
                originalSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                originalSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var device = InputSystem.AddDevice<Touchscreen>();
                try
                {
                    yield return null; yield return null; Canvas.ForceUpdateCanvases();
                    var free = new Vector2(Screen.width * .4f, Screen.height * .45f); var moved = new Vector2(Screen.width * .6f, free.y);
                    var rect = (RectTransform)controls.ResetButton.transform;
                    var reset = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                    Assert.That(input.OverUi(free), Is.False); Assert.That(input.OverUi(reset), Is.True);
                    Touch(device, 1, free, TouchPhase.Began); yield return null;
                    Touch(device, 1, moved, TouchPhase.Moved); yield return null;
                    Assert.That(Quaternion.Angle(controller.UserTransform.localRotation, Quaternion.identity), Is.GreaterThan(10));
                    Assert.That(Quaternion.Angle(controller.UserTransform.localRotation, Quaternion.Euler(0, 36, 0)), Is.LessThan(.1f));
                    var revision = controller.InputRevision;
                    Touch(device, 1, reset, TouchPhase.Moved); yield return null;
                    Touch(device, 1, reset, TouchPhase.Ended); yield return null;
                    Assert.That(controller.InputRevision, Is.EqualTo(revision), "Ending a model gesture over Reset must not click it.");
                    Touch(device, 2, reset, TouchPhase.Began); yield return null;
                    Touch(device, 2, reset, TouchPhase.Ended); yield return null;
                    Assert.That(controller.InputRevision, Is.EqualTo(revision + 1));
                    Assert.That(Quaternion.Angle(controller.UserTransform.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    revision = controller.InputRevision;
                    Touch(device, 7, reset, TouchPhase.Began); yield return null;
                    var dragged = reset + Vector2.right * 30;
                    Touch(device, 7, dragged, TouchPhase.Moved); yield return null;
                    Touch(device, 7, dragged, TouchPhase.Ended); yield return null;
                    Assert.That(controller.InputRevision, Is.EqualTo(revision), "Dragging within Reset must not click or rotate.");
                    Assert.That(Quaternion.Angle(controller.UserTransform.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    Touch(device, 3, free, TouchPhase.Began); Touch(device, 4, moved, TouchPhase.Began); yield return null;
                    Touch(device, 3, new Vector2(Screen.width * .3f, free.y), TouchPhase.Moved);
                    Touch(device, 4, new Vector2(Screen.width * .7f, free.y), TouchPhase.Moved); yield return null;
                    Assert.That(controller.UserTransform.localScale.x, Is.EqualTo(2).Within(.02f));
                    Assert.That(controller.UserTransform.localScale, Is.EqualTo(Vector3.one * controller.UserTransform.localScale.x));
                    Touch(device, 3, new Vector2(Screen.width * .1f, free.y), TouchPhase.Moved);
                    Touch(device, 4, new Vector2(Screen.width * .9f, free.y), TouchPhase.Moved); yield return null;
                    Assert.That(controller.UserTransform.localScale.x, Is.EqualTo(2).Within(.02f), "Upper clamp.");
                    Touch(device, 3, new Vector2(Screen.width * .49f, free.y), TouchPhase.Moved);
                    Touch(device, 4, new Vector2(Screen.width * .51f, free.y), TouchPhase.Moved); yield return null;
                    Assert.That(controller.UserTransform.localScale.x, Is.EqualTo(.5f).Within(.02f), "Lower clamp.");
                    Touch(device, 3, free, TouchPhase.Ended); Touch(device, 4, moved, TouchPhase.Ended); yield return null;
                    revision = controller.InputRevision;
                    Touch(device, 5, free, TouchPhase.Began); Touch(device, 6, reset, TouchPhase.Began); yield return null;
                    Touch(device, 6, reset, TouchPhase.Ended); Touch(device, 5, free, TouchPhase.Ended); yield return null;
                    Assert.That(controller.InputRevision, Is.EqualTo(revision), "A UI contact joining multi-touch must not click Reset.");
                    Assert.That(controller.UserTransform.localScale.x, Is.EqualTo(.5f).Within(.02f));
                }
                finally
                {
                    InputSystem.RemoveDevice(device);
                    originalSettings.editorInputBehaviorInPlayMode = originalRouting;
                    originalSettings.backgroundBehavior = originalBackground;
                }
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        private static void Touch(Touchscreen device, int id, Vector2 position, TouchPhase phase)
        { InputSystem.QueueStateEvent(device, new TouchState { touchId = id, position = position, phase = phase, pressure = phase == TouchPhase.Ended ? 0 : 1 }); }
        [UnityTearDown]
        public IEnumerator Cleanup() { if (UnityEngine.Application.isPlaying) { ExhibitSelection.Clear(); yield return new ExitPlayMode(); } }
    }
}
