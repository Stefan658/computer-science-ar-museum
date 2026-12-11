# Unity and VS Code integration

## Configuration

- Unity: `6000.3.27f1`.
- Approved editor package: `com.unity.ide.visualstudio@2.0.29`.
- Microsoft Unity extension: `VisualStudioToolsForUnity.vstuc@1.3.2` (stable).
- Existing C# `11.10.7`, C# Dev Kit `11.12.10`, and .NET Install Tool `3.2.0` retained.
- C# Dev Kit selected the existing .NET SDK `10.0.405`.
- No existing Unity package version was changed.

Open `ComputerScienceARMuseum/` as the VS Code workspace. Opening the parent
Git repository lets Dev Kit select the nested solution, but UnityCodeModel
receives the parent folder and exits with code 0. Direct startup comparison
confirmed that the backend remains active with the Unity project folder.

The external editor is the installed per-user `Code.exe`. The Editor utility
`IARA/Tooling/Configure VS Code and regenerate projects` sets that preference
and calls `CodeEditor.CurrentEditor.SyncAll()`. It has no runtime dependency.
Unity's equivalent GUI workflow is **Edit > Preferences > External Tools**:
select VS Code and use **Regenerate project files**.

The installed generator produces `ComputerScienceARMuseum.slnx`, rather than
legacy `.sln`, and seven projects. Do not hand-edit these generated files.
No additional integration package, extension, or SDK is needed for generation.

## Executed verification

- Unity package import: exit 0.
- Final headless Editor compilation and official project generation: exit 0;
  `IARA_VSCODE_SYNC_OK`, seven projects. An initial namespace-resolution error
  in the new utility was corrected to `UnityEngine.Application.dataPath`.
- `dotnet sln .../ComputerScienceARMuseum.slnx list`: seven projects.
- Generated project XML: zero missing compile, assembly, or project references.
- Dev Kit in the repository workspace: NuGet restore completed; all seven
  projects loaded and Roslyn reported ready.
- Go to Definition opened `MonoBehaviour` from UnityEngine.CoreModule and
  `ARTrackedImageManager` from AR Foundation. This verifies semantic resolution;
  it does not certify every completion or Unity-specific CodeLens feature.
- Catalog Draft validation: zero errors and zero warnings.
- SHA-256 comparison: 344 preexisting assets, project settings, catalog files,
  and developer model/archive files unchanged.
- No gameplay tests, Android builds, ADB, or device tests were run for this task.

## Remaining extension limitation

In the Unity-folder workspace, UnityCodeModel starts but initial `codeModel`
requests exceeded its internal timeout and triggered backend restarts:

```text
UnityCodeModel: Request 'codeModel' did not stop after cancellation; restarting the backend process.
UnityCodeModel: Sending notification failed.
```

The same window loaded seven Dev Kit project caches, but initially reported
`Workspace project factory not yet available` and cancelled background queries.
These are tooling errors, not Unity compiler errors. Reliable Unity-specific
CodeLens and a final green Doctor result must be checked after solution loading.
Subsequent C# logs showed project loading, but background queries still cancelled;
an attempted IARA Go to Definition returned `No definition found`. Therefore
cross-assembly IARA IntelliSense in this new window is not certified complete.
No extension downgrade, cache deletion, PATH change, or additional install was
used to conceal these errors.

## Follow-up timeout diagnosis (2026-12-11)

This follow-up inspected existing generated projects; it did not regenerate
projects, install/update packages, delete caches, or change application code.
The original results above describe the earlier setup attempt.

Confirmed observations in the `ComputerScienceARMuseum/` workspace:

- All seven distinct projects were loaded by Dev Kit. All five IARA asmdefs
  have generated projects; their IARA project references match the asmdefs.
- All 2,034 generated source/reference paths exist, with absolute and relative
  paths resolved separately. The solution contains the expected seven projects.
- Application references Content; AR and Presentation reference Application
  and Content; tests reference all four layers. AR Foundation is referenced as
  its compiled assembly rather than an extra generated package project.
- The initial Dev Kit reconciliation took 32,402 ms and finished `healthy`,
  with no build-failed or restore-blocked outcomes. Earlier background queries
  cancelled, and a Doctor runtime query exceeded its 5,000 ms limit.
- UnityCodeModel uses a 2,000 ms default request timeout and 250 ms cancellation
  grace period in the installed extension. Startup requests triggered restarts;
  the log had no further timeout entries during the later navigation checks.
- A source file was temporarily loaded through `Canonical.csproj` by
  `FileBasedProgramsProjectSystem`, with unresolved dependencies. This is a
  separate document context from the generated IARA project.
- Two overlapping VS Code windows each had one Roslyn server. No OmniSharp
  server was found. Multiple windows add duplicate work, but the inspection
  does not establish a conflict between their servers.
- C# Dev Kit 11.12.6 also exists on disk; activation logs identify 11.12.10 as
  active. A leftover installed directory is not proof of two active versions.

After loading completed, exact-position F12 checks succeeded:

- `SceneNavigationCoordinator.cs:23`, `MuseumCatalog` ->
  `Content/MuseumCatalog.cs:11`, active context `Iara.Content`.
- `ArTrackingController.cs:54`, `SceneNavigationCoordinator` ->
  `Application/SceneNavigationCoordinator.cs:10`, active context `Iara.Application`.

The previous negative F12 result was not a controlled symbol test: a later UI
inspection found the cursor at line 33 rather than on the intended type.
Do not treat that result alone as evidence of broken project references.

C# Doctor was opened and its **Recheck** button invoked. It reported seven
loaded projects, "Your workspace is ready for C# development", and **Done**
for Tooling, NuGet Restore, Project Configuration, and Runtime Requirements.
Selected SDK: 10.0.405. The optional .NET 11 recommendation was not acted on.

One reversible local configuration change was applied to the ignored file
`ComputerScienceARMuseum/.vscode/settings.json`:

```json
"dotnet.projects.enableFileBasedPrograms": false
```

This disables the standalone `dotnet run app.cs` experience in this Unity
workspace; it preserves Dev Kit and UnityCodeModel. Remove the key to revert.
The setting exists in the installed C# extension schema. It addresses the
observed fallback context, but successful F12 checks preceded this mitigation:
they do not prove that the setting fixes every startup timeout. No internal
timeout was patched.

A single window reload reproduced the startup limitation independently of
file-based programs. Dev Kit activation took 117,331 ms and logged:

```text
Windows dotnetup environment detection failed closed (detection-failed: Windows dotnetup environment detection timed out after 5000ms.).
```

It then selected SDK 10.0.405 and initialized the .NET server and language
server. UnityCodeModel again timed out at 19:08:40. The warning demonstrates
a remaining dotnetup detection problem, not a missing SDK; the available logs
do not explain the entire 117-second activation delay or the backend's internal
work. The workspace setting is therefore a targeted fallback-context mitigation,
not a verified cure for the startup problem. No packages or extensions were
disabled to hide that result.

After the reload, Dev Kit discovered seven projects and loaded all seven
caches in 7,990 ms (zero missing); reconciliation completed `healthy` at
19:10:07. F12 from `SceneNavigationCoordinator.cs:23` again opened
`MuseumCatalog.cs`. Doctor again reported seven loaded projects, workspace
ready, all four stages **Done**, and SDK 10.0.405. **Recheck** was invoked again.
No new `Canonical.csproj` fallback was observed in the inspected post-reload
C# log segment. This is one successful reload validation, not proof that
intermittent UnityCodeModel startup timeouts have been eliminated.

Follow-up file changes are limited to this report and the ignored local
`.vscode/settings.json` inside the Unity project. No files were created or
deleted by the follow-up. The 344-file preservation snapshot still matched.
The catalog validator and Unity compiler were not rerun in this configuration-
only follow-up; their results above belong to the initial setup task.

Manual usage: open the Unity folder, wait for Doctor's seven-project/ready
status before testing F12, and avoid using the parent-repository window for
Unity semantic checks. The parent window was preserved rather than closed.
If startup delays recur, use **Check health with C# Doctor > Recheck** and
retain the new activation log segment before considering any package changes.

Evidence: VS Code logs under
`%APPDATA%/Code/logs/20261211T161410/window4/exthost/`, specifically
`ms-dotnettools.csharp/C#.log`, `ms-dotnettools.csdevkit/C# Dev Kit.log`, and
`visualstudiotoolsforunity.vstuc/Unity.log`; live UI Automation inspected Doctor,
cursor positions, destination files, and active assembly contexts.

Similar canonical-project symptoms are reported in the
[C# extension issue tracker](https://github.com/dotnet/vscode-csharp/issues/10026).
That report does not establish the upstream root cause for this machine;
in particular, a cross-drive cache bug is not demonstrated here.

## File inventory

Changed tracked files:

- `ComputerScienceARMuseum/Packages/manifest.json`
- `ComputerScienceARMuseum/Packages/packages-lock.json`

New persistent tooling/documentation:

- `ComputerScienceARMuseum/Assets/IARA/Editor/VsCodeIntegrationSetup.cs`
- `ComputerScienceARMuseum/Assets/IARA/Editor/VsCodeIntegrationSetup.cs.meta`
- `docs/testing/UNITY_VSCODE_SETUP.md`

Automatically generated untracked file:

- `ComputerScienceARMuseum/.vsconfig` (Visual Studio workload suggestion;
  not required for VS Code, not recommended for staging for this task).

Generated local files excluded by existing ignore rules:

- `.vscode/settings.json` (repository workspace solution selection)
- `ComputerScienceARMuseum/.vscode/settings.json`
- `ComputerScienceARMuseum/.vscode/launch.json`
- `ComputerScienceARMuseum/.vscode/extensions.json`
- `ComputerScienceARMuseum/ComputerScienceARMuseum.slnx`
- `ComputerScienceARMuseum/Assembly-CSharp.csproj`
- `ComputerScienceARMuseum/Assembly-CSharp-Editor.csproj`
- `ComputerScienceARMuseum/Iara.Content.csproj`
- `ComputerScienceARMuseum/Iara.Application.csproj`
- `ComputerScienceARMuseum/Iara.AR.csproj`
- `ComputerScienceARMuseum/Iara.Presentation.csproj`
- `ComputerScienceARMuseum/Iara.Museum.Tests.csproj`

Unity and VS Code also updated their ignored/local caches and logs. A transient
generated `.sln` was replaced by `.slnx` by the official generator. No preexisting
repository file was deleted. External-editor preferences are local to the user.

## Official guidance

- [Microsoft Unity integration](https://code.visualstudio.com/docs/other/unity)
- [Microsoft Unity extension](https://marketplace.visualstudio.com/items?itemName=VisualStudioToolsForUnity.vstuc)
- [Unity 6.3 Visual Studio Editor package](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-ide-visualstudio)

The modern Microsoft integration uses Visual Studio Editor package 2.0.20 or
newer; the deprecated Visual Studio Code Editor Unity package was not installed.
