using System;
using System.IO;
using Iara.Application;
using Iara.AR;
using Iara.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Iara.Editor
{
    // Adds only navigation composition. Never rebuilds Museum, tracking assets or XR objects.
    public static class NavigationSceneBuilder
    {
        public const string ContentPath = "Assets/IARA/AR/Assets/NavigationContent.asset";
        [MenuItem("IARA/Navigation/Configure I6 scenes")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            var source = AssetDatabase.LoadAssetAtPath<NavigationContent>(ContentPath);
            if (source == null)
            {
                if (File.Exists(ContentPath) || File.Exists(ContentPath + ".meta")) throw new InvalidOperationException("Existing incompatible navigation asset preserved.");
                source = ScriptableObject.CreateInstance<NavigationContent>();
                source.Configure(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/IARA/Content/Resources/museum_catalog.json"),
                    AssetDatabase.LoadAssetAtPath<ImageTrackingAssets>(ArFoundationBuilder.RegistryPath));
                source.LoadCatalog();
                AssetDatabase.CreateAsset(source, ContentPath);
            }
            var entry = EditorSceneManager.OpenScene("Assets/IARA/Scenes/Bootstrap.unity");
            if (UnityEngine.Object.FindFirstObjectByType<SceneNavigationCoordinator>() == null)
            {
                if (entry.GetRootGameObjects().Length != 0) throw new InvalidOperationException("Nonempty Bootstrap preserved; review composition manually.");
                new GameObject("Application Navigation").AddComponent<SceneNavigationCoordinator>().Configure(source);
                var safe = Canvas("Bootstrap Navigation");
                Panel(safe, true);
                EventSystem();
                if (!EditorSceneManager.SaveScene(entry)) throw new IOException("Could not save Bootstrap.");
            }
            var arScene = EditorSceneManager.OpenScene(ArFoundationBuilder.ScenePath);
            var bridge = UnityEngine.Object.FindFirstObjectByType<ArNavigationBridge>();
            if (bridge == null)
            {
                var tracking = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
                var lifecycle = UnityEngine.Object.FindFirstObjectByType<ArProviderLifecycle>();
                var hud = UnityEngine.Object.FindFirstObjectByType<ArStatusHud>();
                if (tracking == null || lifecycle == null || hud == null) throw new InvalidOperationException("I5 scene dependencies required.");
                if (GameObject.Find("AR Navigation") != null) throw new InvalidOperationException("Existing navigation object preserved.");
                new GameObject("AR Navigation").AddComponent<ArNavigationBridge>().Configure(tracking, lifecycle);
                if (hud.GetComponent<GraphicRaycaster>() == null) hud.gameObject.AddComponent<GraphicRaycaster>();
                Panel((RectTransform)hud.transform.Find("Safe Area"), false);
                EventSystem();
                if (!EditorSceneManager.SaveScene(arScene)) throw new IOException("Could not save AR navigation.");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("IARA_I6_SCENES_CONFIGURED: targeted navigation composition; XR configuration preserved.");
        }
        private static RectTransform Canvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2400); scaler.matchWidthOrHeight = 0;
            var safe = new GameObject("Safe Area", typeof(RectTransform), typeof(SafeAreaPanel));
            safe.transform.SetParent(go.transform, false);
            var rect = (RectTransform)safe.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            return rect;
        }
        private static void Panel(RectTransform safe, bool entry)
        {
            var go = new GameObject("Navigation Panel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(safe, false);
            go.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.08f, 0.96f);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(0.5f, 0); rect.sizeDelta = new Vector2(-64, entry ? 620 : 440);
            rect.anchoredPosition = new Vector2(0, entry ? 400 : 32);
            var status = Label("Navigation status", rect, new Vector2(24, 180), new Vector2(-24, -24));
            status.text = entry ? "Opening the offline museum..." : "AR diagnostics only / final models and demonstrations unavailable.";
            var buttonObject = new GameObject(entry ? "Retry Museum" : "Back to Museum", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(rect, false);
            var buttonRect = (RectTransform)buttonObject.transform;
            buttonRect.anchorMin = Vector2.zero; buttonRect.anchorMax = new Vector2(1, 0);
            buttonRect.pivot = new Vector2(0.5f, 0); buttonRect.sizeDelta = new Vector2(-48, 132);
            buttonRect.anchoredPosition = new Vector2(0, 24);
            buttonObject.GetComponent<Image>().color = new Color(0.1f, 0.35f, 0.31f);
            var button = buttonObject.GetComponent<Button>(); button.targetGraphic = buttonObject.GetComponent<Image>();
            var caption = Label("Label", buttonRect, new Vector2(20, 12), new Vector2(-20, -12));
            caption.text = entry ? "Retry opening Museum" : "Back to Museum"; caption.alignment = TextAlignmentOptions.Center;
            go.AddComponent<NavigationPanel>().Configure(status, button, entry);
        }
        private static TextMeshProUGUI Label(string name, RectTransform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = min; rect.offsetMax = max;
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (label.font == null) throw new InvalidOperationException("Existing TMP font required.");
            label.fontSize = 38; label.color = Color.white; label.raycastTarget = false;
            return label;
        }
        private static void EventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
