# DoomsdayTrainURP AI Maintenance Notes

Last updated: 2026-04-19

## Project Boundary

- Main Unity project: `DoomsdayTrainURP`
- Main maintained scene: `Assets/Scenes/TestSampleScene.unity`
- Do not treat `Assets/Scenes/SampleScene.unity` as the primary gameplay scene unless the user explicitly asks.
- Third-party and asset-pack folders should be treated as vendor content by default:
  - `Assets/Demigiant`
  - `Assets/Polygon Arsenal`
  - `Assets/PolygonApocalypse`
  - `Assets/Akishaqs`
  - `Assets/TextMesh Pro`

## Low-risk Refactor Rules

- Prefer explicit scene or prefab references over runtime guessing.
- Use `DoomsdayTrainSceneReferences.Active` for core scene objects before adding new `FindObjectOfType`, `FindObjectsOfType`, or `GameObject.Find` calls.
- Use `GameInputRouter` for keyboard hotkeys and debug toggles instead of reading `Input.GetKeyDown` from feature scripts.
- Keep existing authored cameras, anchors, UI nodes, materials, and audio settings intact.
- Do not rebuild UI prefab structure at runtime just to make a script convenient.
- Do not add asmdefs, move large folders, or batch-add namespaces until third-party references are isolated and compile-tested.

## Scene Reference Policy

`DoomsdayTrainSceneReferences` is the single low-risk registry for the current main scene. New systems should receive explicit references from the scene, prefab, or this registry. If a required reference is missing, log a clear warning or error and keep the feature safely disabled.

When adding future references:

- Add the serialized field and read-only property to `DoomsdayTrainSceneReferences`.
- Bind it in `TestSampleScene.unity`.
- Prefer using the property in runtime scripts rather than searching by object name.

## Input Policy

Keyboard shortcuts are centralized in `GameInputRouter`:

- F1-F4: Kira debug state switching.
- F5: conversation debug toggle.
- BackQuote: encounter debug window toggle.
- Escape/Backspace: map panel close.

Mouse drag, click, and raycast selection currently remain in `TrainCameraInput` because that script owns pointer interaction.

## Current Refactor Order

1. Keep project boundaries and AI maintenance rules documented.
2. Replace core runtime dynamic lookups with explicit scene references.
3. Route keyboard/debug input through `GameInputRouter`.
4. Split `TrainController` and camera modes.
5. Split UI panel presentation and transitions.
6. Split conversation/character behavior.
7. Split observation audio into registration, mixing, and platform fallback.
8. Data-drive combat VFX/SFX and object pooling.

## Current Dirty-worktree Warning

At the time this note was created, the repository already had unrelated volume-light changes around `TVFlickerVolumetricLight`, `TVSoftVolumetricLight`, VFX prefab/material/shader files. Avoid touching or reverting those unless the user explicitly asks.
