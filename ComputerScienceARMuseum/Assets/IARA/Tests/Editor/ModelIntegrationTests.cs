using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Iara.Application;
using Iara.AR;
using Iara.Content;
using Iara.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Iara.Tests
{
    public sealed class ModelIntegrationTests
    {
        private static IEnumerable<object> FramesUntil(Func<bool> done)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!done() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(done(), Is.True, "Scene transition did not complete.");
        }
        [UnityTest]
        public IEnumerator RepeatedVisitsResetTransformsAndReleaseModelInputAndListeners()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/Bootstrap.unity"); yield return new EnterPlayMode();
            {
                foreach (var frame in FramesUntil(() => SceneNavigationCoordinator.Instance != null && SceneNavigationCoordinator.Instance.State == NavigationState.Museum)) yield return frame;
                var nav = SceneNavigationCoordinator.Instance;
                for (var visit = 0; visit < 3; visit++)
                {
                    Assert.That(nav.OpenAr("ENC-01"), Is.True);
                    foreach (var frame in FramesUntil(() => nav.State == NavigationState.ARExperience)) yield return frame;
                    var tracking = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
                    Assert.That(tracking.IsDiagnostic, Is.False); Assert.That(tracking.Visualization.activeSelf, Is.False);
                    Assert.That(tracking.UserTransform.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(Quaternion.Angle(tracking.UserTransform.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    tracking.ApplyObservation("visit", "marker_enigma", true, Pose.identity, Time.realtimeSinceStartupAsDouble);
                    tracking.Rotate(65); tracking.ScaleBy(1.7f);
                    Assert.That(tracking.UserTransform.localScale.x, Is.EqualTo(1.7f).Within(.001f));
                    var controls = UnityEngine.Object.FindFirstObjectByType<ModelControls>();
                    for (var i = 0; i < 3; i++) { controls.enabled = false; controls.enabled = true; }
                    var revision = tracking.InputRevision; controls.ResetButton.onClick.Invoke();
                    Assert.That(tracking.InputRevision, Is.EqualTo(revision + 1));
                    tracking.Rotate(85); tracking.ScaleBy(1.8f); // Leave transformed: next visit must reset without a Reset click.
                    Assert.That(UnityEngine.Object.FindObjectsByType<ModelGestureInput>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                    Assert.That(nav.OpenMuseum(), Is.True);
                    foreach (var frame in FramesUntil(() => nav.State == NavigationState.Museum)) yield return frame;
                    Assert.That(tracking == null, Is.True);
                    Assert.That(UnityEngine.Object.FindObjectsByType<ModelGestureInput>(FindObjectsSortMode.None), Is.Empty);
                    Assert.That(UnityEngine.Object.FindObjectsByType<ModelControls>(FindObjectsSortMode.None), Is.Empty);
                    Assert.That(UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None), Is.Empty);
                    Assert.That(UnityEngine.Object.FindObjectsByType<SceneNavigationCoordinator>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                    Assert.That(UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                    Assert.That(ExhibitSelection.ExhibitId, Is.Null.Or.Empty);
                }
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator NonidentityBaseSurvivesGesturesLossResetAndSelectionSwitch()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity"); yield return new EnterPlayMode();
            {
                yield return null;
                var original = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>(); original.enabled = false;
                var data = new SerializedObject(original);
                var registry = ScriptableObject.CreateInstance<ExhibitModelRegistry>();
                var existing = AssetDatabase.LoadAssetAtPath<ExhibitModelRegistry>("Assets/IARA/Content/Models/ExhibitModels.asset");
                Assert.That(existing.TryResolve("enigma", out var model), Is.True);
                var entry = new ExhibitModelRegistry.Entry { modelKey = "enigma", prefab = model.prefab, fidelityLabel = model.fidelityLabel,
                    basePosition = new Vector3(.03f, .01f, -.02f), baseEulerAngles = new Vector3(0, 30, 0), baseScale = .8f };
                registry.Configure(entry);
                var root = new GameObject("I7 nonidentity fixture"); root.SetActive(false);
                try
                {
                    var pose = new GameObject("Pose").transform; pose.SetParent(root.transform, false);
                    var baseline = new GameObject("Base").transform; baseline.SetParent(pose, false);
                    var user = new GameObject("User").transform; user.SetParent(baseline, false);
                    var tracking = root.AddComponent<ArTrackingController>();
                    tracking.Configure((TextAsset)data.FindProperty("catalogAsset").objectReferenceValue,
                        (ImageTrackingAssets)data.FindProperty("assets").objectReferenceValue,
                        original.GetComponent<UnityEngine.XR.ARFoundation.ARTrackedImageManager>(), pose, user);
                    tracking.ConfigureModels(registry, baseline, .25f, 3);
                    root.SetActive(true);
                    var catalog = MuseumCatalog.Parse(((TextAsset)data.FindProperty("catalogAsset").objectReferenceValue).text);
                    ExhibitSelection.Select(catalog, "ENC-01");
                    var now = Time.realtimeSinceStartupAsDouble; var trackedPose = new Pose(new Vector3(1,2,3), Quaternion.Euler(0,20,0));
                    tracking.ApplyObservation("a", "marker_enigma", true, trackedPose, now);
                    tracking.Rotate(45); tracking.ScaleBy(1.5f);
                    Assert.That(baseline.localPosition, Is.EqualTo(entry.basePosition)); Assert.That(baseline.localScale, Is.EqualTo(Vector3.one * .8f));
                    Assert.That(Quaternion.Angle(user.rotation, Quaternion.Euler(0,95,0)), Is.LessThan(.01f));
                    Assert.That(user.localScale, Is.EqualTo(Vector3.one * 1.5f));
                    tracking.ApplyObservation("a", "marker_enigma", false, Pose.identity, now); tracking.Advance(now + .2);
                    Assert.That(tracking.Visualization.activeSelf, Is.False);
                    tracking.ApplyObservation("a", "marker_enigma", true, trackedPose, now + .3);
                    Assert.That(user.localScale, Is.EqualTo(Vector3.one * 1.5f)); Assert.That(Quaternion.Angle(user.localRotation, Quaternion.Euler(0,45,0)), Is.LessThan(.01f));
                    tracking.ResetTransform(); Assert.That(user.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(Quaternion.Angle(baseline.localRotation, Quaternion.Euler(entry.baseEulerAngles)), Is.LessThan(.01f));
                    Assert.That(pose.position, Is.EqualTo(trackedPose.position));
                    tracking.Rotate(75); tracking.ScaleBy(2);
                    ExhibitSelection.Select(catalog, "PC-01"); yield return null;
                    Assert.That(tracking.IsDiagnostic, Is.True); Assert.That(tracking.Visualization.activeSelf, Is.False);
                    Assert.That(user.localScale, Is.EqualTo(Vector3.one)); Assert.That(Quaternion.Angle(user.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    Assert.That(baseline.localPosition, Is.EqualTo(Vector3.zero)); Assert.That(baseline.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(user.Cast<Transform>().Count(item => item.gameObject.activeSelf), Is.Zero);
                    tracking.ApplyObservation("wrong", "marker_enigma", true, trackedPose, now + 1);
                    Assert.That(tracking.Visualization.activeSelf, Is.False);
                    tracking.ApplyObservation("pc", "marker_apple_i", true, trackedPose, now + 1);
                    Assert.That(user.Cast<Transform>().Count(item => item.gameObject.activeSelf), Is.EqualTo(1));
                }
                finally { UnityEngine.Object.Destroy(root); UnityEngine.Object.Destroy(registry); }
                yield return null; LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        [UnityTest]
        public IEnumerator PortraitHudStaysInsideSafeAreaAtThreeResolutions()
        {
            EditorSceneManager.OpenScene("Assets/IARA/Scenes/ARExperience.unity"); yield return new EnterPlayMode();
            {
                yield return null;
                var controls = UnityEngine.Object.FindFirstObjectByType<ModelControls>(); var canvas = controls.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var safePanel = canvas.GetComponentInChildren<SafeAreaPanel>(); safePanel.enabled = false;
                var safe = (RectTransform)safePanel.transform;
                var notice = (RectTransform)controls.ModelLabel.transform.parent;
                var footer = (RectTransform)UnityEngine.Object.FindFirstObjectByType<NavigationPanel>().transform;
                var catalog = MuseumCatalog.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/IARA/Content/Resources/museum_catalog.json").text);
                foreach (var size in new[] { new Vector2(1440,3088), new Vector2(1080,2400), new Vector2(480,800) })
                    foreach (var inset in new[] { 0f, .035f })
                    {
                        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1080 * size.y / size.x);
                        safe.anchorMin = Vector2.one * inset; safe.anchorMax = Vector2.one * (1 - inset); safe.offsetMin = safe.offsetMax = Vector2.zero;
                        foreach (var id in new[] { "ENC-01", "PC-04" })
                        {
                            ExhibitSelection.Select(catalog, id); yield return null; Canvas.ForceUpdateCanvases();
                            AssertInside(safe, notice); AssertInside(safe, footer);
                            Assert.That(Bounds(safe, notice).yMin - Bounds(safe, footer).yMax, Is.GreaterThan(200), "Remaining gesture area: " + size);
                            foreach (var label in canvas.GetComponentsInChildren<TMP_Text>())
                            {
                                AssertInside(safe, label.rectTransform);
                                Assert.That(label.GetPreferredValues(label.text, label.rectTransform.rect.width, float.PositiveInfinity).y,
                                    Is.LessThanOrEqualTo(label.rectTransform.rect.height + 3), label.name + " at " + size);
                            }
                            foreach (var button in footer.GetComponentsInChildren<UnityEngine.UI.Button>())
                            {
                                Assert.That(((RectTransform)button.transform).rect.height, Is.EqualTo(132).Within(1));
                                Assert.That(((RectTransform)button.transform).rect.width, Is.GreaterThan(200));
                            }
                        }
                    }
                LogAssert.NoUnexpectedReceived();
            }
            yield return new ExitPlayMode();
        }
        private static Rect Bounds(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4]; child.GetWorldCorners(corners); var points = corners.Select(p => parent.InverseTransformPoint(p)).ToArray();
            return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
        }
        private static void AssertInside(RectTransform parent, RectTransform child)
        {
            var bounds = Bounds(parent, child);
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(parent.rect.xMin - 1)); Assert.That(bounds.xMax, Is.LessThanOrEqualTo(parent.rect.xMax + 1));
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(parent.rect.yMin - 1)); Assert.That(bounds.yMax, Is.LessThanOrEqualTo(parent.rect.yMax + 1));
        }
        [UnityTearDown]
        public IEnumerator Cleanup() { if (UnityEngine.Application.isPlaying) { ExhibitSelection.Clear(); yield return new ExitPlayMode(); } }
    }
}
