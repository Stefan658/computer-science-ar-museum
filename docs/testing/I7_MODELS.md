# I7 — Model foundation and interactions

Baseline: `15add99`. Unity `6000.3.27f1`, URP `17.3.0`, AR Foundation/ARCore `6.3.5`, Input System `1.20.1`. The owner explicitly allowed the I7 prompt-length exception. Work remains scoped to local model presentation and gesture controls.

## Implementation

- Content owns the ScriptableObject model registry and validation of renderable entries keyed by the unchanged JSON `modelKey`.
- Application owns finite/clamped user transform state, contact transition/ownership policy and a presentation-facing interaction contract.
- AR resolves the selected model, controls one active instance and applies base/user transforms independently of the tracked pose. The existing tracking policy, 200 ms debounce and stabilized lifecycle are reused.
- Presentation polls Touchscreen input, checks UI raycasts, offers Reset, labels approximation/fallback fidelity and prevents drag/multi-touch UI clicks. Runtime assembly references add only the already-installed Input System dependency to Presentation.
- Editor tooling creates original baked Enigma geometry and performs a targeted ARExperience composition update. Existing model outputs are preserved on repeat invocation; partial/conflicting outputs are rejected, not regenerated.

See [model design and provenance](../design/MODELS.md) and [complete file inventory](I7_FILES.md).

## Verification

Completion verification executed on 2026-12-04. Final Unity compilation and full regression completed with exit 0: **115 passed, 0 failed, 0 skipped**. Previous I5/I6 reports remain historical records; the table below records the actual I7 full run.

| Suite | Passed |
| --- | ---: |
| CatalogContentTests | 28 |
| CatalogParityTests | 9 |
| ImageTrackingTests | 17 |
| ModelFoundationTests | 25 |
| ModelIntegrationTests | 3 |
| MuseumUiTests | 4 |
| NavigationTests | 13 |
| StabilizationTests | 16 |

The final log contains no C# compiler errors/warnings, assertion failures or unexpected runtime exceptions. It retains Editor native-extension-not-found diagnostics and a UnityConnect configuration fallback; no runtime network dependency was added. An intermediate diagnostic launch also recorded a Unity Editor cloud-config timeout. These tooling messages are separate from application behavior. Git emits environment-specific global-ignore permission and LF/CRLF notices; non-scene diff whitespace checks pass. Existing Unity-generated scene whitespace was not reformatted.

Completion focused run: **28 passed, 0 failed, 0 skipped**, Unity exit 0 (`focused-restored.xml`). Includes 25 foundation cases and three integration cases. Full regression is run only after this focused pass.

Preservation checks cover 28 existing files: all model meshes/materials/prefab, registry, their metadata/folder metadata and ARExperience scene/metadata. SHA-256 values match the resume snapshot. Catalog source/bundle, markers, packages, Android settings, lifecycle worker and tracking debounce policy remain unchanged. The completion phase did not execute a builder, generate a historical model/mesh/material or change the serialized model hierarchy.

Final repository checks found no missing local Markdown targets, missing new asset/script metadata, new GUID collisions or omitted staging paths. [I7_FILES.md](I7_FILES.md) lists all 47 created and 12 modified files against `15add99`; none are deleted. This includes original pre-interruption assets, not newly regenerated content. The only new completion code file is `ModelIntegrationTests.cs` (plus its Unity metadata); the touchscreen correction is in the existing I7 test file. Documentation changes are separate from executed test evidence and do not imply additional test runs.

No state-changing Git command, explicit ADB command, Android build or physical-device connection was executed. Unity Android Editor tooling may perform its own USB scanning and ADB-server shutdown; those log entries do not establish device validation.

Draft and Content catalog validation each passed with 0 errors and 0 warnings; standalone PowerShell validator tests passed all 17 checks. They used process-scoped `powershell -NoProfile -ExecutionPolicy Bypass`; no persistent execution policy was changed.

| Coverage | Executed evidence |
| --- | --- |
| Registry/model loading | Case-sensitive Enigma key, seven explicit missing-model fallbacks, ten invalid-entry cases, baked geometry budget and serialized scene references |
| Touchscreen path | Virtual TouchState events through normal Player updates: 36-degree local-Y swipe, uniform pinch, 0.5/2 clamps, Reset pointer tap, drag cancellation and mixed UI/multi-touch rejection |
| Tracking/model state | Wrong-marker rejection, stable duplicate-marker ownership, one active instance, 199/200 ms loss boundary, reacquisition and transform persistence |
| Base transform | In-memory registry using the existing prefab, nonzero position/yaw and 0.8 scale; gestures/Reset do not overwrite the baseline or tracked pose; switching selection resets user state and uses fallback |
| Navigation cleanup | Three Museum → Enigma AR → Museum visits, each leaving a transformed model; fresh visit starts at identity; no surviving model renderers/input/controls; one navigation coordinator and EventSystem |
| Listeners | Repeated ModelControls disable/enable followed by one Reset produces exactly one revision increment |
| Portrait geometry | World-space Canvas equivalents for 1440×3088, 1080×2400 and 480×800, zero/3.5% simulated insets, Enigma/fallback notices, text containment, 132-unit buttons and at least 200 units of free gesture area |

These are component, event and layout assertions. They do not prove GPU rendering, physical camera tracking, measured device safe-area insets, real touch latency or Android resource behavior.

The original interrupted implementation completed headless configuration/import with exit 0 and generated the existing Enigma approximation/registry. Its focused suite passed 24/25 tests, exit 2. Those assets were not regenerated during completion. A SHA-256 snapshot of all existing model files/metadata, registry and ARExperience scene/metadata is retained in ignored `Library/I7/resume-preservation.json` for byte-preservation checks.

## Touchscreen diagnosis and minimal fix

The failing assertion was a virtual swipe with 0 degrees of rotation. Temporary diagnostics showed: the virtual device was enabled/current and pressed, controller manipulation was allowed, both points were outside UI, and revision/cancellation gates were clear. Yet the Player gesture state saw no contacts. The installed Input System `InputManager.defaultUpdateType` chooses Editor updates when Game View is unfocused; the old test's manual `InputSystem.Update()` consumed events into Editor state while `ModelGestureInput.Update` read Player state.

The fix is test-only: temporarily use `AllDeviceInputAlwaysGoesToGameView` and `IgnoreFocus`, queue real `TouchState` events, and allow normal Player updates to consume them. Both settings are restored in `finally`; the test removes its own virtual device. The test retains the original rotation assertion and additionally checks the expected 36-degree local-Y rotation, uniform pinch and both scale clamps, Reset through actual pointer input, drag cancellation and mixed UI/multi-touch rejection. No runtime gesture bypass, direct invocation of Update or weakened assertion is introduced.

One intermediate attempt swapped a cloned InputSettings object. Installed `InputManager.settings` destroys an earlier HideAndDontSave settings object on replacement, so restoring that destroyed object failed. The final fixture preserves the original object and restores its two properties in place. A subsequent intermediate compile found two leftover clone references; both were removed before rerunning. Temporary reflection diagnostics were also removed. Project/package settings files are preserved.

## Existing visual asset

The preserved approximation has five baked mesh/material groups, **3,204 triangles and 7,968 vertices**, with model-space bounds **0.2400 × 0.2342 × 0.3564 m**. This is an authored educational approximation, not an exact reconstruction or historical measurement. No new historical geometry, mesh or material is generated during completion. Seven missing models remain explicit fallbacks and [external-asset integration targets](../design/MODELS.md).

## Evidence paths

All execution artifacts below are ignored and are not staging candidates:

```text
unity-i7-configure.log
unity-i7-foundation.log
unity-i7-input-diagnosis.log
unity-i7-input-fixed.log
unity-i7-focused.log
unity-i7-focused-restored.log
unity-i7-tests.log
ComputerScienceARMuseum/Library/I7/foundation.xml
ComputerScienceARMuseum/Library/I7/input-diagnosis.xml
ComputerScienceARMuseum/Library/I7/input-fixed.xml
ComputerScienceARMuseum/Library/I7/focused-restored.xml
ComputerScienceARMuseum/Library/I7/tests.xml
ComputerScienceARMuseum/Library/I7/resume-preservation.json
ComputerScienceARMuseum/Library/I7/catalog-draft.log
ComputerScienceARMuseum/Library/I7/catalog-content.log
ComputerScienceARMuseum/Library/I7/validator-tests.log
```

## Manual/device checks remaining

- Inspect the approximation and fidelity wording in Unity GUI. The authored dimensions and stylized component arrangement are not historical measurements.
- Inspect AR HUD/model notice/Reset/Back at 1440×3088, 1080×2400 and smaller portrait sizes with cutout/safe-area insets.
- With touchscreen simulation, check swipe, pinch, Reset, UI dragging and fingers crossing onto HUD. Mouse-only Editor input does not establish touchscreen coverage.
- On a separately authorized Android task, verify real ARCore tracking, camera permissions, physical marker pose/orientation, tracking-loss timing, touch latency, pause/resume, native resource cleanup, memory/frame timing and offline use on S21.
- Final historical models, other exhibit models, demonstrations, hotspots and encryption mechanisms remain unavailable. A missing/invalid model explicitly uses the diagnostic fallback.
- Native availability operations may still delay safe return, and native cleanup failure still requires application restart as documented in I6. This task does not replace lifecycle ownership or add unsafe timeouts.
