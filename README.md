# IARA — Computer Science AR Museum

IARA is a university master's project for an educational, offline-first Android museum of computer science history. The planned experience lets visitors browse exhibits, select one, scan its unique image marker, and explore a tracked 3D model. Target device: Samsung Galaxy S21. Project deadline: January 2027.

## Current status

The developer reports design phases P1–P7 as completed and approved, and repository audit #001 as approved. Task I2 initialized the Unity project in `ComputerScienceARMuseum/`; see the [setup record](docs/testing/I2_SETUP.md). Unity Editor `6000.3.27f1` and Android tooling are installed. I3 adds Museum catalog UI; see [I3 verification](docs/testing/I3_MUSEUM_UI.md). I5 adds diagnostic image tracking; see [I5 verification](docs/testing/I5_AR_FOUNDATION.md). I6 adds Bootstrap → Museum → ARExperience → Museum navigation and lifecycle coordination; see [I6 behavior and verification](docs/testing/I6_NAVIGATION.md). Start from Bootstrap for navigation. Direct Museum/ARExperience previews remain available without a navigation service. I7 adds a reusable local model registry, swipe/pinch/Reset and the existing educational Enigma approximation; see [I7 verification](docs/testing/I7_MODELS.md). Final historical models, hotspots and demonstrations remain unimplemented.

The catalog contains 3 pavilions, 8 exhibits, and 4 demonstration identifiers. Task I4 populates historical fields, dates with their meaning, contributors, source associations and editorial scope notes. Museum cards display these sections and source titles offline. See the [research ledger](content/sources/HISTORICAL_SOURCES.md), [schema contract](docs/architecture/CATALOG_SCHEMA.md), and [I4 verification](docs/testing/I4_CONTENT.md). Credits, hotspots, final models/markers and demonstrations remain unfinished; I5 supplies eight procedural diagnostic markers and a local reference library, not approved final signage. Keys do not establish that assets exist; model fidelity and media rights still require verification before release.

Post-review stabilization addresses shared XR lifecycle cancellation/reentry, offline source-date validation, canonical identifier parity, and prefab overwrite guards. See the [stabilization record](docs/testing/POST_REVIEW_STABILIZATION.md). Its lifecycle evidence uses a simulated provider and does not establish Android tracking acceptance or implement I6 navigation.

## Planned exhibits

Pavilions correspond to the catalog's `categories` collection.

| Pavilion | Exhibit ID | Exhibit | Planned demo key |
| --- | --- | --- | --- |
| Cryptography and cryptanalysis | ENC-01 | Enigma | `enigma_signal_path` |
| Cryptography and cryptanalysis | ENC-02 | Turing-Welchman Bombe | `bombe_drum_cycle` |
| Early Computing | EAR-01 | Colossus | `colossus_tape_flow` |
| Early Computing | EAR-02 | ENIAC | `eniac_calculation_flow` |
| Personal Computing | PC-01 | Apple I | None |
| Personal Computing | PC-02 | Apple II | None |
| Personal Computing | PC-03 | IBM PC 5150 | None |
| Personal Computing | PC-04 | Macintosh 128K | None |

## Planned technology and behavior

- Unity 6.3 LTS (`6000.3.27f1`), C#, URP, AR Foundation, Google ARCore XR Plugin; direct versions are recorded in the [Unity manifest](ComputerScienceARMuseum/Packages/manifest.json), with resolved dependencies in `packages-lock.json`.
- Android ARM64 with IL2CPP; SDK, NDK, and OpenJDK supplied through Unity Hub.
- JSON for historical metadata; ScriptableObjects for Unity asset references.
- Portrait UI with pavilion filters, expandable catalog entries, and an AR HUD.
- One main prefab and one unique image marker per exhibit; at most one active AR model.
- Swipe rotation, pinch zoom, reset, and preservation of user rotation/zoom through tracking loss. Initial tracking-loss debounce target: 200 ms, subject to device validation.
- No backend, cloud services, accounts, or online runtime dependencies. Development downloads and device provisioning are separate from offline app operation.

## Architecture

Four layers separate Presentation, Application, AR, and Content responsibilities. The three configured scenes are `Bootstrap`, `Museum`, and `ARExperience`. See [architecture](docs/architecture/ARCHITECTURE.md) and [acceptance criteria](docs/design/ACCEPTANCE_CRITERIA.md).

## Repository structure

| Path | Purpose and status |
| --- | --- |
| [AGENTS.md](AGENTS.md) | Persistent engineering-agent conventions |
| [.gitignore](.gitignore) | Generated artifacts and local environment exclusions |
| [content/catalog/museum_catalog.json](content/catalog/museum_catalog.json) | Historical metadata and local provenance, schema version 2 |
| [content/sources/HISTORICAL_SOURCES.md](content/sources/HISTORICAL_SOURCES.md) | Research ledger, editorial decisions and remaining limits |
| `assets-source/{markers,models,references}/` | Reserved source asset directories; currently empty |
| [scripts/Validate-Catalog.ps1](scripts/Validate-Catalog.ps1) | Draft/Content/Release validator, including bundled-byte checks |
| [scripts/Test-CatalogValidation.ps1](scripts/Test-CatalogValidation.ps1) | Valid-content and invalid-fixture checks |
| `ComputerScienceARMuseum/` | Unity project with catalog UI, Bootstrap navigation and diagnostic AR scene |
| `docs/architecture/` | Architecture documentation |
| `docs/design/` | Design and acceptance documentation |
| `docs/testing/` | Setup records, UI verification, file inventories, and remaining manual checks |

Empty directories are local scaffolding and are not retained by Git unless Unity folder metadata is present. Open `ComputerScienceARMuseum/` with Unity `6000.3.27f1`. `.venv/` is a local ignored environment, not an application dependency.

## Development workflow

1. Inspect existing files and [agent conventions](AGENTS.md); define one bounded task and its verification. Implementation prompts must contain fewer than 50 lines.
2. Keep changes within the approved task. Do not assume Unity or Android tooling is installed. Initialize Unity or install packages only when explicitly authorized.
3. Preserve stable catalog identifiers. Verify historical claims and asset rights before adding release content; record evidence rather than inventing facts or permissions.
4. Run relevant checks and report actual results and limitations. From the repository root, with PowerShell available:

   ```powershell
   powershell -NoProfile -File scripts/Validate-Catalog.ps1 -Mode Draft
   powershell -NoProfile -File scripts/Validate-Catalog.ps1 -Mode Content
   powershell -NoProfile -File scripts/Test-CatalogValidation.ps1
   ```

   Draft permits missing editorial fields as warnings; Content requires complete historical metadata and source associations. Release additionally requires asset credits, which are not yet populated. These checks do not prove asset availability, historical accuracy, media rights or runtime behavior. Follow the [schema workflow](docs/architecture/CATALOG_SCHEMA.md) when synchronizing the source and bundled JSON; preserve its existing `.meta` file.

5. Review changes using read-only Git inspection. Codex reports every created, modified, and deleted file, verification, outstanding issues, and exact paths recommended for staging. The human developer exclusively stages, commits, and pushes; Codex must never execute state-changing Git commands.

See the [I2 setup record](docs/testing/I2_SETUP.md) for headless verification instructions. Android builds and S21/ADB tests are postponed; no deployment or runtime AR test result is claimed here.
