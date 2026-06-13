# New Agent Handoff

## Objective

Audit and prepare the first-stage refactor of `IsPictureEnough/versions/v4`
relation-analysis scripts into a downstream service-shaped boundary.

## Must Not Do

- Do not modify GH files.
- Do not rewrite algorithms.
- Do not bake geometry.
- Do not introduce IFC/BIM as computation core.

## Must Read

- `docs/superpowers/specs/2026-06-13-relation-analysis-plugin-boundary-design.md`
- `docs/superpowers/plans/2026-06-13-relation-analysis-refactor-agent-plan.md`
- `docs/relation-analysis-refactor/source-inventory.md`
- `docs/relation-analysis-refactor/component-contracts.md`
- `docs/relation-analysis-refactor/service-contracts.md`
- `docs/relation-analysis-refactor/extraction-seams.md`

## Expected Output

- Updated docs only.
- A clear recommendation for the first implementation phase.
- No algorithm changes.

## Current Repo Caveat

The repository may show untracked large Rhino files under `room/`. Do not add them.
