using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Iara.AR;
using Iara.Content;
using Iara.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Iara.Editor
{
    public static class ExhibitModelBuilder
    {
        public const string Folder = "Assets/IARA/Content/Models";
        public const string EnigmaFolder = Folder + "/EnigmaApproximation";
        public const string RegistryPath = Folder + "/ExhibitModels.asset";
        public const string PrefabPath = EnigmaFolder + "/EnigmaApproximation.prefab";
        private static readonly string[] Groups = { "Wood", "Metal", "Keys", "Brass", "Lamps" };

        [MenuItem("IARA/Models/Configure I7 foundation")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            var outputs = Groups.SelectMany(name => new[] { EnigmaFolder + "/" + name + ".asset", EnigmaFolder + "/" + name + ".mat" })
                .Concat(new[] { PrefabPath, RegistryPath }).ToArray();
            // A repeat invocation is a no-op, not an overwrite or repair tool.
            if (outputs.Any(path => File.Exists(path) || File.Exists(path + ".meta")))
            {
                if (outputs.All(File.Exists) && AssetDatabase.LoadAssetAtPath<ExhibitModelRegistry>(RegistryPath) != null &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                { Debug.Log("IARA_I7_EXISTING_ASSETS_PRESERVED: inspect configuration manually; no overwrite."); return; }
                throw new InvalidOperationException("Existing/partial model assets preserved. Review before changing any output.");
            }
            var scene = EditorSceneManager.OpenScene(ArFoundationBuilder.ScenePath);
            var tracking = UnityEngine.Object.FindFirstObjectByType<ArTrackingController>();
            var hud = UnityEngine.Object.FindFirstObjectByType<ArStatusHud>();
            var navigation = UnityEngine.Object.FindFirstObjectByType<NavigationPanel>();
            if (tracking == null || hud == null || navigation == null) throw new InvalidOperationException("I6 scene composition required.");
            var serialized = new SerializedObject(tracking);
            var pose = (Transform)serialized.FindProperty("poseRoot").objectReferenceValue;
            var user = (Transform)serialized.FindProperty("userTransform").objectReferenceValue;
            if (pose == null || user == null || user.parent != pose || pose.Find("Model Base") != null ||
                hud.GetComponent<ModelGestureInput>() != null || hud.GetComponent<ModelControls>() != null)
                throw new InvalidOperationException("Existing model hierarchy/components preserved; manual review required.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/IARA/Content", "Models");
            if (!AssetDatabase.IsValidFolder(EnigmaFolder)) AssetDatabase.CreateFolder(Folder, "EnigmaApproximation");
            var prefab = BuildEnigma();
            var registry = ScriptableObject.CreateInstance<ExhibitModelRegistry>();
            registry.Configure(new ExhibitModelRegistry.Entry { modelKey = "enigma", prefab = prefab,
                fidelityLabel = "Educational approximation; not an exact reconstruction." });
            AssetDatabase.CreateAsset(registry, RegistryPath);
            var baseline = new GameObject("Model Base").transform; baseline.SetParent(pose, false); user.SetParent(baseline, false);
            tracking.ConfigureModels(registry, baseline);
            var safe = (RectTransform)hud.transform.Find("Safe Area");
            var notice = new GameObject("Model Fidelity", typeof(RectTransform), typeof(Image)); notice.transform.SetParent(safe, false);
            notice.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.08f, 0.94f);
            var noticeRect = (RectTransform)notice.transform;
            noticeRect.anchorMin = new Vector2(0, 1); noticeRect.anchorMax = Vector2.one; noticeRect.pivot = new Vector2(0.5f, 1);
            noticeRect.sizeDelta = new Vector2(-64, 280); noticeRect.anchoredPosition = new Vector2(0, -492);
            var text = Label("Fidelity and gestures", noticeRect);
            text.rectTransform.offsetMin = new Vector2(24, 16); text.rectTransform.offsetMax = new Vector2(-24, -16);
            text.text = "Educational approximation or diagnostic fallback / swipe, pinch and Reset.";
            var backRect = (RectTransform)navigation.MuseumButton.transform;
            backRect.anchorMin = Vector2.zero; backRect.anchorMax = new Vector2(0.5f, 0);
            backRect.sizeDelta = new Vector2(-36, 132); backRect.anchoredPosition = new Vector2(6, 24);
            var resetObject = new GameObject("Reset model", typeof(RectTransform), typeof(Image), typeof(Button));
            resetObject.transform.SetParent(navigation.transform, false);
            var resetRect = (RectTransform)resetObject.transform; resetRect.anchorMin = new Vector2(0.5f, 0); resetRect.anchorMax = new Vector2(1, 0);
            resetRect.pivot = new Vector2(0.5f, 0); resetRect.sizeDelta = new Vector2(-36, 132); resetRect.anchoredPosition = new Vector2(-6, 24);
            resetObject.GetComponent<Image>().color = new Color(0.1f, 0.35f, 0.31f);
            var reset = resetObject.GetComponent<Button>(); reset.targetGraphic = resetObject.GetComponent<Image>();
            var caption = Label("Label", resetRect); caption.text = "Reset model"; caption.alignment = TextAlignmentOptions.Center;
            caption.rectTransform.offsetMin = new Vector2(16, 12); caption.rectTransform.offsetMax = new Vector2(-16, -12);
            hud.gameObject.AddComponent<ModelControls>().Configure(tracking, reset, text);
            hud.gameObject.AddComponent<ModelGestureInput>().Configure(tracking);
            EditorUtility.SetDirty(tracking);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save model composition.");
            Debug.Log("IARA_I7_CONFIGURED: original procedural approximation, five mesh/material groups, no historical fidelity claim.");
        }
        private static TextMeshProUGUI Label(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>(); label.fontSize = 38; label.color = Color.white; label.raycastTarget = false;
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (label.font == null) throw new InvalidOperationException("Existing TMP font required.");
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one; return label;
        }
        private static GameObject BuildEnigma()
        {
            var meshes = Groups.Select(_ => new Geometry()).ToArray();
            // Deliberately stylized: dimensions/layout below are design choices, not historical measurements.
            meshes[0].Box(new Vector3(0, 0.028f, 0), new Vector3(0.24f, 0.056f, 0.28f));
            meshes[1].Box(new Vector3(0, 0.058f, 0), new Vector3(0.22f, 0.012f, 0.26f));
            meshes[0].Box(new Vector3(0, 0.132f, 0.16f), new Vector3(0.24f, 0.012f, 0.22f), Quaternion.Euler(-65, 0, 0));
            meshes[1].Box(new Vector3(0, 0.134f, 0.152f), new Vector3(0.215f, 0.008f, 0.195f), Quaternion.Euler(-65, 0, 0));
            for (var row = 0; row < 3; row++)
            {
                var count = row == 1 ? 8 : 9;
                for (var col = 0; col < count; col++)
                {
                    var x = (col - (count - 1) / 2f) * 0.022f;
                    meshes[2].Cylinder(new Vector3(x, 0.073f, -0.105f + row * 0.024f), 0.008f, 0.012f);
                    meshes[4].Cylinder(new Vector3(x, 0.069f, -0.012f + row * 0.018f), 0.006f, 0.006f);
                }
            }
            for (var i = 0; i < 3; i++)
            {
                meshes[3].Cylinder(new Vector3((i - 1) * 0.05f, 0.08f, 0.094f), 0.021f, 0.012f, Quaternion.Euler(0, 0, 90));
                meshes[2].Box(new Vector3((i - 1) * 0.05f, 0.106f, 0.087f), new Vector3(0.014f, 0.004f, 0.02f));
            }
            for (var i = 0; i < 10; i++)
                meshes[3].Cylinder(new Vector3((i - 4.5f) * 0.019f, 0.032f, -0.142f), 0.004f, 0.005f, Quaternion.Euler(90, 0, 0));
            var colors = new[] { new Color(0.38f, 0.19f, 0.075f), new Color(0.11f, 0.14f, 0.15f),
                new Color(0.9f, 0.84f, 0.65f), new Color(0.7f, 0.47f, 0.13f), new Color(0.36f, 0.75f, 0.65f) };
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) throw new InvalidOperationException("Installed URP Unlit shader required.");
            var root = new GameObject("Enigma - educational approximation (not exact)");
            try
            {
                for (var i = 0; i < Groups.Length; i++)
                {
                    var mesh = meshes[i].Bake(Groups[i]); AssetDatabase.CreateAsset(mesh, EnigmaFolder + "/" + Groups[i] + ".asset");
                    var material = new Material(shader) { name = Groups[i] }; material.SetColor("_BaseColor", colors[i]);
                    AssetDatabase.CreateAsset(material, EnigmaFolder + "/" + Groups[i] + ".mat");
                    var group = new GameObject(Groups[i], typeof(MeshFilter), typeof(MeshRenderer)); group.transform.SetParent(root.transform, false);
                    group.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = group.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                }
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        private sealed class Geometry
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();
            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Matrix4x4 matrix)
            {
                var n = vertices.Count;
                vertices.Add(matrix.MultiplyPoint3x4(a)); vertices.Add(matrix.MultiplyPoint3x4(b)); vertices.Add(matrix.MultiplyPoint3x4(c)); vertices.Add(matrix.MultiplyPoint3x4(d));
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            public void Box(Vector3 center, Vector3 size, Quaternion rotation = default)
            {
                if (rotation == default) rotation = Quaternion.identity;
                var m = Matrix4x4.TRS(center, rotation, size);
                Quad(new Vector3(-.5f,-.5f,-.5f),new Vector3(-.5f,.5f,-.5f),new Vector3(.5f,.5f,-.5f),new Vector3(.5f,-.5f,-.5f),m);
                Quad(new Vector3(.5f,-.5f,.5f),new Vector3(.5f,.5f,.5f),new Vector3(-.5f,.5f,.5f),new Vector3(-.5f,-.5f,.5f),m);
                Quad(new Vector3(-.5f,-.5f,.5f),new Vector3(-.5f,.5f,.5f),new Vector3(-.5f,.5f,-.5f),new Vector3(-.5f,-.5f,-.5f),m);
                Quad(new Vector3(.5f,-.5f,-.5f),new Vector3(.5f,.5f,-.5f),new Vector3(.5f,.5f,.5f),new Vector3(.5f,-.5f,.5f),m);
                Quad(new Vector3(-.5f,.5f,-.5f),new Vector3(-.5f,.5f,.5f),new Vector3(.5f,.5f,.5f),new Vector3(.5f,.5f,-.5f),m);
                Quad(new Vector3(-.5f,-.5f,.5f),new Vector3(-.5f,-.5f,-.5f),new Vector3(.5f,-.5f,-.5f),new Vector3(.5f,-.5f,.5f),m);
            }
            public void Cylinder(Vector3 center, float radius, float height, Quaternion rotation = default)
            {
                if (rotation == default) rotation = Quaternion.identity;
                var m = Matrix4x4.TRS(center, rotation, new Vector3(radius, height, radius));
                for (var i = 0; i < 12; i++)
                {
                    var a = i * Mathf.PI / 6; var b = (i + 1) * Mathf.PI / 6;
                    var p = new Vector3(Mathf.Cos(a), -.5f, Mathf.Sin(a)); var q = new Vector3(Mathf.Cos(b), -.5f, Mathf.Sin(b));
                    Quad(p, p + Vector3.up, q + Vector3.up, q, m);
                    var n = vertices.Count;
                    vertices.Add(m.MultiplyPoint3x4(new Vector3(0,.5f,0))); vertices.Add(m.MultiplyPoint3x4(p + Vector3.up)); vertices.Add(m.MultiplyPoint3x4(q + Vector3.up));
                    triangles.AddRange(new[] { n, n + 2, n + 1 }); n = vertices.Count;
                    vertices.Add(m.MultiplyPoint3x4(new Vector3(0,-.5f,0))); vertices.Add(m.MultiplyPoint3x4(p)); vertices.Add(m.MultiplyPoint3x4(q));
                    triangles.AddRange(new[] { n, n + 1, n + 2 });
                }
            }
            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = "Original Enigma approximation / " + name };
                mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }
    }
}
