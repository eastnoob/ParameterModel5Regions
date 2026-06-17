# Scene State Replay Compatibility

Date: 2026-06-17

## Problem

The scene sampler currently picks one passed internal VARIABLE state per furniture model during generation. This is fine for first-run dataset creation, but strict replay needs the same internal pass state for the same recorded row.

If a later StimuliGenerator replay restores only the angle sliders, the room angles can match while each furniture model may draw a different passed state. That breaks row-level reproducibility.

## Target Workflow

### First-run generation

- `SG Runner / Vars` controls the five angle sliders.
- `SceneSampler` may use the current random/pass sampling mode.
- `SG Runner / Record Data` must record:
  - `trial_protocol_json`
  - `object_assets_json`
  - `background_assets_json`
  - `protocol_status`
  - `protocol_notes`
  - `scene_state_json`

`scene_state_json` is the source of truth for replay. It stores each furniture placement, angle, chosen passed state label, dx/dy steps, rotation steps, final state JSON, attempts, and pass flag.

### Strict replay generation

Use StimuliGenerator's existing replay components:

- `SG Record Reader` reads a source `stimuli-generator.sqlite` row.
- `SG Replay Value` extracts the metric named `scene_state_json` from Record Reader's `Metric Names / Metric Values`.
- The extracted value feeds `sampler_recorded_scene_state_json`.
- `sampler_use_recorded_state` is set to `True`.
- `sampler_randomize_each_run` is set to `False`.

In this mode, `SceneSampler` must not resample internal pass states. It rebuilds the scene from the recorded JSON.

## Required Model Changes

1. Fix the fixed-five replay bug in `room/scene_sampler.cs`.
   - Current replay success check still assumes four results.
   - It must check against the current model count, normally five.

2. Add `scene_state_json` as a standalone capture node in the active GH file.
   - Wire `SceneSampler.scene_state_json` to a `String Param` named `scene_state_json`.
   - Also wire that node into `SG Runner / Record Data`.

3. Update `scripts/deploy_active_gh_scene_pipeline.cs`.
   - Future deployments should create and wire the same `scene_state_json` capture node.
   - Future SG Runner deployment should include `scene_state_json` in `Record Data`.

## Notes

This avoids changing StimuliGenerator itself in the first version. If later we want `SG Batch Replay` to perform strict replay without extra GH wiring, StimuliGenerator could expose the current source record metrics during batch replay, but that is a separate plugin feature.
