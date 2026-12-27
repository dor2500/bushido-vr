# Bushido VR: shared contract

Unity 6000.3.29f1, URP, C# 9, one codebase for Quest 3 (standalone APK, OpenXR) and Windows (EXE: PC VR, or mouse without a headset).

**Game:** you are a samurai whose cutting is examined: technique (edge alignment, accuracy), speed and style. Pick a katana, knife, other sword or legendary weapon and cut tatami, milk and water bottles, fruit, trees, bamboo, shuriken and masked opponents.
**Look:** late-80s/90s bushido OVA anime, in real 3D. Cel shading with 2-3 hard bands, ink outlines, painted skies, deep black shadows, strong rim light, limited palettes (indigo, vermilion, bone, gold), speed lines, impact frames. Original designs only: no characters, names, logos or music from existing shows.
**All player-visible text is Hebrew.** Opponents are masked straw/ink warriors: they burst into ink and paper, no blood or gore.

## Rules for every module
- Namespace `Bushido`. Write only inside the folder you own. Never edit `Scripts/Core`; if the contract blocks you, say so in your report.
- Read `Assets/Bushido/Scripts/Core/*.cs` first. Modules talk through `GameEvents`, `Services` and the public API below, exactly as spelled here.
- Everything is built from code at runtime: no scenes, prefabs, .meta or .asset files by hand, no third-party packages, no downloads (except the font, UI module). Meshes, textures and sounds are procedural.
- Do not reference URP, InputSystem or XR package types, except the Rig module. `UnityEngine.XR.InputDevices` is fine.
- Budget at 90 Hz on Quest 3: under 120 draw calls, under 250k triangles in view, no per-frame GC allocation, pooled effects, no realtime light other than the one directional. No post-processing on Quest. Shaders must support single-pass instanced stereo (`UNITY_VERTEX_INPUT_INSTANCE_ID`, `UNITY_VERTEX_OUTPUT_STEREO`, etc.) and the SRP batcher.
- Materials only through `Look`. Meshes that get cut must be closed and readable. Destroy runtime meshes and materials you create.
- VR comfort: never move the player's camera, no full-screen flashes brighter than 40%, no strobing.
- Sizes are real metres. The player stands at the origin facing +Z, floor at y=0. Targets are cut at z 0.5 to 1.0; anything reachable stays within 1.1 m.
- Comments are sparse and explain why.
- Check your work with `pwsh tools/check.ps1` from the project root once Unity is installed (it compiles all runtime scripts without needing a license). Other agents are writing in parallel: only errors in your own files are yours. If the editor is not installed yet, reread your code carefully instead of waiting.

## Modules and their public API

| # | Folder under Assets/Bushido | Public API others rely on |
|---|---|---|
| 1 Cutting | `Scripts/Cutting`, `Tests` | `MeshSlicer.Slice(Mesh src, Vector3 nLocal, Vector3 pLocal, out Mesh positive, out Mesh negative) : bool` (the cap is the last submesh; handles non-convex closed meshes and many separate shells); `class CutSystem : MonoBehaviour` (sweeps `Services.Blades` against `Services.Targets`, checks speed and edge, honours `canCut`, slices, builds the halves, moves and pools them, raises events); `CutScoring.Score(ref CutInfo c)`; `CutScoring.ToRank(float total) : Rank`; `CutScoring.Combo : int`; `CutScoring.ResetRun()` |
| 2 Weapons | `Scripts/Weapons` | `WeaponCatalog.All : IReadOnlyList<WeaponDef>`; `WeaponCatalog.Get(string id)`; `WeaponFactory.Build(WeaponDef d) : GameObject` (visual only, no Blade; origin in the hand, blade along +Z, edge toward -Y); `WeaponFactory.Equip(int hand, WeaponDef d) : Blade` (null clears the hand; raises WeaponEquipped) |
| 3 Targets | `Scripts/Targets` | `TargetFactory.Create(TargetKind k, int variant = -1) : Cuttable` for every kind except Enemy and Menu, origin at the natural base for anchored kinds and at the centre for thrown ones; `TargetFactory.VariantCount(TargetKind k)`; `TargetFactory.CreateMenuFruit(int variant) : Cuttable` |
| 4 Enemies | `Scripts/Enemies` | `EnemyFactory.Spawn(int level, Vector3 position) : Enemy`; `class Enemy : MonoBehaviour` with `event Action<Enemy> Died`, `bool Alive`, `void Retreat()`. It approaches to sword range, telegraphs, attacks, can be parried, raises PlayerHit and Parried |
| 5 Rig | `Scripts/Rig` | `PlayerRig.Create() : PlayerRig` (implements IPlayerRig, sets Services.Rig, falls back to mouse and keyboard when no headset is running) |
| 6 Look | `Scripts/Look`, `Shaders` | `Look.Toon(Color c, Texture2D map = null, float gloss = 0, float rim = 0.5f) : Material` (cached); `Look.Unlit(Color c, Texture2D map = null, bool transparent = false, bool additive = false) : Material`; `Look.Metal(Color c)`, `Look.Glass(Color c)`, `Look.Ink(Color c)`; `Look.AddOutline(GameObject g, float width = 0.003f)`; `Look.Sky(Color top, Color mid, Color horizon, Color sun, Vector3 sunDir) : Material` (skybox); `Look.ApplyStage(StageId s)` (light, ambient, fog, skybox); `Look.Palette` colours; `Look.Noise(int size, float scale, int seed) : Texture2D` |
| 7 Stages | `Scripts/Stages` | `StageBuilder.Load(StageId s)` (replaces the previous stage, calls Look.ApplyStage, raises StageChanged); `StageBuilder.NameHe(StageId s)` |
| 8 Effects and sound | `Scripts/Effects`, `Scripts/Audio` | `EffectsDirector.Create()` and `AudioDirector.Create()`, both driven by GameEvents; `TimeFx.SlowMo(float scale, float realSeconds)`; `AudioDirector.Play(string id, Vector3 pos, float volume = 1, float pitch = 1)`, ids: launch, swing, cut_straw, cut_wood, cut_glass, cut_plastic, cut_flesh, cut_metal, cut_paper, cut_ink, parry, bounce, hurt, ui, gong, rank, taiko |
| 9 UI | `Scripts/UI`, `Resources/Fonts` | `HebrewText.Create(Transform parent, string text, float heightMetres, Color c, TextAnchor anchor = TextAnchor.MiddleCenter) : HebrewText` with `Text` and `Color` setters (correct RTL with mixed digits and punctuation, multi-line); `UIDirector.Create()`; `UIDirector.ShowResults(RunResult r)`; `UIDirector.Prompt(string he, float seconds)`; `UIDirector.SetHud(int points, int combo, float secondsLeft, int lives)` (negative hides a field) |
| 10 Game | `Scripts/Game` | `GameDirector.Create()`; `GameDirector.State`, `GameDirector.StartRun(ModeId m, StageId s)`, `GameDirector.ToMenu()`, `GameDirector.OpenArmory()`; `SaveData` (records, equipped weapons, handedness, dual wield, seated) |

`Bootstrap` (owned by the lead) creates, in order: PlayerRig, CutSystem, EffectsDirector, AudioDirector, UIDirector, GameDirector. `GameDirector.Create()` loads the first stage and equips the saved weapon.
