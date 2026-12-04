# Architecture

This document describes the approved direction and implemented foundations. I2 adds Unity scaffolding/configuration; I3 implements Museum UI; I4 populates historical content; I5 adds image tracking; I6 implements navigation/lifecycle handoff. I7 adds a reusable model registry and gesture controls with an existing educational Enigma approximation; [I7 evidence](../testing/I7_MODELS.md) separates simulation from device acceptance. Final historical models, hotspots and demonstrations remain planned. See [project status](../../README.md) and [acceptance criteria](../design/ACCEPTANCE_CRITERIA.md).

## Four layers

| Layer | Planned responsibility | Boundary |
| --- | --- | --- |
| Presentation | Portrait catalog, pavilion filters, expandable entries, AR HUD, information panels, gesture input | Sends user intent to Application; displays state without owning AR tracking or parsing metadata |
| Application | Catalog queries, selected exhibit, scene flow, interaction coordination, single active exhibit policy | Coordinates Content access and AR capabilities through explicit contracts; avoids direct dependence on UI widgets or ARCore provider details |
| AR | AR Foundation/ARCore integration, image tracking, model placement/visibility, gesture transform application | Reports tracking state to Application; resolves the selected exhibit's marker and applies transforms without owning historical text |
| Content | JSON data, loading/validation, ScriptableObject asset registry, packaged models and markers | Supplies metadata and local asset mappings; does not navigate scenes or manage tracking |

Presentation calls Application. Application consumes Content and coordinates AR through contracts. AR may use Content asset mappings but does not control catalog navigation. Unity composition wires these boundaries; exact classes, assembly layout, and loader choices remain implementation decisions.

I3 implements the first three non-AR boundaries through `Iara.Presentation`, `Iara.Application`, and `Iara.Content` assemblies. `MuseumScreen` binds serialized uGUI/TMP references, `MuseumState` owns category/expansion state without UI dependencies, and `MuseumCatalog` parses the existing TextAsset. I4 extends Content validation and Presentation binding for historical sections and locally stored source titles; Application state and AR remain unchanged. UI prefab references are serialized on the scene component. I5 adds the shared tracking registry described below; I7 adds the model-key registry described below; final historical assets remain planned.

## Scenes

I5 adds `Iara.AR` without introducing provider references into Application, Content or the existing Presentation assembly. `MarkerMap` derives IDs from JSON; `ExhibitSelection` provides explicit application selection; `ImageTrackingState` owns single-trackable/debounce policy. AR adapts `trackablesChanged` events and keeps tracked pose separate from the preserved user transform. Presentation consumes an application-level status interface. `ImageTrackingAssets` stores the reference-image library and one shared diagnostic prefab; it is not the future per-exhibit historical-model registry. See [marker dimensions and printing](../design/MARKERS.md).

| Scene | Responsibility |
| --- | --- |
| `Bootstrap` | Initialize local content and application services, validate required mappings, then open Museum; show a usable error if required content cannot load |
| `Museum` | Browse/filter the catalog, expand entries, select an exhibit, and request ARExperience |
| `ARExperience` | Own the AR session, camera, image tracking, selected model, gestures, educational interactions, and AR HUD; release scene-owned resources when leaving |

Implemented I6 flow: Bootstrap → Museum → ARExperience → Museum, using single-scene asynchronous loading. `SceneNavigationCoordinator` is one persistent Application root, with explicit loading, ready, releasing and error states. It caches the local catalog once and transfers only selected identity and Museum visit state. Duplicate coordinators reject themselves. No UI, XR Origin, session or camera is made persistent.

Application defines `INavigationContent`, `IMuseumScene`, `IArScene` and scene-loading contracts. The AR-layer `NavigationContent` composition asset supplies the existing TextAsset and tracking registry without introducing AR package references into Application or Presentation. Museum uses the coordinator's parsed catalog; direct-scene preview loads its existing serialized TextAsset instead. Only canonical IDs with a registered local image and diagnostic prefab enable AR entry.

`MuseumScreen` captures pavilion, expanded IDs, stopped scroll offset, viewport size and normalized scroll position. A replacement screen restores state after layout settles. An unchanged viewport restores the exact content offset; a changed viewport uses normalized position and ScrollRect bounds. Persistence lasts for the running application, not across process termination.

`ArNavigationBridge` registers scene readiness and releases tracking through the stabilized lifecycle adapter. Native startup is gated until ARExperience and its selected exhibit are ready. Back disables tracking immediately, then waits for the current lifecycle request to complete cleanup before loading Museum. A Back request during loading is queued once; scene loads and shared availability promises are deliberately not cancelled. A never-completing native availability promise can therefore delay return; the UI explains cleanup is pending. See [stabilization](../testing/POST_REVIEW_STABILIZATION.md).

## Content ownership

- JSON owns stable `exhibitId`, `categoryId`, `markerId`, `modelKey`, optional `demoKey`, editorial text, dates and their meaning, creators, sources, credits, fidelity labels, hotspots, and initial scale/orientation metadata. The current schema is [version 2](CATALOG_SCHEMA.md), with per-field source associations and explicit editorial scope notes.
- Pavilions map to JSON categories: `cryptography`, `early-computing`, and `personal-computing`.
- The I7 model registry maps stable model keys to Unity prefabs, fidelity labels and base transforms. It currently registers only the Enigma approximation; other keys use diagnostic fallback. Final model assets and demonstration bindings remain planned. The I5 tracking registry holds the image library and shared diagnostic prefab; rendering/XR configuration assets serve a separate purpose.
- JSON keys alone are not Unity asset references. All eight entries must resolve locally; unknown or missing mappings must produce a controlled error rather than display the wrong model.
- Initial metadata scale/orientation establishes a model baseline. User zoom/rotation is separate session state; resetting restores that baseline.
- Packaging must include JSON, models, images, educational resources, and attribution. Task I2 places a byte-identical JSON TextAsset copy under `Assets/IARA/Content/Resources/`; I3 reads this asset through a serialized scene reference. Synchronization with the repository source is manual, with I4 hash validation and a Unity GUID/byte regression test. I4 bundles citation metadata without fetching URLs. Packaging of other exhibit assets remains to be designed and must work on Android without network access.

## Tracking and interaction

Post-review stabilization separates the AR scene adapter from process-wide XR operations. `ArProviderLifecycle` submits a revocable request; `ArLifecycleCoordinator` serializes startup/shutdown and ignores stale completions. A small AR-layer `ArLifecycleRunner` survives scene unload to finish an already-started `ARSession.CheckAvailability` before deinitializing the provider. The worker carries no camera, tracked model or historical content. Scene components disable immediately when their request is released. Re-enabling the same adapter submits a fresh request. I6 reuses this worker and adds a navigation readiness gate plus a release-completion wait. See [stabilization evidence](../testing/POST_REVIEW_STABILIZATION.md).

Only the selected exhibit's marker may activate its model. At most one AR exhibit model is active, including when multiple markers are visible. A tracked pose drives a model root; user rotation and zoom are applied separately so pose updates do not erase them.

I7 Content `ExhibitModelRegistry` resolves the unchanged `modelKey` to a prefab, fidelity label and base transform. AR `ExhibitModelPresenter` chooses one model or an explicit diagnostic fallback; seven exhibits remain future external-asset integration targets. The hierarchy is tracked pose → model base → user transform → prefab. Application `ModelTransformState` and `ModelGestureState` own bounded transform/contact policy; Presentation `ModelGestureInput` polls the installed Input System and raycasts UI. `ModelControls` binds Reset/fidelity text, while `UiGestureGuard` cancels drag and multi-touch button clicks. No AR/provider reference is added to Presentation. See [model contract and provenance](../design/MODELS.md).

Tracking loss starts a debounce timer with an initial 200 ms target. Reacquisition before expiry cancels the pending hide. Sustained loss hides the model and updates HUD guidance without discarding user rotation/zoom. Reacquiring the same marker restores the model at its tracked pose with those user transforms preserved. Timing must be measured on S21 before finalizing the threshold.

Swipe rotates, pinch zooms within configurable I7 user-scale bounds (default 0.5–2), and reset restores the selected model's default transform. UI touches must not also manipulate the model. Hotspots and four planned demonstrations are driven by the selected exhibit; their educational scripts require source verification.

## Offline and platform constraints

- No backend, accounts, cloud services, remote asset loading, or online runtime dependencies.
- Source URLs are provenance records, not resources required to render an exhibit.
- Android target: ARM64, IL2CPP, portrait, Samsung Galaxy S21; Unity Hub supplies SDK/NDK/OpenJDK after tooling is confirmed.
- AR platform prerequisites must be provisioned before offline acceptance testing. Missing camera permission or unavailable AR support must yield clear guidance and a route back to the catalog.
- Package versions, Android API levels, performance budgets, and gesture bounds remain to be confirmed and documented during implementation. No build or device-test success is implied.
