# Post-review stabilization

Baseline: `7240ed5`. This is a separate maintenance task before I6. Historical JSON, marker PNGs, scenes, existing prefabs/metadata, package versions, Android settings, application tracking policy and Museum interactions are preserved. No final models, gestures, demonstrations or navigation are added.

## Shared XR lifecycle

The scene-owned `ArProviderLifecycle` is now an adapter. It validates serialized dependencies after Awake, submits one request, releases it on disable, and accepts a fresh request when re-enabled. Application selection remains the startup prerequisite. The default Editor path still uses no camera/provider.

`ArLifecycleCoordinator` executes one provider operation sequence at a time. Requests carry monotonic revisions. A replacement cancels an older request's component activation; completion of an older operation cannot enable a replacement scene or overwrite its status. Repeated release is idempotent. Cancelled waiting requests are discarded rather than retained by the persistent owner.

`ArLifecycleRunner` is an AR-layer process service with no scene UI, camera or models. Its `DontDestroyOnLoad` worker drains operations already started, especially the shared AR Foundation availability enumerator. Only after completion does it deinitialize its owned loader and accept the next startup. The scene adapter never stops the shared worker coroutine. An external loader owner is rejected rather than silently borrowed or stopped.

Installed source verification: AR Foundation 6.3.5 `ARSession.CheckAvailability` sets static CheckingAvailability before yielding its promise; OnDisable/OnDestroy do not reset that pending state. Its `SubsystemLifecycleManager.OnDestroy` clears a component reference rather than destroying the loader-owned subsystem. XR Management requires completed initialization before deinitialization; the adapter checks that precondition and lets DeinitializeLoader perform its documented stop. No private package state or reflection is used by production lifecycle code.

## Content and asset safety

- Runtime `accessedOn` validation checks the exact date format without comparing source dates to device UTC. The authoring PowerShell validator retains the future-date check. Historical year-label rules are unchanged.
- Canonical exhibit/category/marker/model/demo/source IDs are case-sensitive across the validators. Source-note references remain local to each exhibit.
- The tracking controller checks every required serialized dependency and the exact registered image-library reference before creating a visual or becoming ready. Missing dependencies produce an unavailable status and prevent provider startup.
- Museum generation preflights both prefab outputs. Existing assets without the required root component are rejected. The portrait correction also rejects an incompatible ExhibitCard before loading/editing it. Guards perform no saves; bytes, metadata and GUIDs are asserted by tests.
- Negative catalog cases begin with valid complete data. Category membership no longer fails accidentally on collection counts. Duplicate-source fixtures do not simultaneously introduce unknown note references. Error assertions identify the intended validation branch.

## Verification

Executed on 2026-12-02. Intermediate Unity import/compilation: exit 0. First full suite: **71 passed, 0 failed**. A subsequent run passed 73 tests after adding compatible-prefab preservation checks. The final run, including cancelled waiting requests and the expanded dependency checks, passed **74 tests, 0 failed, 0 skipped**, with Unity exit 0. Earlier I3–I5 reports are not rewritten.

| Final check | Observed result |
| --- | --- |
| Unity import and C# compilation | Completed; no C# compiler errors or warnings in the final test log |
| Full Unity suite | 74 passed; includes retained Museum, Catalog and ImageTracking regressions |
| PowerShell Draft / Content | Each passed: 0 errors, 0 warnings |
| Standalone PowerShell regression suite | 17 checks passed |
| Cross-validator contract | Nine Unity cases run the real PowerShell validator as a child process; future dates intentionally differ between runtime and authoring |
| Preserved assets and settings | Read-only Git comparison confirms catalog copies, marker images, scenes, existing prefabs/metadata, AR assets, application tracking state, packages and project settings unchanged |
| Repository checks | Markdown/local references, new Unity metadata pairs, ignore coverage and diff whitespace checked |

The final log retains two IL postprocessor duplicate-hint-path warnings, native-extension diagnostics and Mono/debugger shutdown messages seen in earlier tasks. These tooling diagnostics are not claimed fixed; the test runner completed successfully. No unexpected runtime error was received by the simulated Play Mode tests. Read-only Git also emits the environment's global-ignore permission and LF/CRLF notices.

The standalone PowerShell suite passed **17 checks**. Draft and Content each passed with 0 errors and 0 warnings. LocalMachine AllSigned blocked unsigned scripts in the review environment; this authorized task uses `powershell -NoProfile -ExecutionPolicy Bypass` only for individual test processes and child validators. No persistent execution policy or registry setting is changed.

New automated evidence includes delayed initialization/availability/permission, shutdown while pending, latest-request wins, no stale callbacks, repeated startup/shutdown, cancelled waiting requests, nested operation errors, actual worker survival across scene unload with a fake provider, same-component disable/re-enable, eight missing/mismatched tracking dependencies, six missing lifecycle dependencies, library identity, incompatible/compatible prefab byte+metadata+GUID preservation, and nine validator/runtime contract cases. Dates far in the past/future verify source-date format independence without changing the system clock. Authoring still rejects future access dates intentionally.

Ignored evidence paths:

```text
unity-stabilization-compile.log
unity-stabilization-tests-initial.log
unity-stabilization-tests.log
ComputerScienceARMuseum/Library/Stabilization/tests-initial.xml
ComputerScienceARMuseum/Library/Stabilization/tests.xml
ComputerScienceARMuseum/Library/Stabilization/catalog-draft.log
ComputerScienceARMuseum/Library/Stabilization/catalog-content.log
ComputerScienceARMuseum/Library/Stabilization/validator-tests.log
ComputerScienceARMuseum/Library/Stabilization/Parity/
ComputerScienceARMuseum/Library/Stabilization/ValidatorFixtures/
```

Prefab tests create uniquely named assets belonging only to the tests, assert byte/GUID preservation, and remove those temporary fixtures in finally blocks. No existing project prefab is deleted. A Play Mode test loads existing scenes to exercise unload; this is test orchestration, not I6 navigation implementation.

## Limits and next verification

Simulated provider tests establish request ordering and cancellation behavior, not physical Android verification. ARCore initialization, camera permission UI, pose/event delivery, native failures, rendering, real debounce timing and offline Android use remain untested. No application build, physical device connection or explicit ADB command is run. Unity's Android import tooling may report its own device/ADB server lifecycle in the Editor log.

The native availability promise has no public safe cancellation/reset API in the installed package. If it never completes, the worker deliberately waits rather than abandoning shared state or deinitializing under it. Process termination can end the worker; no recovery after OS process death is claimed. Permission waits retain the existing bounded timeout. Future I6 must release requests when leaving AR and avoid independent XR owners.

No P3 per-frame allocation optimization is included. See [the complete change inventory](POST_REVIEW_FILES.md) for created/modified files and exact human staging paths. The human developer exclusively stages, commits and pushes.
