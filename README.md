# Between a Rock and a Hard Place

Two kingdoms share a battlefield with a resource mountain in the way. Players take turns aiming artillery, mining ore and buying an upgrade. When its ore runs out, the mountain wakes up, gets to its feet and runs away. It stays out of play permanently, occasionally running around the distant background while the castles duel.

## Open and play

Use **Unity 6000.6.3f1** with the packages pinned in `Packages/manifest.json` (URP 17.6.0). This is the Unity 6.6 patch installed on this workstation. Open `Assets/_Project/Scenes/Main.unity`, press Play, and click the Game view.

| Control | Action |
| --- | --- |
| Blue W / S | Raise / lower the barrel angle |
| Red Up / Down | Raise / lower the barrel angle |
| Space | Hold to charge the power bar; release to fire. The turn passes after the shot resolves |
| U | Open or close the acting castle's upgrade tree |
| Esc | Pause, resume or go back from a menu |
| R | Restart the match |

Choose **Single Player** to play Blue against the Red CPU. In solo play you can aim with WASD or the arrows. Choose **2 Player** to share a keyboard, with WASD for Blue and arrows for Red. Human players hold Space to charge and release it to fire, and press U for upgrades on their turn. Rematches keep the selected mode.

While Space is held, the power bar on the castle's card sweeps from minimum to maximum power and back down, about 1.1 seconds each way. Adjust `Charge Seconds` on `GameManager`. A gold tick marks the previous shot's power. Pausing or opening the upgrade tree cancels the charge without firing.

The Red CPU deals 60% of its cannon damage in Single Player. Once combat starts, it also misjudges 30% of its shots, landing them a little short or long. Adjust `Cpu Miss Chance` on `GameManager`; mining shots are unaffected. The HUD shows the adjusted damage.

A gold outline marks the acting castle. Shooting and purchases pause while a shell is active or the mountain is first escaping. Background cameos do not interrupt gameplay. Both sides keep their ore, loot and upgrades when mining becomes combat. **EZ Mode** in Options shows the predicted arc and first point of impact while you aim. The setting carries across matches.

Each castle spends its own ore. The **Upgrade ready [U]** button turns gold when you can buy a node on your turn. Every node currently costs 20 ore and can be bought once. Buying a node leaves the shot available that turn.

| Branch | First node | Follow-up |
| --- | --- | --- |
| Cannon | Forged Shells gives +10 damage | Heavy Shot gives another +10 damage |
| Fortification | Reinforced Walls gives +25 max HP | Inner Keep gives another +20 max HP |

For a quick demonstration with the wide layout (castles at x = ±12), **55 degrees, releasing at roughly 7.25 power (about 15% of the bar)** reaches the mountain for either side. After it leaves, **55 degrees at roughly 14.5 power (about 63% of the bar)** reaches the opposing kingdom. These are starting examples; aiming is part of the game.

The layout is set by `CastleX`, `CameraSize`, `CameraY` and `MountainScale` at the top of `FinalProjectArt.cs`. The backdrop spreads its original composition to the camera through `ValleyBackdrop.Layout`, and the rebuild places the mountain's river bend to match.

## Current foundation

- The team's scene, houses, terrain, loot and reward popup are merged from `Scene-and-Mountain-Update`. The script work was already merged into `main`.
- The mountain uses saved, editable Unity Tilemaps made from Kenney's original 21px tiles. Proper slope pieces, a pointed asymmetric outline, shaded rock faces and embedded ore replace the earlier repeated boulder blocks. Ridges, faces and feet are separate maps.
- On depletion the mountain slowly stands, then sprints into the river valley in about a second. Its shrinking silhouette and quieter footsteps show it receding. Colliders switch off permanently on depletion, and combat resumes when the cutscene ends. The mountain occasionally sprints across the distant backdrop (first after 2.5–4.5 seconds, then after a random 4–8 second gap between cameos), at 8% of his original size. Random winding routes include quick U-turns and changes in height, with one-third the previous background travel speed and half the previous leg cadence; the original foreground escape stays unchanged. These silent, non-colliding cameos never affect turns, aim, or projectiles.
- Both castles are built entirely from pixel wall, door, window and detail tiles. Flags distinguish the sides, and smaller cannons rotate on the actual aiming pivots. The earlier house images and terrain layout are inactive in Main. Collision follows the new mountain, castle and sloped terrain tiles.
- A layered valley backdrop includes distant and near mountains, shaded cliff faces, pine trees, a winding river, stepped clouds and a sun. It is original scene geometry with pixel-aligned contours. Foreground soil uses subtle pixel grain and continuous depth shading; the grass cutouts meet the soil without visible tile bands.
- Seven original sound effects cover firing, stone impacts, kingdom impacts, wake-up, footsteps, upgrades and victory. Adjust `Game Audio` volume on `GameManager` in the Inspector.
- The HUD shows health bars on both sides and the current turn and aim in the center. Hit results stay in the bottom banner. Mining hits throw off ore chips and reveal loot, while kingdom hits flash the castle and animate lost health.
- When a kingdom reaches zero health, the game-over screen shows the winning and defeated sides. Choose Rematch or return to the title screen.

The old mountain animation clip/controller remain as reference assets; the playable mountain uses `MountainEscape`. The original team layout is preserved in `TeamLayout.unity`.

## Editing art and sounds

Expand `Mountain > Mountain Art` in Main. `Mountain Stone` holds the filled body and sloped outline; `Rock Ridges`, `Ore Seams` and the faces add details at the same pixel scale. Keep the root at the feet and the body, faces and legs under this hierarchy. `MountainEscape` has their Inspector references. The mountain draws behind the foreground hills so its legs do not appear through the dirt when it runs out of the valley.

Each turret has `Kingdom Tilemaps`; `Cannon Tilemaps` is under its barrel pivot. `Battlefield Terrain` contains the connected grass slopes, solid soil and hill details. `Landscape Background` contains the separate distance layers. Original imported sprites are in `Assets/_Project/Art/KenneyPixel`, and the paintable tiles are in `Assets/_Project/Art/ValleyTiles`. The original atlas index is recorded in `KenneyPixel/SOURCE.txt`. Select solid interior tiles for fill, slope tiles for slopes, and wall-edge pieces only at castle corners.

The backdrop geometry and palette are authored in `ValleyBackdrop.cs`. Its baked meshes/materials are saved under `Assets/_Project/Art/ValleyBackdrop`; no landscape is generated during play. The soil shader is `PixelSoil.shader`.

**Prototype > Rebuild Mountain and Kingdom Tilemaps** replaces the authored mountain, castles, terrain and background groups, applies the camera/HUD framing, and saves Main. It also replaces manual edits inside those groups, so use it deliberately. Gameplay references and the sound setup are preserved.

Effects are imported WAV assets in `Assets/_Project/Audio/Sfx`. Regenerate them with `python scripts/generate_sfx.py`, then use **Prototype > Connect Basic Sound Effects**. The generator uses only the Python standard library and no downloaded samples.

## Build and verification

Use **Prototype > Build Windows Prototype**. The default build is `Builds/Windows/BetweenARock.exe`. The latest local feedback build is in `Builds/Playtest`. Keep the executable beside its Data folder and Unity DLLs. Builds and verification output are ignored by Git.

The opt-in `-foundationSmokeTest` argument exercises a full 2 Player match through rematch, then checks the solo opponent's mining, upgrades, combat, pause and restart. It exits with code 0 on success and writes `Logs/FoundationCheck/result.txt` and screenshots.

For an Editor check, launch Unity with `-batchmode -projectPath "<repository path>" -executeMethod FoundationValidation.Run -foundationSmokeTest -logFile "Logs/foundation-play.log"`. Omit `-quit`: the check exits Unity when finished.

## Final showcase guide: aim for 4 minutes

The supplied assignment requires **3-5 minutes**, due **Thursday, December 3, 2026 at 10:00 a.m.** Record a standalone build or the eventual Itch build; visibly recording Unity Editor Play mode loses points.

| Time | Focus | Evidence to record |
| --- | --- | --- |
| 0:00-0:25 | Hook and premise | Show the start menu, both kingdoms and the sleeping mountain. Explain the mine, upgrade, then fight loop. |
| 0:25-1:15 | Artillery and local multiplayer | Change angle/power, show a projectile arc, impact and the turn passing to the other kingdom. |
| 1:15-2:00 | Resource economy | Show ore sparks and a loot popup, then buy a node in the upgrade tree. Show the change in cannon damage or castle HP. |
| 2:00-2:40 | Triggered cutscene | Show the final mining hit, wake-up, feet emerging and run. Let the footsteps be heard. Show play resuming after it clears. |
| 2:40-3:30 | Kingdom combat and feedback | Land a hit and hold on the castle flash and health drain. Show the turn outline switch to the other player. |
| 3:30-4:00 | Completion and credits | Show a win/lose screen, restart and credits. Finish with a strong gameplay moment if time permits. |

Demonstrate each feature working. The rubric explicitly calls for gameplay, two core juicy interactions, three selected optional features, menus and a win/lose state. Keep results readable even with a trailer-like edit. Submit an MP4 or public/unlisted YouTube link, and stay below five minutes.

## Assignment checklist

- **Mechanics and completion.** Aim and fire artillery, mine and spend ore on upgrades, then defeat the opposing castle. The start menu, credits and win/lose screen are connected.
- **Two juicy interactions to show.** Capture the mining hit with its ore chips, sound and loot pop, then a kingdom hit with its impact sound, castle flash and animated health bar.
- **Three optional features to show.** Use local competitive multiplayer, health and damage with animated UI, and the triggered mountain cutscene that returns control to the players.
- **Submission.** Upload a tested build to Itch.io or Game Jolt with the game name, screenshot, icon and credits. Confirm the team credit names and each teammate's content and code contributions before submitting.

## Attribution

The concept and pitch came from the team: Spencer Barkman, Matt Castagna, Todd Crandell, Drew Hines. The active foreground uses **Kenney / Platformer Art Pixel**, licensed CC0: [original asset page](https://kenney.nl/assets/platformer-art-pixel). Selected source tiles are included without image modification, together with the original `KenneyPixel/License.txt` and provenance notes. The castles are assembled from those artist-created tiles; no generated house images are used in the playable composition.

The layered background is original stepped mesh geometry, taking atmospheric depth and valley composition from the supplied Terraria reference rather than copying its assets. The old Cainos terrain and Medieval - Free house imports remain in the project as team reference assets; their original source headers are preserved.

The new sounds are original procedural effects from `scripts/generate_sfx.py`. OpenAI Codex assisted with implementation, tilemap compositions, animation, sound integration, verification and documentation. The existing reward-popup source also records Claude assistance. No third-party gameplay code was copied for this pass.
