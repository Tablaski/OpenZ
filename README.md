<p align="center">
  <img src="media/openz-vk-logo.png" alt="OpenZ-VK" width="640">
</p>

[Join the OpenZ Discord (ZZone)](https://discord.gg/WjFqg35PsE) — talk about Z, OpenZ and this fork.

# OpenZ-VK

**OpenZ-VK 1.7.15** is an experimental fork of [OpenZ](https://github.com/playopenz/OpenZ) 1.7, the fan remake of **Z** by **The Bitmap Brothers**.

Enable **Team Rings** in Options to identify robots, vehicles and cannons by team colour, including during tactical pause. Neutral units use dashed grey rings.

OpenZ-VK is a place to play with friends, explore optional rules and work with the community toward the combat tactics remembered from Z in 1996. Original OpenZ gameplay remains available: the fork's changes are optional. This is work in progress, and feedback from experienced players is welcome.

## Play your way

- **Online multiplayer:** choose **Multiplayer → Online Games** to invite a group to a private lobby or host a game with a shareable invitation link. TCP/IP also supports direct play for up to eight players. Update together to play on the 1.7 series. Set up teams or free-for-all matches, add bots, assign starting forts and chat. Players can follow the host's setup, propose rules and return to the lobby together after the match.
- **Teams and spectators:** allies share vision and radar information. Choose the All for One defeat rule for team matches. Eliminated players can watch as ghosts using a free camera or follow a human player.
- **Local Skirmish and solo:** select a battlefield, arrange teams and mix 1996 and 2026 AI opponents. AI 2026 offers four difficulties. Play the full OpenZ 1.7 campaign, cross water with Hovercraft and encounter the General Bike. Skirmish and multiplayer retain the balanced versions of the final three missions.
- **Make the match your own:** choose allowed units, including the Pyro Tank, MSLR 1996 and Heavy 1996, starting forces, fort defenses and production rules. Map Balancing defaults to off in local Skirmish and Solo with AI 1996, and on in Multiplayer and Solo with AI 2026. It loads reviewed 1v1 layouts to balance starting forces and neutral equipment. Individual Adjustments and Head Start apply separately where available. Saved choices take priority. Solo choices are independent of the host's multiplayer rules. Fork options outside the lobby are highlighted in violet.
- **AI Maps:** choose from Z Expansion, Zod Engine and fork-exclusive maps. Find the 20 numbered campaign levels under OpenZ Maps. Browse minimaps and 3D previews before starting a match.
- **Battle music:** each planet has a 30-second opening and eight tracks. The music builds as fighting spreads, responds to fort attacks and eases back when the fighting stops. Choose OpenZ music in the audio settings to use the original soundtrack.
- **Replay Games:** record Solo and local Skirmish or record as the multiplayer host. Review unit movement, poses and combat on the timeline and follow human viewpoints shared by guests who enable REC. Open **Analysis** to follow units in 3D, check production timers and idle units, review AI notes and share `.br` recordings that other players can open in the game.
- **Main menu → Options → Replays** shows which matches are saved locally and which go to ValKognito. Choose no recording, private analysis, sharing only reported matches, or sharing every match. With Debug on, double-tap Tab to report an issue. New installations enable Debug and share every match by default. Local analysis history keeps the latest 100 automatic recordings and protects pending uploads. Saved choices take priority.
- **AI commentary:** open **AI analysis → AI Settings** in a replay. On Windows, choose **Claude Subscription** with [Claude Code](https://code.claude.com/docs/en/setup) installed using the native installer. Sign in through Claude Code if needed, choose a model, then select **Done → Generate Comments**. This sends rules, events and periodic snapshots using your Claude plan. ChatGPT subscriptions and API providers are also available. API charges may apply. Enter the key last because changing the address clears it. Localhost servers can run without a key. For a web chat, export the ZIP, attach it, paste the copied prompt and import the returned JSON. Reviews save locally and reload with the replay.
- **Map Generator (proof of concept):** generate and keep new battlefields for local Skirmish, or use Maps Portfolio to edit roads, bridges, fort turrets and starting armies before sharing a layout.
- **Combat profiles and Unit Editor:** use the default OpenZ dynamics or experiment with custom tank and robot behavior. Z Classic is an unfinished attempt to bring back 1996-inspired movement and dodging. The Unit Editor lets you stage fights and create or share profiles.

Map Generator and Replay Games are experimental features.

OpenZ-VK is an early beta: expect bugs and changing rules. Z 1996 is a unit-availability preset, not a complete recreation of the original rules. Existing preferences and personal combat profiles are retained across updates.

## Download and play

Get **OpenZ-VK-Installer.exe** from the [latest stable release](https://github.com/Tablaski/OpenZ/releases/latest) or the [1.7.15 development pre-release](https://github.com/Tablaski/OpenZ/releases/tag/v1.7.15-dev). The installer can install or update the compiled game without Unity or Git. It preserves your preferences and reuses unchanged files when updating.

- **Compiled-game ZIPs** include the game and all resources. Download all volumes from one release into the same folder. With 7-Zip, extract only **.zip.001** to a new folder, then run **openz-vk.exe**. For older independent ZIPs, extract each into the same folder and run **Finish-Setup.cmd** if included.
- **Source code** is the editable project on stable `main` or development `dev`; it must be compiled before playing. The development pre-release also provides full Windows ZIPs and an installer dedicated to the development channel.
- **Unity** is required to compile the source. The installer can guide its setup and build a selected `main` or `dev` revision.
- **Resource ZIPs** contain the base assets needed for source compilation. The installer downloads and reuses the required package.

GitHub's automatic source-code ZIP is not a compiled game. For more detail, see the [installer guide](docs/INSTALLER.md).

Open the **Unit Editor** from the game or the installer. Online participants should use the same version; the lobby reports version differences.

Read the [changelog](docs/CHANGELOG.md), [combat profile guide](docs/BEHAVIOR_PROFILES.md) and [Unit Editor guide](docs/UNIT_EDITOR.md).

## Credits and licenses

Built on [OpenZ](https://github.com/playopenz/OpenZ) and the simulation rules ported from The Zod Engine. Upstream names, credits and licenses are preserved. See the [original OpenZ presentation](docs/UPSTREAM_README.md), [LICENSE](LICENSE) and [asset credits](docs/LICENSE-ASSETS.md).
