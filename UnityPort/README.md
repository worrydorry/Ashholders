# OutpostZero Unity port

This Unity 6 project runs the game in C# on Windows and in a WebAssembly player. The HTML game remains in the root of the checkout. The gameplay reference for this update is Ashholders commit `46193281182e31daed4e4cfb8933e25d409a0221`.

## Play locally

- Windows. Run `Builds/Windows/OutpostZero.exe` and keep its sibling files in place.
- Browser. From the repository root, run `python -m http.server 8000` and open [the local Pages build](http://localhost:8000/docs/). The [original browser game](http://localhost:8000/) is available from the same server.
- Unity. Open this folder in Unity `6000.6.12f1` with Windows Build Support (Mono) and Web Build Support. Open `Assets/OutpostZero.unity` before entering Play mode. The **Outpost Zero** menu builds each player into `Builds`.

## GitHub Pages

The branch contains a static Unity Web build in the repository's `docs/` folder, with relative asset paths and a `.nojekyll` file. Unity's build compression is disabled so the host can serve the standard JavaScript, WebAssembly and data files without custom compression headers. Each Pages release gives its loader, framework, WebAssembly and data files the same content fingerprint in their filenames. This isolates cached assets between deployments. If an older tab fails to start immediately after an update, reload the page to get the current entry point.

After the branch is approved and pushed, set the fork's **Settings → Pages** source to **Deploy from a branch**, choose `unity-port` and `/docs`, and save. GitHub should report the deployed URL as `https://colahkiin.github.io/OutpostZero/`. Use the URL shown in Pages to verify the deployment. [GitHub Pages publishing sources](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)

To refresh the site, run **Outpost Zero → Build Web** and then run `node UnityPort/Tools/stage-pages.mjs` from the repository root. From the repository root, run `node UnityPort/Tools/browser-smoke.mjs --pages` to serve and exercise the packaged files at `/OutpostZero/` in a fresh Edge profile. Add `--v3 --reload` to check importing and reopening a save. Set `OUTPOST_EDGE` to override the Edge path.

## Saves

The Unity game autosaves locally and can export or import its own save code through the menu. Windows and Web have separate local saves. Transfer between players by exporting and importing the code.

Paste an Ashholders version 3 or earlier OutpostZero version 2 JSON export into **메뉴 → 저장 코드 붙여넣기**, then choose **저장 불러오기**. The staged Pages player also has a **저장 파일 불러오기** button below the canvas. Imported state includes the seed, position, starter and party, longbow progression, recruitment quests and note target, supported inventory and equipped tiers, structures, and waypoints.

Existing Unity version 1 saves migrate to native version 2 automatically. The four available characters stay available and the longbow can be recruited. Unity browser and Windows saves can be moved with the same import controls. Browser equipment options, spare equipment, free storage, debris, full waypoint durability and extra portal state remain outside the current Unity save model.

## Parity status

The port has five character kits, companion dialogue and recruitment, the current resource and recipe tables, six 9,000-unit regional tiers, movement and automated attacks, loot, progression, crafting, base structures and turrets, shared material storage, travel, difficulty settings and local saves. Original artwork is extracted from the HTML into Unity texture assets. Run `node UnityPort/Tools/extract-original.mjs` from any working directory to regenerate that catalog and art with Node.js and FFmpeg.

Full parity remains open. The Unity UI omits parts of the original equipment, option-roll, free-storage and management interfaces. Some skill timing, enemy migration, collision, debris, portal behavior and visual effects differ. Touch controls require device testing and the initial Unity visual layout needs broader browser and display-size coverage.


## Verification

The Windows player has a batch smoke test. Run `Builds/Windows/OutpostZero.exe -batchmode -nographics -outpost-smoke -logFile smoke.log` and check for the success line. It compares the opening state and one fixed-seed chunk with the original browser game, then checks recruitment, longbow skills, harvesting, crafting, healing, native save round trips, and sprite dimensions. Supply `-outpost-browser-save Builds/Verification/original-save-v3.json` to test importing the browser fixture captured by the Edge script. The Edge smoke script captures the HTML baseline, Unity gameplay and Unity crafting menu in `Builds/Verification`. Pass `--effects` to capture skill effects, `--touch` for touch emulation, and `--v3` to exercise the Pages file picker with the upstream save.

## Character artwork

Anime character illustrations are in `Assets/Resources/HeroArt/`. Sword and Shield uses the shared roster atlas. Katana, Revolver, Pipe and Longbow use individual revisions. The adjacent `framing.json` defines the portrait and ability-illustration crops in gameplay roster order. The Unity HUD, companion dialogue, character tab, and ultimate overlays draw from those crops. The five-direction atlases in `Assets/Resources/Gameplay/` supply idle and dash poses.

The companion sheets in `Assets/Resources/Gameplay/Animation/` have four columns of separately drawn poses. The first three rows are front, profile, and rear walk loops. The fourth row is weapon-specific windup, contact, and recovery artwork. The profile art mirrors for left-facing movement and attacks. `poses.json` defines each sheet's row boundaries. The generation brief used the redesigned gameplay sprites as references and requested alternating contact and passing poses, consistent scale, and transparent space between frames. Existing attack timers determine when damage and projectiles occur. Windup plays before repeat attacks when a target is in range, and immediate attacks start on contact or release.

The character artwork was generated with the built-in image tool using the original Ashholders portraits as the character reference. The shared prompt asked for clean linework, bright cel shading, and clear weapon silhouettes. Genshin Impact and Wuthering Waves informed the level of finish.

- Katana keeps her scarlet ribbon and sailor collar and carries a Washing Pole-style nodachi.
- Revolver keeps her fox features and twin revolvers and wears cobalt-and-gold frontier gear.
- Sword and Shield keeps her rose hair, silver-lilac armor and gold trim.
- Pipe keeps her blonde bob and wears goggles, mechanic coveralls and a tool belt. Her oversized adjustable wrench uses the existing melee kit.
- Longbow keeps her silver-lilac bob and dark suit, with brighter trim and a tactical recurve design.

## Display and ultimate checks

Longbow is the pilot for 3D characters. Her rig blends the front, profile, and rear paintings from `Gameplay/longbow.png` in head-local coordinates, so the original face and hair follow the model as she turns. The fitted jacket blends the illustrated front panels into a painted back harness. Continuous skinned sleeves and trouser legs carry UV-mapped straps and piping across the elbow and knee bends. The rig renders onto a transparent texture in the 2D world and uses the existing attack timing. If the renderer is unavailable, the player uses the sprite atlas. The other four characters still use their sprite animations. Run the Edge smoke script with `--pages --v3 --longbow-rig` to capture the front, profile, rear, and diagonal views and the bow release.

The Unity HUD scales from the actual game viewport. The Pages player expands with desktop windows, including 3840×2160 displays. Run the Edge smoke script with `--uhd` to exercise that resolution.

For Sword and Shield’s **강림**, press **R** to lift off. Move with WASD or the joystick, or aim the landing marker with the mouse. Press **R** again or click the field to land. At the end of the aiming window the character lands automatically. Use `--landing` with the Pages smoke script to capture the aim marker and impact.
