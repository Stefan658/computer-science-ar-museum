using System;
using System.IO;
using System.Linq;
using Microsoft.Unity.VisualStudio.Editor;
using Unity.CodeEditor;
using UnityEditor;
using UnityEngine;

namespace Iara.Editor
{
    // Editor tooling only: no scene, asset, build or application-state changes.
    public static class VsCodeIntegrationSetup
    {
        [MenuItem("IARA/Tooling/Configure VS Code and regenerate projects")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before regenerating IDE projects.");
            var args = Environment.GetCommandLineArgs();
            var option = Array.IndexOf(args, "-iaraVsCodePath");
            var path = option >= 0 && option + 1 < args.Length ? args[option + 1]
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe");
            if (!File.Exists(path)) throw new FileNotFoundException("Specify the installed Code.exe with -iaraVsCodePath.", path);
            CodeEditor.SetExternalScriptEditor(path);
            var editor = CodeEditor.CurrentEditor;
            if (!(editor is VisualStudioEditor))
                throw new InvalidOperationException("The approved Visual Studio Editor package did not resolve VS Code.");
            // Same integration generator used by Preferences > External Tools > Regenerate project files.
            editor.SyncAll();
            var root = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            var solutions = Directory.GetFiles(root, "*.sln").Concat(Directory.GetFiles(root, "*.slnx")).ToArray();
            if (solutions.Length != 1) throw new InvalidOperationException("Expected exactly one Unity-generated solution.");
            foreach (var name in new[] { "Iara.Content", "Iara.Application", "Iara.AR", "Iara.Presentation", "Iara.Museum.Tests" })
                if (!File.Exists(Path.Combine(root, name + ".csproj")))
                    throw new InvalidOperationException("Missing Unity-generated project: " + name);
            Debug.Log("IARA_VSCODE_SYNC_OK: editor=" + CodeEditor.CurrentEditorInstallation
                + "; provider=" + editor.GetType().FullName + "; solution=" + solutions[0]
                + "; projects=" + Directory.GetFiles(root, "*.csproj").Length);
        }
    }
}
