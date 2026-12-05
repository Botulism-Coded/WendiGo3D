# wendigo3d — Session Handoff (Dec 4, 2026)

## Project identity
- Unity 6.3 project at `/home/benb/WendiGo3D/` (Linux, user benb). URP 17.3.0, AI Navigation 2.0.11, Input System.
- Asset packs in use: Fantasy Knight, Zombie pack, SazenGames Skeleton, Kevin Iglesias "Human Animations", Point Grass Renderer (in `Assets/Packages/Point-Grass-Renderer/`).
- Main scene: `Assets/Level1.unity`. Player object holds PlayerController (CharacterController, first-person), PlayerInteract, PlayerAnimator, PlayerBody, PlayerSpawn. Knight body = `Fantasy knight/Prefab/Skin_1.prefab` childed under Player (Skin_1.fbx set to Humanoid rig).

## Working systems (verified in playtests earlier in session)
- **Zombies**: `Scripts/Interactions/ZombieNPC.cs` — NavMeshAgent chase AI, procedural animator builder (ContextMenu "Rebuild Zombie Animator" builds `ZombieNPC.controller`; zombie pack's stock controller has no parameters and is unusable). Damaged by icicles (Icicle.cs bridges), bites drain health (20/hit, 5 kills), death fall animations, guarded SetDestination (TrySetDestination warns once if off-mesh).
- **Skeleton NPC**: `Scripts/Interactions/TalkableNPC.cs` extends Interactable, uses DialogueUI. NOTE: DialogueUI component may be missing from Level1's Canvas — verify before testing dialogue.
- **Health + death**: PlayerStats (health 100, DontDestroyOnLoad — lives OFF the Player object; lookups must use PlayerStats.Instance, not GetComponent on Player). DeathScreen (built procedurally on Canvas at runtime; shows "YOU DIED" + "by <cause>"; Enter or Respawn button reloads level). KillPlane + LavaHazard route through same death path. HudManager has Health Text slot needing a TMP text wired.
- **First-person knight**: PlayerAnimator reads CharacterController velocity → Speed blend (idle/walk/run from Kevin Iglesias clips, Male preferred), Jump trigger on space. MaceSwing (procedural left-click swing) + bracer viewmodel childed to CameraHolder. PlayerBody hides Head/Hair/Helmet meshes.
- **PlayerSpawn**: `Scripts/Player/PlayerSpawn.cs` raycast-snaps the Player to ground under a SpawnPoint object on scene load.
- **Grass**: `Scripts/Editor/GrassSetupWizard.cs` (Tools > Plant Grass Everywhere — paints splat, configures PointGrassRenderer, builds, verifies via GetDebugInfo, saves scene) and `GrassTestCube.cs` (Tools > Grass Test Cube — mesh-mode isolation test). Grass materials: use `PGDemo_Blade.mat`; see scar tissue below.

## TERRAIN DISASTER + CURRENT STATE (read this first)
1. Assistant wrote a `TerrainCropWizard` that center-cropped the terrain to 500m and SHIFTED the terrain transform — user's castle was NOT at terrain center, so the world layout was destroyed. **Tool deleted from disk. Never rebuild it.**
2. Recovery: `New Terrain 2.asset` was restored from the Nov 6 sibling (`TerrainRecovery/backup_nov6_1.asset` — the TerrainRecovery/ folder at project root holds all three terrain generations: cropped_dec4, backup_nov6_1, backup_nov6_0. Do NOT delete).
3. User then reset the castle and all items to 0,0,0 manually; buildings sit on cube objects named **Ground_Grass (1)** and **Ground_Grass (2)**.
4. NEW generator written: `Scripts/Editor/MountainValleyGenerator.cs` (Tools > Generate Mountain Valley). Creates a fresh TerrainData asset each run (never overwrites; old assets stay on disk), 1000x1000m: mountain ring (peaks ~90m), rolling valley, flat 110x110m shelf at origin at world y=0 (for the Ground_Grass cubes), circular lava crater west at x=-350 (~18m deep, raised rim), circular lake bowl east at x=+350. Terrain positioned at (-500, -40, -500) so shelf surface = y 0.
5. **STATUS: UNVERIFIED.** The generator compiled late in the session; the assistant celebrated prematurely without a screenshot. First task in the new session: confirm whether Tools > Generate Mountain Valley actually ran and produced the intended shape. If the map is wrong, re-run (fresh seeds + fresh asset each time) or tune constants at the top of the script (PeakHeight, RingWidth, BasinDepth, BasinRadius, basin centers, ShelfHalf).
6. Leftover debris possibly still in scene: `TerrainCropMarker` (translucent teal cube), `GrassTestCube` (floating cube at 0,10,0), stray Skin_1 instances, broken floating NavMesh fragments. Clean these up.

## Terrain asset landscape (don't confuse them)
- `Assets/New Terrain.asset`, `New Terrain 1.asset` — Nov 6 siblings (pre-grass era).
- `Assets/New Terrain 2.asset` — was the active asset; currently contains restored Nov 6 data (possibly superseded by a generated asset if MountainValleyGenerator ran).
- `Assets/Terrain_MountainValley.asset` (or uniquified variant) — generated asset, if the generator ran.
- The Terrain scene object's `Terrain` and `TerrainCollider` components MUST reference the same TerrainData (a mismatch earlier caused falling through terrain).

## Known next steps (in rough order)
1. Verify/regenerate the mountain valley terrain; eyeball shelf flushness under Ground_Grass cubes at origin.
2. Delete leftover markers/test cubes/stray knights.
3. Rebake NavMesh — Unity 6 note: the Navigation window has NO Bake tab (AI Navigation 2.0.11). Baking happens via a **NavMeshSurface component** (its "Bake NavMesh" button). Marking objects = Static dropdown > Navigation Static.
4. Tools > Plant Grass Everywhere (works with whatever terrain is active; total point count in console should be large, ~1.9M at 30k/chunk).
5. Lava plane in the west crater (LavaPool material + LavaHazard with causeOfDeath "lava"); water plane in the east bowl.
6. Wire HudManager Health Text slot; confirm DeathScreen component exists on Canvas.

## Scar tissue (bugs already hit — don't rediscover)
- Point Grass Renderer classes live in namespace `MicahW.PointGrass`; `DistributionSource` is nested in static class `PointGrassCommon` → needs `using static MicahW.PointGrass.PointGrassCommon;`.
- `PGDemo_BaseGrass.mat` and `PGDemo_Base.mat` were corrupted earlier (Render Pipeline Converter rewrote their shaders to URP/Lit guid 933532a4...); they were re-pointed to the pack shadergraph (guid d3bec30d...). URP/Lit renders grass blades as invisible garbage — if grass is missing, CHECK MATERIAL SHADER FIRST. Test isolation: Tools > Grass Test Cube.
- `multiplyByArea` must be FALSE for terrain grass (true = pointCount × square-meters = OOM).
- Pipeline Converter sweeps custom-shader materials → any future Asset Store import may need material shader repair.
- Assistant-side lesson this session: several compile-error iterations from sloppy edits (missing #endif, bad `using UnityEngine.TerrainData`, deleting `using UnityEditor;` while fixing another). Verify code on disk before claiming done; never claim runtime success without console/screenshot evidence. User holds the assistant to this, rightly.
- Unity's "Resize Terrain" needs the official `com.unity.terrain-tools` package (not installed yet) — stock Unity 6 has no terrain resize.

## User preferences that matter
- Wants Inspector sliders / manual control; dislikes the assistant picking destructive parameter values unilaterally.
- Backup before any operation that rewrites terrain/assets.
- Direct language; no premature celebration; verify before declaring victory.
- Prefers free Asset Store solutions (rejected Mixamo).
