# Post-review file inventory

Baseline: `7240ed5`. Generated from read-only Git inspection. The human developer exclusively stages, commits and pushes. No existing files are deleted. Ignored test outputs and temporary fixtures are excluded.

## Created files (10)

- `ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleCoordinator.cs`
- `ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleCoordinator.cs.meta`
- `ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleRunner.cs`
- `ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleRunner.cs.meta`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogParityTests.cs`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogParityTests.cs.meta`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/StabilizationTests.cs`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/StabilizationTests.cs.meta`
- `docs/testing/POST_REVIEW_FILES.md`
- `docs/testing/POST_REVIEW_STABILIZATION.md`

## Modified files (13)

- `.gitignore`
- `ComputerScienceARMuseum/Assets/IARA/AR/ArProviderLifecycle.cs`
- `ComputerScienceARMuseum/Assets/IARA/AR/ArTrackingController.cs`
- `ComputerScienceARMuseum/Assets/IARA/Content/MuseumCatalog.cs`
- `ComputerScienceARMuseum/Assets/IARA/Editor/MuseumUiBuilder.cs`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogContentTests.cs`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/ImageTrackingTests.cs`
- `ComputerScienceARMuseum/Assets/IARA/Tests/Editor/MuseumUiTests.cs`
- `docs/architecture/ARCHITECTURE.md`
- `docs/architecture/CATALOG_SCHEMA.md`
- `README.md`
- `scripts/Test-CatalogValidation.ps1`
- `scripts/Validate-Catalog.ps1`

## Exact recommended human staging paths

Review and manually stage the following complete per-file list. Codex did not execute a staging command.

```text
.gitignore
ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleCoordinator.cs
ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleCoordinator.cs.meta
ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleRunner.cs
ComputerScienceARMuseum/Assets/IARA/AR/ArLifecycleRunner.cs.meta
ComputerScienceARMuseum/Assets/IARA/AR/ArProviderLifecycle.cs
ComputerScienceARMuseum/Assets/IARA/AR/ArTrackingController.cs
ComputerScienceARMuseum/Assets/IARA/Content/MuseumCatalog.cs
ComputerScienceARMuseum/Assets/IARA/Editor/MuseumUiBuilder.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogContentTests.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogParityTests.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/CatalogParityTests.cs.meta
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/ImageTrackingTests.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/MuseumUiTests.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/StabilizationTests.cs
ComputerScienceARMuseum/Assets/IARA/Tests/Editor/StabilizationTests.cs.meta
docs/architecture/ARCHITECTURE.md
docs/architecture/CATALOG_SCHEMA.md
docs/testing/POST_REVIEW_FILES.md
docs/testing/POST_REVIEW_STABILIZATION.md
README.md
scripts/Test-CatalogValidation.ps1
scripts/Validate-Catalog.ps1
```

Do not stage `Library/`, root `unity-stabilization-*.log`, parity/validator fixtures, compiler outputs or temporary prefab fixtures. Existing scene, asset and metadata GUIDs remain unchanged.
