<p align="center">
  <img src="media/openz-vk-logo.png" alt="OpenZ-VK" width="640">
</p>

[Join the OpenZ Discord (ZZone)](https://discord.gg/WjFqg35PsE) — talk about Z, OpenZ and this fork.

# OpenZ-VK

**OpenZ-VK 1.6.48** is an experimental fork of [OpenZ](https://github.com/playopenz/OpenZ) 1.6, the fan remake of **Z** by **The Bitmap Brothers**.

OpenZ-VK is a place to play with friends, explore optional rules and work with the community toward the combat tactics remembered from Z in 1996. Original OpenZ gameplay remains available: the fork's changes are optional. This is work in progress, and feedback from experienced players is welcome.

## Play your way

- **Online multiplayer:** choose **Multiplayer → Online Games** to invite a group to a private lobby or host a game with a shareable invitation link. TCP/IP also supports direct play for up to eight players. Set up teams or free-for-all matches, add bots, assign starting forts and chat. Players can follow the host's setup, propose rules and return to the lobby together after the match.
- **Teams and spectators:** allies share vision and radar information. Choose the All for One defeat rule for team matches. Eliminated players can watch as ghosts using a free camera or follow a human player.
- **Local Skirmish and solo:** select a battlefield, arrange teams and mix 1996 and 2026 AI opponents. AI 2026 offers four difficulties. Play The Wall in the campaign or local Skirmish and adapt to icy terrain and cold water.
- **Make the match your own:** choose allowed units, including the Pyro Tank, MSLR 1996 and Heavy 1996, starting forces, fort defenses and production rules. Map Balancing defaults to off in local Skirmish and Solo with AI 1996, and on in Multiplayer and Solo with AI 2026. It adjusts starting forces and neutral equipment independently of Player Balancing. Saved choices take priority. Solo choices are independent of the host's multiplayer rules. Fork options outside the lobby are highlighted in violet.
- **AI Maps:** explore converted battlefields across five planets, including low-cost AI reproductions of original Z, expansion and multiplayer maps. Campaign map selection gives priority to the rebalanced AI Map where available. Browse minimaps and 3D previews before starting a match.
- **Battle music:** the adaptive soundtrack changes with the intensity of the match and fort combat. Choose OpenZ music in the audio settings to use the original soundtrack.
- **Replay Games:** record Solo and local Skirmish or record as the multiplayer host. Review unit movement, poses and combat on the timeline and follow human viewpoints shared by guests who enable REC. Open **Analysis** to follow units in 3D, check production timers and idle units, review AI notes and export standalone HTML replays.
- **Main menu → Options → Replays** shows which matches are saved locally and which go to ValKognito. Choose no recording, private analysis, sharing only reported matches, or sharing every match. With Debug on, double-tap Tab to report an issue. New installations enable Debug and share every match by default. Local analysis history keeps the latest 100 automatic recordings and protects pending uploads. Saved choices take priority.
- **AI commentary:** export the full match ZIP, attach it to a chat and ask it to follow START.txt. Import the returned JSON from Analysis. The replay ID selects the match. Alternatively, AI Settings sends event data and periodic snapshots to the selected provider when you choose Send and Generate. For OpenAI-compatible servers, choose a preset or enter the versioned base URL and model ID. Enter the key last, since changing the address clears it. Localhost servers can run without a key. Provider charges may apply. HTML exports include the commentary.
- **Map Generator (proof of concept):** generate and keep new battlefields for local Skirmish, or share layouts through Maps Portfolio.
- **Combat profiles and Unit Editor:** use the default OpenZ dynamics or experiment with custom tank and robot behavior. Z Classic is an unfinished attempt to bring back 1996-inspired movement and dodging. The Unit Editor lets you stage fights and create or share profiles.

Map Generator and Replay Games are experimental features.

OpenZ-VK is an early beta: expect bugs and changing rules. Z 1996 is a unit-availability preset, not a complete recreation of the original rules. Existing preferences and personal combat profiles are retained across updates.

## Download and play

Get **OpenZ-VK-Installer.exe** from the [**OpenZ-VK 1.6.48** development pre-release](https://github.com/Tablaski/OpenZ/releases/tag/v1.6.48-dev) or from the [latest stable release](https://github.com/Tablaski/OpenZ/releases/latest). The installer can install or update the compiled game without Unity or Git. It preserves your preferences and reuses unchanged files when updating.

- **Compiled-game ZIPs** are ready to play. For manual installation, extract all Windows ZIP parts from the same release into one folder and run **openz-vk.exe**.
- **Source code** is the editable project on stable `main` or development `dev`; it must be compiled before playing. The development pre-release also provides full Windows ZIPs and an installer dedicated to the development channel.
- **Unity** is required to compile the source. The installer can guide its setup and build a selected `main` or `dev` revision.
- **Resource ZIPs** contain the base assets needed for source compilation. The installer downloads and reuses the required package.

GitHub's automatic source-code ZIP is not a compiled game. For more detail, see the [installer guide](docs/INSTALLER.md).

Open the **Unit Editor** from the game or the installer. Online participants should use the same version; the lobby reports version differences.

Read the [changelog](docs/CHANGELOG.md), [combat profile guide](docs/BEHAVIOR_PROFILES.md) and [Unit Editor guide](docs/UNIT_EDITOR.md).

## Credits and licenses

Built on [OpenZ](https://github.com/playopenz/OpenZ) and the simulation rules ported from The Zod Engine. Upstream names, credits and licenses are preserved. See the [original OpenZ presentation](docs/UPSTREAM_README.md), [LICENSE](LICENSE) and [asset credits](docs/LICENSE-ASSETS.md).
