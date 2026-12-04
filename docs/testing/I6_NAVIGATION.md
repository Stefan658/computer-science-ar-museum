# I6 — Navigation and lifecycle

Baseline: `e98a1e0` (post-review stabilization). Unity `6000.3.27f1`, URP `17.3.0`, AR Foundation/ARCore `6.3.5`. This task adds navigation, not historical models, gestures, hotspots or demonstrations.

## Resulting behavior

Start Play Mode from Bootstrap. Its serialized local composition asset supplies the existing catalog TextAsset and tracking registry. One persistent Application coordinator loads Museum, while Bootstrap UI unloads. The enabled build list already contains Bootstrap, Museum and ARExperience in that order; no Android settings or package changes are required.

Museum enables diagnostic AR entry only for canonical exhibit IDs with a registered local image and diagnostic prefab. Selection is stored before asynchronous scene loading. A transition disables Museum interactions and rejects duplicate entry requests. The AR scene registers readiness before the coordinator opens the existing lifecycle startup gate. Editor mode continues to simulate observations without starting native ARCore.

Back immediately disables tracking and visualization. The AR bridge calls the stabilized adapter's release/wait operation. Native operations already started, especially availability checks, must drain before resource teardown and Museum loading. Back during AR loading queues one return instead of cancelling a Unity load. Retryable bridge cleanup errors keep the scene available and startup gated off. The lifecycle request also exposes cleanup exceptions: a native teardown failure blocks unloading and asks for an application restart, rather than treating request completion as successful resource release. Startup failures with successful cleanup still allow a normal return.

Museum visit state contains pavilion ID, expanded IDs, stopped content offset, viewport size and normalized scroll position. Layout finishes before restoration. At the same viewport the content offset is restored; at a changed viewport normalized position is used and ScrollRect bounds apply. State lasts for the running application only.

Missing content, invalid selection/mapping, missing scenes, load failures and missing scene dependencies produce local guidance. AR scene initialization failures return to Museum with the explanation retained. Bootstrap offers Retry for entry errors. AR offers Back even if provider initialization fails. Opening Museum directly remains a UI preview with AR entry unavailable; opening ARExperience directly remains the I5 diagnostic workflow.

## Responsibilities and asset safety

| Area | Responsibility |
| --- | --- |
| Application | Navigation states, serialized transitions, selection handoff, visit snapshot and scene contracts |
| AR | Local composition asset, scene readiness bridge and release through the existing lifecycle worker |
| Presentation | Museum binding/restore, AR action callbacks and scene-owned navigation panels |
| Content | Existing JSON, validation and marker mappings, unchanged |
| Editor | Targeted Bootstrap/AR composition; preserves Museum, existing XR objects, libraries and prefab assets |

`NavigationSceneBuilder.Configure` creates navigation composition when absent. Existing nonempty/incompatible Bootstrap or asset outputs are rejected. Existing navigation composition is retained on repeat execution; editing it later requires reviewing serialized references. The builder is not a general scene repair/migration tool. It never regenerates the I3/I5 scenes or marker assets.

## Verification record

Executed on 2026-12-04. Final Unity import/compilation and full suite completed with exit 0: **87 passed, 0 failed, 0 skipped**. Previous I3–I5/stabilization reports remain historical evidence; the counts below are the actual I6 regression run.

| Suite/check | Final result |
| --- | --- |
| CatalogContentTests | 28 passed |
| CatalogParityTests | 9 passed |
| ImageTrackingTests | 17 passed |
| MuseumUiTests | 4 passed |
| NavigationTests | 13 passed |
| StabilizationTests | 16 passed |
| C# compiler diagnostics | No errors or warnings in final Unity log |
| Draft / Content catalog validation | Each: 0 errors, 0 warnings, exit 0 |
| Standalone PowerShell validator tests | 17 passed, exit 0 |
| Markdown links/fences | No missing local targets or unbalanced code fences in changed/new docs |
| Unity metadata | All 8 new assets/scripts have metadata; no new GUID collisions |
| Ignore coverage | I6 logs, Library results and Temp excluded |

Intermediate evidence: the first full run passed 77/83 tests; six new navigation tests failed. One early import also reported a new test referencing a nonexistent property; it was corrected to `ImageTrackingState.ExhibitId`. New test fixtures needed explicit Museum initialization. Remaining null-reference failures came from captured iterator locals allocated before `EnterPlayMode`: the installed Test Framework restores the iterator program counter after domain reload, not those captured objects. Allocating captured locals inside a block after entry fixed the harness. A focused run then passed all 11 navigation tests, exit 0. Additional asynchronous-load/prerequisite and native-cleanup error cases were added for the final full run; all 13 navigation cases and all 74 existing tests passed.

PowerShell Draft and Content each passed with 0 errors and 0 warnings; standalone validator tests passed all 17 checks. These ran with process-scoped `powershell -NoProfile -ExecutionPolicy Bypass`; no persistent execution policy was changed.

The navigation Play Mode test uses real scene loads and clicks the AR buttons for all eight IDs. It checks immediate selection handoff, rapid-tap rejection, pavilion/all expansion state, exact scroll offset within 1 canvas unit, and absence of surviving ARSession/tracking components after return. It counts one navigation coordinator, Museum screen and EventSystem. An additional round trip injects a saved viewport-size mismatch to exercise proportional restoration; this does not represent a measured device resize.

AR navigation geometry is tested in a world-space Canvas equivalent to width-scaled 1440×3088, 1080×2400 and 480×800 portrait layouts. Assertions cover text preferred height, safe-area containment and 132-unit Back button height. Existing Museum tests exercise filters, expanded historical text, safe-area geometry and fixed navigation. These are geometry/component-event checks, not rendered screenshots or physical touch tests.

Simulated navigation/provider cases cover missing content, duplicate coordinators, invalid/case-mismatched IDs, missing registry/scenes, thrown and asynchronous load failures, absent/unready AR endpoints, cleared selection during loading, queued Back, blocked cleanup, retryable bridge failure, pending availability through return and unavailable AR support. A simulated native shutdown exception verifies that Museum is not loaded after failed cleanup. No test initializes real Android XR hardware.

Ignored evidence:

```text
unity-i6-configure.log
unity-i6-tests-initial.log
unity-i6-navigation.log
unity-i6-navigation-scoped.log
unity-i6-tests.log
ComputerScienceARMuseum/Library/I6/tests-initial.xml
ComputerScienceARMuseum/Library/I6/navigation.xml
ComputerScienceARMuseum/Library/I6/navigation-scoped.xml
ComputerScienceARMuseum/Library/I6/tests.xml
ComputerScienceARMuseum/Library/I6/catalog-draft.log
ComputerScienceARMuseum/Library/I6/catalog-content.log
ComputerScienceARMuseum/Library/I6/validator-tests.log
```

The source and bundled JSON retain SHA-256 `3A121C962A1A64639E50DD4B7F79F90AD162FA7D724475D9C003A917A2B09D5B`. Existing catalog/scene asset GUIDs, marker images, image library/registry, diagnostic prefab, Museum scene/prefabs, tracking policy, packages and Android settings are preserved. ARExperience gains navigation objects and a GraphicRaycaster; existing XR object serialization is retained.

The final Unity log includes native-extension-not-found diagnostics for Android/WindowsStandalone during Editor reloads; no C# compiler diagnostics or unexpected Play Mode errors were reported. Read-only Git emits the environment's global-ignore permission and LF/CRLF notices. Its whitespace check flags Unity-generated empty `m_Name: ` fields in the two saved scenes; no scene formatting pass was performed. These serialization-format notices are separate from test failures.

No state-changing Git command, Android build, physical-device connection or explicit ADB command was executed by the agent. Unity's installed Android tooling logs its own USB scanning and ADB-server shutdown during Editor execution. Runtime ARCore, rendering and Android lifecycle remain unverified.

## Required manual/device checks

- In Editor GUI, launch Bootstrap and inspect entry, Museum errors, all eight diagnostic AR buttons and Back with pointer/touch simulation.
- Inspect the AR footer and status text at 1440×3088, 1080×2400 and smaller portrait sizes, including safe-area insets. Confirm readable text, fixed button height and no interference with tracking HUD.
- On an authorized future Android build/device task, validate ARCore prerequisites, camera permission denial, actual camera tracking, repeated native teardown/reentry, application pause/resume and fully offline operation. No hardware success is inferred from fake-provider tests.
- A native availability promise that never completes intentionally keeps cleanup waiting. There is no public safe cancellation/reset API in the installed AR Foundation source. The UI explains pending cleanup; this task does not add an unsafe timeout/deinitialization path.
- Scene readiness uses a 5-second unscaled guard after loading; confirm this budget on the target device. Native cleanup failure requires an application restart; Back cannot repair a failed native deinitialization. Process-death persistence and background/resume navigation are not validated here.
- Final models, demonstrations, gestures and hotspots remain unavailable. Marker quality and the 200 ms tracking-loss target still require physical measurement.

See [acceptance criteria](../design/ACCEPTANCE_CRITERIA.md), [architecture](../architecture/ARCHITECTURE.md) and [complete staging inventory](I6_FILES.md).
