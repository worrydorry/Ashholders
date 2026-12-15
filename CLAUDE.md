# OutpostZero Unity handoff

Use the root `index.html` as the reference for intended gameplay and visuals. The native Unity port lives in `UnityPort/`. The first Unity release used `b76e7ca90f74e4642b3ef98bb8ae14ece46159cf`. The Ashholders follow-up uses `46193281182e31daed4e4cfb8933e25d409a0221`. Before continuing, inspect the branch and compare against the current upstream HTML for changes since the follow-up. Preserve the original game as a runnable reference.

The contributor's preview is live at [colahkiin.github.io/OutpostZero](https://colahkiin.github.io/OutpostZero/). GitHub Pages serves `docs/` from the fork's `unity-port` branch. A push to that branch updates the public preview. Get the user's approval before pushing further changes. The upstream site has its own settings.

## Where to work

| Path | Responsibility |
| --- | --- |
| `UnityPort/Assets/Runtime/OutpostGame.cs` | Entry point, world generation, input, simulation, enemy and projectile behavior, damage, and save entry points |
| `UnityPort/Assets/Runtime/CombatAbilities.cs` | Character abilities, timed attacks, swaps, buffs, and cooldowns |
| `UnityPort/Assets/Runtime/Base.cs` | Crafting, construction, turrets, storage, production, bandages, and portals |
| `UnityPort/Assets/Runtime/Presentation.cs` | World drawing, atlas crops, character HUD, menus, and input UI |
| `UnityPort/Assets/Runtime/Visuals.cs` | Short-lived combat effects and screen feedback |
| `UnityPort/Assets/Runtime/Companions.cs` | Companion placement, quest progress, portrait dialogue, and unlocks |
| `UnityPort/Assets/Runtime/Progress.cs` | Native version 2 save model and inventory |
| `UnityPort/Assets/Runtime/BrowserSaves.cs` | Native v1 migration and direct import of HTML v2 and v3 saves |
| `UnityPort/Assets/Runtime/Catalog.cs` | Serializable data and asset metadata |
| `UnityPort/Tools/extract-original.mjs` | Rebuilds the catalog and extracts the original embedded artwork using Node.js and FFmpeg |
| `UnityPort/Tools/migrate-save.mjs` | Converts original version 2 JSON exports into the supported subset of the Unity save format |
| `UnityPort/README.md` | Local setup, controls entry points, build commands and Pages packaging |

Keep atlas coordinates in the original pixel space. Disable non-power-of-two resizing for the atlas textures and keep the building atlas import limit at 4096 so Unity retains its 3,103-pixel width. Otherwise the crop coordinates can display adjacent sprites. Unity uses the original portraits, item icons, building atlas parts and cut-ins. Hit and ability effects are rendered procedurally in C#.

## Continue parity work

1. Pick a single player-visible behavior and reproduce it in the original HTML before changing Unity. Prioritize equipment instances, option rolls and free storage. Unity currently saves equipped material tiers and resource stacks. Changes here need a migration path for existing native Unity saves and documented handling for browser imports.
2. Compare the five character kits against the original functions and timings. Focus on enemy separation and migration, ability hit areas and timing, portal round trips, and building debris and repairs. Record where gameplay is still approximate.
3. Compare the same action in both renderers. The latest build restored portraits, rotating turret heads, rubble, previews, item art, several attack effects, floating damage numbers, and skill and portal cues. More detailed effect timing and visual fidelity remain open. Test touch and layout on an actual phone in addition to browser emulation.
4. Keep gameplay and UI changes in `UnityPort/`. Rebuild `docs/` with the staging script for a release and review the diff for changes to the original HTML.

## Verify before release

Use Unity `6000.6.12f1` with Windows Build Support (Mono) and Web Build Support. The **Outpost Zero** editor menu builds the players. Keep the Pages build uncompressed so it works with static hosting and relative asset paths under the repository prefix.

From the repository root, use the following after building Web.

```sh
node UnityPort/Tools/stage-pages.mjs
node UnityPort/Tools/browser-smoke.mjs --pages --effects --touch --v3
```

The browser smoke script runs the original HTML and a local Unity Pages build in Edge. It captures screenshots in `UnityPort/Builds/Verification/`. Use `OUTPOST_EDGE` if Edge is installed elsewhere. Inspect screenshots as well as the console output. The script tests startup and a few inputs. Use targeted manual play for the mechanic you changed.

The Windows player supports `-batchmode -nographics -outpost-smoke -logFile smoke.log`. It compares opening state and a fixed-seed chunk with the original, then checks harvest and depletion, bandage crafting and healing, a native save round trip, sprite dimensions and the katana skill effect lifecycle. After an approved push, check the Pages deployment for the intended commit and verify the public site's updated build files.
