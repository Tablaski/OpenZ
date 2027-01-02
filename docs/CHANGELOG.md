# OpenZ change log

OpenZ-VK is an experimental OpenZ fork developed by ValKognito. It aims to bring back the combat feel and advanced tactics of the original 1996 Z with help from experienced players.

Play solo against the classic 1996 AI or one of four AI 2026 difficulties. Play the full 1.7 campaign, set up a local Skirmish, or host online with an invitation link or TCP/IP for up to eight players. Explore AI Maps, create battlefields with Map Generator and edit roads, bridges and starting armies in Maps Portfolio before sharing your maps. Choose production and fort rules, load reviewed 1v1 openings with Map Balancing and keep individual maps as each generator reel lands. Search settings in either options menu. Open Replay Games to watch shared viewpoints and revisit movement and combat. Use Analysis to follow units in 3D, spot idle squads, check factory timers, compare military situation over time and attach highlights to comments. Debug Mode captures an incident screenshot and diagnostic logs for reports.

Turn on Team Rings to track ownership during play and tactical pause. AI 2026 coordinates firing lanes during fort assaults, supports allies under pressure and weighs the risks of contested captures. Replay reviews can include optional commentary through ChatGPT, Claude or an API provider. Find Players supports direct messages across versions and checks match compatibility when you join a lobby. Camouflage-enabled Snipers can set up ambushes without nearby cover. Choose the optional 1996 movement boost or customize tank and robot combat profiles in the Unit Editor. Each planet has its own opening theme and a score that builds from the first encounters to battles and fort assaults. The original OpenZ gameplay and soundtrack remain available. [Join the OpenZ / ZZone Discord](https://discord.gg/WjFqg35PsE).

## OpenZ-VK 1.7.16 (2 Jan 2027)

- **Solo + Multiplayer** — When sniper camouflage is enabled, stationary Snipers can hide without nearby cover. They turn toward a designated target while it is still outside firing range.
- **Unit Editor** — Sniper camouflage is available by default. Select a squad, stop it, and press End (the default shortcut).
- **Maps Portfolio** — Rock placement previews respond more smoothly, and robot placement cards show the number of units in each squad.
- **Solo + Multiplayer** — AI 2026 better coordinates flag claims, avoids sending units into unfavorable fights, and accounts for guns covering attack routes.
- **Windows** — Improved startup and menu audio.

## OpenZ-VK 1.7.15 (2 Jan 2027)

- **Main menu** — Restored menu music and sound effects on Windows. Map Generator & Editor now names both tools, and opening Map Editor silences the background battle and music.
- **Maps Portfolio** — Choose starting units for each fort, drag guns onto turret mounts and mirror changes for the other team. Select and move road sections, paint terrain with an adjustable brush and click bridges to destroy or repair them.
- **Solo + Multiplayer** — With camouflage enabled, stop selected Snipers beside cover and press the configurable camouflage key (End by default) to hide. Press it again to stand up. Right-click remains available for precise movement. Repeated volleys make them easier to spot. Discovery reveals nearby friendly Snipers and increases the wait before a squad can hide again.
- **Solo + Multiplayer** — AI 2026 can return lethal fire before moving, intercept attackers at the fort gate and pull units off a failing bridge.
- **Solo** — Set fort technology separately from vehicle and robot factories. Lowering vehicle technology preserves the fort level.
- **Game Analysis** — Select a single match to play it. Recordings shorter than one second no longer clutter the library. Refreshing the list removes existing recordings that show zero elapsed time.
- **Controls** — Choose flag sizes up to 3×, clear an options search in one click and keep the repair shortcut accessible with a compact command bar.

## OpenZ-VK 1.7.14 (1 Jan 2027)

- **Solo + Multiplayer** — Map Balancing applies fixed openings across campaign levels 04–20. The Wall gives each side one crewed Light and one recoverable Light. On The Jungle, the recoverable Howitzers cover mirrored stretches of the central road.
- **Solo + Multiplayer** — Fort Missile Turrets have an optional 1996 reload setting. Sniper camouflage has updated concealment and recovery behavior.
- **Maps Portfolio** — Retouch maps with a 3D preview, mirrored edits, biome-specific terrain tools and placement checks for cannons and equipment.
- **AI Maps** — Updated terrain rendering and previews for converted maps.

## OpenZ-VK 1.7.8 (30 Dec 2026)

- Windows — Download all volumes together and extract only .zip.001 with 7-Zip. Start openz-vk.exe without a separate setup step.
- Rendering — Moving units could cause white flashes across the battlefield. This release includes the OpenZ 1.7.1 fix.
- Linux — The game no longer checks an interrupted session through the process API that could crash on startup.
- Solo + Multiplayer — AI 2026 tanks keep a clear approach to a lone gun when ready to fire. Hit-and-run movement during a reload now requires a shot at the current opponent.
- Solo + Multiplayer — Units reconsider repeated stops sooner. Vehicles can move clear of a tile edge to recover a blocked route.
- Solo + Multiplayer — Zod makes better use of its opening squads, claims reachable neutral guns and coordinates firing positions during a siege.
- Solo + Multiplayer — Zod squads give enemy tanks a wider berth and can call on nearby armor for cover. Forts can train an Electrobot to stop a pursuit when the unit roster allows it.
- Game Analysis — Highlighting a unit or an area in a Debug report shows the available recorded paths.
- Multiplayer — Open private messages from the PvP alert panel. The chat keeps keyboard focus during refreshes.

## OpenZ-VK 1.7.7 (25 Dec 2026)

- Solo + Multiplayer — Zod sends reinforcements to attack the last fort sooner and spends less time regrouping. Wounded tanks avoid gun positions they cannot reach in time to fire.
- Solo + Multiplayer — AI 2026 clears blocked approaches to nearby flags. Unsupported infantry can pull back before tanks surround them, and squads under fire can fight back on the way to distant equipment.
- Solo + Multiplayer — Mixed robot selections no longer shoot a grenade crate when a squad can collect it. The classic Mobile Missile saves its salvo for your selected target as it comes into range.
- Solo + Multiplayer — A finished cannon waits for a free slot in a full zone before production moves on to the next unit.
- Analysis — Generate replay comments with a ChatGPT or Claude subscription. On Windows, the Claude option uses your local Claude Code installation.
- Music — Adaptive music can change intensity every two bars.

## OpenZ-VK 1.7.6 (24 Dec 2026)

- Map Balancing loads reviewed layouts on 49 maps authored for 1v1, covering 150 variants. The layouts balance starting squads, fort turrets and access to neutral equipment. Apply Individual Adjustments and Head Start separately where available.
- AI 2026 can retreat away from two threats on a shared route when changing targets would send the unit back toward danger.
- Debug reports show whether a reviewed opening was applied.

## OpenZ-VK 1.7.5 (24 Dec 2026)

- Team Rings stay visible during tactical pause. The rings compensate for the pause effect so team colours remain distinct as time slows, stops and resumes.
- Zod can take a nearby undefended flag before boarding equipment or chasing an enemy. A safe stop along a capture route keeps the original destination queued.
- Zod regroups outmatched robots before they enter enemy range and coordinates tanks against exposed fort guns. Tanks can fire at a hostile factory from safety even when they have time for only a few shots.
- The Windows download excludes 36 retired AI Maps and their minimaps. Recordings on those maps can no longer be played.
- AI 2026 tanks limit their reverse move to the reload period so a brief retreat no longer sends the whole group across the map.

## OpenZ-VK 1.7.4 (24 Dec 2026)

- Team Rings — Show each visible robot, vehicle and cannon in its team colour, including the 1.7 units. Neutral units have dashed grey rings. Update the marker when crews disembark or ownership changes and reset sizes on map changes.

## OpenZ-VK 1.7.3 (23 Dec 2026)

- Game options — Restore Stroke alongside Off, OpenZ Dots and VK Dots. Border Size scales both dot styles from 1x to 2x in quarter steps.
- Solo missions — Open AI Help from the bottom bar to manage idle units and production before capture. Selected units show assisted orders in green. Switch music modes beside HQ or in the sound settings.
- Lobbies — Choose any of the 20 numbered OpenZ levels, filter AI Maps by source and world, and turn pages with the mouse wheel. Individual Adjustments opens directly on the player list. Hover over AI Help options for details. Radar cards use larger examples.
- Recording — Video controls stay in matches. The campaign selector remains accessible on both sides.
- Replay and Analysis — Units and Orders open by default. Zooming with Units closed shows the minimap. The Main Menu button is yellow. Retired campaign conversions remain available for recorded matches.
- Unit Editor — Place the hovercraft, General Bike and both light tank models. The stats lists include the new vehicles.

## OpenZ-VK 1.7.2 (23 Dec 2026)

- Options — Volume sliders stay inside the Main tab. On compact screens, clicking a nearby setting no longer changes scroll speed.
- Solo — AI map categories stay clear of the map cards, even in a group with only one map.
- Multiplayer — The TCP/IP lobby shows the full list of available OpenZ maps beside the preview.
- Replay Analysis — Display > Orders follows the selected units. Clear the selection to hide their routes. Flags stay on the map and no longer appear in the Units list.
- Unit Editor — Compare burst duration and cooldown in the stats table. Long unit names have more room beside their counts.

## OpenZ-VK 1.7.1 (23 Dec 2026)

- Solo — Play the full OpenZ 1.7 campaign with its story scenes and music. The final three campaign missions use their original story layouts. Balanced versions remain available in local Skirmish and multiplayer.
- Solo + Multiplayer — Use Hovercraft to cross water. The General Bike appears on maps that provide it. Check the allowed units before starting a match. The 1996 preset excludes both vehicles.
- Solo + Multiplayer — A squad or vehicle ordered to a flag can capture it from up to one tile away when the approach is clear and uncontested. Passing units still need to touch the flag. A crane driver must finish repairs before leaving and needs one second to reach the ground.
- Solo + Multiplayer — Units route around parked vehicles. AI squads can leave abandoned fights, resume stalled retreats and collect equipment on the way to their objective. Vehicles no longer crush solid obstacles meant to block them.
- Options — Search settings in the main menu or during a pause. Press Ctrl+F, enter a word and use the arrows to move between matches. Use one flag size setting across the game.
- Replay Games — Watch compatible earlier recordings, including matches on retired maps. Custom maps can use their original layout when saved starting choices have changed and the recorded map still matches.
- Multiplayer — Update together before joining a match. The new rules require compatible 1.7 clients. Direct messages remain available across versions.
- Installer — The development installer can prepare the new campaign movies and recording tools when you set up the Unity project.

## OpenZ-VK 1.6.51 (23 Dec 2026)

- Multiplayer — Find Players keeps direct messages available across game versions. Match compatibility and lobby access are checked separately when you join. Update together to play with the revised match rules.
- Multiplayer — Matches require the same release series and compatible rules, units and maps. For example, 1.6.x and 1.7.x cannot join each other's games.
- Solo + Multiplayer — AI 2026 better coordinates fort assaults, covers allies in danger and weighs enemy arrival times when assigning units to contested flags and equipment.
- Solo + Multiplayer — When the corresponding AI production rules are enabled, the AI can replace or cancel a factory build before an imminent enemy capture.
- Solo + Multiplayer — Match setup and diagnostics distinguish map-wide starting balance from adjustments for individual players.
- Solo + Multiplayer — On SM08, Map Balancing repositions neutral equipment and a flag to account for the longer routes around the lava channels.
- Map Generator — Map draws have a fallback layout when the generator cannot complete a slot.

## OpenZ-VK 1.6.50 (22 Dec 2026)

- Solo + Multiplayer — Each planet now opens with a 30-second introduction. It leads into Mobilization or gives way to combat music if fighting starts early.
- Solo + Multiplayer — The revised soundtrack covers all five planets and all eight intensity levels. Desert moves directly into and out of its fort themes.
- Solo + Multiplayer — The score builds in steps as enemies approach, shots land and fighting spreads. Larger battles hold their theme for a full phrase. Brief lulls ease the music down gradually so it changes less abruptly during a fight.
- Solo + Multiplayer — Choose OpenZ music in the audio settings to keep the original soundtrack.

## OpenZ-VK 1.6.49 (21 Dec 2026)

- Multiplayer — Disabling spectator access warns the host when ghosts are already in the lobby.
- Game Analysis — Unit movement is smoother, units follow bridge decks, and Stats charts each player's military situation.
- Game Analysis — Add unit and area highlights to comments. Import AI commentary from a web review or generate it with your configured API provider.
- Replay Games — Sort and filter recordings, rename them with the pencil, and select multiple rows with Ctrl or Shift.

## OpenZ-VK 1.6.48 (21 Dec 2026)

- Replay Games — Follow units in 3D with smoother movement between recorded positions. Enable Idle Units to see blinking white rings after more than 10 seconds without orders. Hover over the unit list to read help beside the panel.
- Game Analysis — New recordings show what each factory or fort is building and how long it has left. Review time lost to cancelled builds, inspect attack ranges and carry more match details into HTML exports.
- Multiplayer — Set spectator access in Players. In team games, hover over All for One to see how losing a fort affects allies. Find Friendly Fire under Unit Behavior. Use the same version as your opponents.
- Solo + Multiplayer — Compare illustrated radar settings. In Skirmish and Multiplayer, set Map Balancing below Opening Orders. Switching it off keeps individual player adjustments on supported maps.
- Map Generator — Maximizing a held map shows progress while the 3D preview loads. In Examine, choose Off, OpenZ Dots or VK Dots for territory borders. Previous Stroke selections use VK Dots.
- Recording settings — New installations enable Debug and share every match by default. Existing choices are preserved. Review sharing under Options > Replays. Automatic recording history keeps the latest 100 matches and protects pending uploads.

## OpenZ-VK 1.6.47 (21 Dec 2026)

- Multiplayer — Create public or private games from Find Players, filter chat by selected players, and invite players from the lobby.
- Solo + Multiplayer — Shared lobby tabs separate match rules, radar, unit behavior, fort defense and allowed units. Larger 3D map previews show territory boundaries.
- Map Generator — Generated maps start with maximum factory tech. Fort defenses respect the selected factory tech cap.
- Replay Analysis — Review playback with a clearer speed control, expanded help and a replay tutorial. Export instructions explain how to bring AI commentary back into the replay library.
- Installer — Confirm the game folder before choosing a release. The installer stages and verifies the replacement in that folder.

## OpenZ-VK 1.6.46 (21 Dec 2026)

- Multiplayer — Search for TCP/IP games on your local network or enter the host IP and port. Find Players keeps timestamped conversations and makes lobby invitations easier to follow.
- Solo + Multiplayer — Map Balancing starts off in local Skirmish and Solo with AI 1996 and on in Multiplayer and Solo with AI 2026. Existing choices take priority.
- Solo + Multiplayer — AI 2026 can regroup a squad when a follower stands on a grenade crate that only the leader can pick up. Fort defense takes account of squad members still ordered to enter.
- Map Generator — When map dimensions are left open, the generator can try wider banks to fit mixed crossings. Jungle maps keep a strip of dry ground between new marsh branches and the main crossing.
- Installer — Choose which installation to update when several are found. Open the Unit Editor directly after installation.

- Options — Open Replays to compare recording and sharing choices and see estimated storage per minute for each recording rate. Debug reports let you review up to 30 seconds before the incident.
- Replay Games — Choose 24, 30 or 60 FPS for new REC recordings. The player shows the recording rate. This setting leaves match analysis and Debug rewind unchanged.
- Replay Games — Analysis opens on a larger map with sharper terrain, smaller labels and distinct fort icons. Compare unit and flag counts as the match plays. The opening overlay estimates which flags were disputed and which team had a head start.
- Replay Games — Jump to flag captures, fort breaches, eliminations and match results in Highlights. Select a unit to follow its route. Layers, commentary and export tools stay out of the way until opened.
- Unit Editor — Surge no longer plays while the editor loads. Adaptive battle music stays off in the playground.

## OpenZ-VK 1.6.45 (20 Dec 2026)

- Solo + Multiplayer — Opening Orders defaults to the full planning period for new choices. Skirmish and hosted games remember their own setting.
- Solo + Multiplayer — AI 2026 improves flag assignments around imminent factory production and attempts to avoid grenades falling from destroyed crates.
- Game Analysis — Recordings include a local player identifier to help distinguish recording seats during review.

## OpenZ-VK 1.6.44 (19 Dec 2026)

- Replay Games — Open Analysis to review a full tactical recording, export it as a standalone HTML replay, and import optional AI commentary.
- Game Analysis — Choose local recording or use Debug to share reports. With both recording and Debug enabled, matches are sent automatically. Both start enabled for new preview players, and saved choices take priority.
- Solo + Multiplayer — AI 2026 now protects a unit making a winning fort entry and considers whether squad members would enter cannon range when moving to bombard a target.
- Solo + Multiplayer — Adaptive music transitions have been adjusted for cutscenes, elimination and the end of a match.
- Solo — Fort turret replacement defaults to on when there is no saved choice.
- Installer — Switch between stable and preview builds, verify or repair installed files, and install from the published Windows ZIPs when needed.

## OpenZ-VK 1.6.43 (18 Dec 2026)

- Solo + Multiplayer — Opening balance compares travel time to neutral equipment. It keeps existing pickups and can move or add equipment to reduce an advantage. Skirmish and multiplayer rooms can fill gaps in starting units and fort guns while respecting custom loadouts.
- Solo + Multiplayer — Player Balancing now starts on in Skirmish, Multiplayer and Solo with AI 2026. Solo with AI 1996 starts off. Saved choices take priority.
- Solo — Head Start works with all four AI 2026 levels after switching from AI 1996 Mayhem.
- Solo + Multiplayer — AI 2026 can break off a chase when an opponent fires while backing out of reach. Skilled and Zod remember that opponent and consider firing support and room to maneuver before another pursuit. Opening squads can cover nearby crews and attackers coordinate volleys against fortified gates.
- Solo + Multiplayer — Squads can board equipment with the first eligible member under AI 2026 rules. Units that choose to blast through rocks stick to that route.
- Multiplayer — Map cards show playable slots. The lobby now applies the host's saved Player Balancing choice even when every other battle rule uses its default.
- Map Generator — Setup examples follow the selected planet. Each reel stops as soon as its map is ready. After 90 seconds, unfinished reels show RE-SPIN. Hold the maps you like before spinning again.
- Debug Mode — Reports show upload progress in menus. Incident screenshots during gun placement capture the live placement view.

## OpenZ-VK 1.6.42 (18 Dec 2026)

- Solo + Multiplayer — Adaptive music follows the intensity of battle and shifts into distinct fort attack and defense arrangements. This preview includes the eight updated Desert tracks and their fort transitions. The audio settings retain the OpenZ soundtrack option.
- Solo — The loading track continues through long loads until the battlefield or Unit Editor appears.
- Solo + Multiplayer — AI 2026 scouts openings under fog, coordinates firing lanes and flag approaches, and reconsiders fights when support arrives or a retreat becomes safer. Fort attackers choose entry lanes and defenders respond to the immediate danger.
- Solo + Multiplayer — Improved movement and routing around bridges, wrecks and obstacles. Units reconsider crossings as bridges collapse or reopen, and nearby allies have more room to maneuver.
- AI Maps — Updated terrain, water and bridge presentation across converted planets. Map Generator lays out fronts, ridges, marshes and rocks with access routes in mind.
- Solo + Multiplayer — Updated Replay Games and Debug recording, including timeline playback and handling of saved reports.
- Multiplayer — Use the same build when playing online. This preview uses an updated match rules revision.

## OpenZ-VK 1.6.14 (11 Dec 2026)

- Solo + Multiplayer — Zod considers incoming reinforcements before continuing an unsupported flag advance. Skilled and Zod can resume combat during a withdrawal when nearby support makes the exchange favorable.
- Solo + Multiplayer — AI 2026 can use the 1996 movement boost to close on a longer-range attacker, then resume its attack. Coordinated groups can maintain their firing lanes when a unit dodges incoming fire.
- Solo + Multiplayer — AI 2026 can approach a target along separate firing lanes to avoid sharing a shell impact. Short-range units try to enter hostile range together, with robots and cheaper vehicles taking the lead. Units already using hit-and-run keep their maneuvers.
- Solo + Multiplayer — When enemies approach together, bots consider the value and firing threat of a target as well as whether they can finish it. A damaged Heavy Tank can take priority over a healthy Medium Tank.
- Solo + Multiplayer — AI 2026 can move away while reloading to keep a range advantage, and Zod can try to separate converging pursuers before engaging them.
- AI Maps — Refined ice and water rendering on converted Arctic maps.
- AI Maps — Converted Arctic maps now use the V6 presentation by default, with refreshed map previews.
- Multiplayer — Find Players is unavailable in this development preview. Online Games invitation links and TCP/IP remain available.

## OpenZ-VK 1.6.13 (11 Dec 2026)

- Solo + Multiplayer — Howitzer imprecision uses the labels Off, Low, Medium and High. Existing choices keep their corresponding spread.
- AI Maps — Desert eagles and City gulls fly over converted maps. Jungle, City and Volcanic maps have their own ambient sounds, and City maps get nighttime storms when weather is enabled.
- AI Maps — Rope bridges in Jungle maps sway under vehicles. City maps in Maps Portfolio gain animated drains along suitable banks when opened.

## OpenZ-VK 1.6.12 (11 Dec 2026)

- Solo + Multiplayer — Player Balancing starts off. Enable it to balance starting equipment and eligible AI starting forces, and to apply configured player adjustments in supported lobbies. Switch it off to keep the map's original neutral equipment and suspend those adjustments.
- Solo — Match Start groups the opening settings. The Debug tab contains automatic recording and the Debug replay setting.
- Multiplayer — Production rules and Player Balancing have separate lobby tabs. Skirmish and online rooms group match and combat settings separately within Battle Rules.
- AI Maps — The experimental Arctic V6 preview adds ice coverage and winter scenery to converted Arctic maps.
- Solo + Multiplayer — After the opening, AI 2026 looks for flags it can take and leave safely, keeps viable fights, and compares nearby captures, threatened factories and opportunities to finish the game. It considers whether an enemy can respond before it commits to a building attack.
- Solo + Multiplayer — AI 2026 distinguishes a confirmed move on a flag from an enemy merely passing nearby. When Zod expects to lose the flag, it can cancel the current build and queue just before capture. Bots are also more selective about reopening bridges and sending units to intercept stronger forces.
- Solo + Multiplayer — With line of sight enabled, bots can shoot through a destructible obstruction by first clearing it, or wait if the enemy's incoming shot will open the line first.
- Solo + Multiplayer — With 1996 movement speed enabled, a robot leaving its squad to claim a nearby flag or empty gun can reach it faster.
- Solo — Choose the computer difficulty on the battlefield selection screen.
- Multiplayer — Find Players is unavailable in this development preview. Online Games invitation links and TCP/IP remain available.

## OpenZ-VK 1.6.11 (11 Dec 2026)

- Solo — Play The Wall in the campaign and local Skirmish. Units leave trails in the snow and must deal with ice and cold water. The OpenZ 1.6 update also brings repair bay and night presentation improvements.
- Replay Games — Ordinary recordings capture camera movement and unit poses at up to 30 FPS. Seeking restores unit poses and shows shots, projectiles and impacts around the selected moment. Some effects use a simplified display while paused or seeking.
- Multiplayer — In Replay Games, follow the camera, cursor and selection of guests who record and share their perspective with the host. The host records one battlefield. Guest REC saves the player's own perspective.
- Debug Mode — Review the last minute at up to 15 FPS with fewer poses per unit for smaller reports. Open the recorded dashcam from the new Debug ZIP in Replay Games. Reports continue to include the incident screenshot, highlights and diagnostic logs.
- Debug Mode — Turn off Debug Replay Recording next to the automatic Debug setting to submit reports with diagnostic logs and the incident screenshot. Replay recording starts enabled.
- Solo + Multiplayer — Choose 1996 or OpenZ fort defenses and set Howitzer scatter from Off to Very High. The thermal FPS cap is optional.

## OpenZ-VK 1.6.10 (11 Dec 2026)

- Map selection — Solo, Skirmish and Multiplayer offer one version of each campaign map. Rebalanced AI Maps take priority where available. Player Balancing remains available in the lobby.

## OpenZ-VK 1.6.9 (10 Dec 2026)

- Map Generator — Changing Map Size shows an example of that size in the selected biome.

## OpenZ-VK 1.6.8 (10 Dec 2026)

- Solo + Multiplayer — AI 2026 keeps its hit-and-run target during repositioning. Zod can isolate the leading pursuer, finish the duel, and reassess the enemies still approaching. Damaged units can use hit and run when the exchange is survivable.

## OpenZ-VK 1.6.7 (10 Dec 2026)

- Solo + Multiplayer — AI 2026 looks for safer withdrawal routes, avoids dead ends, and can regroup with nearby allies before counterattacking. Units that come under fire switch from withdrawal to combat and can still use tactical hit-and-run movement.
- Solo + Multiplayer — AI 2026 limits permanent fort guards, reallocates them to recover nearby territory, and prioritizes stronger entrance turrets when replacements are allowed.
- Solo + Multiplayer — Zod uses a two-minute opening plan for contested captures and neutral equipment, and coordinates later fort attacks when its alliance has a decisive lead.

## OpenZ-VK 1.6.5 (10 Dec 2026)

- Solo + Multiplayer — In Options → Game → Territory Borders, choose Off, the OpenZ 1.6 dots, the fork's outlined x2 dots, or Stroke.

## OpenZ-VK 1.5.306 (8 Dec 2026)

- Solo + Multiplayer — Try three optional AI 2026 previews in Gaming Options. Tactical groups coordinate attacks and regrouping, grenade crate tactics consider explosions, and threat anticipation responds to visible approaching enemies.
- Replay Games — Replay storage and playback have been updated to support more compact recordings and Debug reports.
- Solo + Multiplayer — Rally routes appear in green on the battlefield and minimap.
- Multiplayer — Use matching builds to play online with the updated battle rules.
## OpenZ-VK 1.5.305 (8 Dec 2026)

- Solo + Multiplayer — The optional 1996 movement rule lets a unit move faster after being targeted by enemy fire. Give it a new move order to use the boost. The unit pauses automatic fire while the boost is active. The setting is available in Solo Gaming Options and in the host's battle rules.
- Solo — Set an opening-orders timer in Gaming Options to queue commands before the battle starts. The countdown begins after the briefing and opening sequence.
- Solo + Multiplayer — Turn off Hover Sounds in Options → Main to mute battlefield and interface rollover sounds during a match.
- Multiplayer — Use matching builds to play online with the updated battle rules.

## OpenZ-VK 1.5.303 (7 Dec 2026)

- Solo + Multiplayer — AI 2026 weighs flag defense and recapture against the cover available on its other fronts and incoming reinforcements. Zod can prioritize a factory flag when a valuable enemy build can still be inherited.

## OpenZ-VK 1.5.302 (7 Dec 2026)

- Solo + Multiplayer — AI 2026 gives threatened factories more cover as units near completion, with more weight for units that take longer to build. A defender that arrives late can still help recover a lost flag.

## OpenZ-VK 1.5.301 (7 Dec 2026)

- Solo + Multiplayer — AI 2026 can hand off flag captures to a unit passing closer when it can reach the flag safely and sooner.
- Solo + Multiplayer — AI 2026 can keep a unit covering a threatened friendly flag and release it when the opponent turns away. Infantry can support an allied tank already engaging an enemy tank.

## OpenZ-VK 1.5.300 (7 Dec 2026)

- PvP status is available from the main menu, during local Solo and Skirmish matches, in replay playback, and on local match results. Opening it during a local match or replay pauses play and gives the panel its own space beside the game view.
- Multiplayer replays show the recorded participants in the spectator controls. Camera follow is available for the recorded viewpoint.

## OpenZ-VK 1.5.299 (7 Dec 2026)

- Map Generator — Each reel keeps spinning while it waits for a map. Results appear one at a time, even when several maps are ready together.

## OpenZ-VK 1.5.298 (7 Dec 2026)

- Map Generator — Choose fort turrets and starting vehicles in two four-slot galleries. Equipment is placed automatically for both teams. New maps start with a Howitzer and a Missile Cannon on each fort and empty vehicle slots.
- Map Generator — Map Setup shows fixed examples, including for each specialty. Reference maps use the multiplayer map gallery. Skirmish opened from the generator returns to it.
- Map Generator — Reels keep spinning while candidates are pending. Ready maps can be held, setup can be edited during a draw, and the draw ends if the search takes too long.

## OpenZ-VK 1.5.296 (6 Dec 2026)

- Solo + Multiplayer — In solo and Skirmish, AI 2026 can reposition to isolate an opponent and keep firing during a withdrawal when the unit supports moving fire. Zod searches more angles, while Skilled and Alright use shorter searches.
- Solo — AI 2026 can also look for a safe way to close in on a wounded opponent.
- Multiplayer — Use battlefield chat during a match and rename bots in hosted Skirmish lobbies.
- Replay Games — Debug review labels marked areas separately from marked points.
- Solo + Multiplayer — The Pyro Tank has updated barrel materials and firing effects.
- Controls — A default production shortcut moves from R to F. Saved bindings are preserved.

## OpenZ-VK 1.5.295 (6 Dec 2026)

- Replay Games — A local review inbox separates pending Debug reports from recorded matches. Replay IDs and report IDs can be copied for discussion, and reports can open their embedded incident replay or screenshot.
- Solo — AI 2026 coordinates attacks on defended forts, looks for safer flag approaches, and weighs incoming fire before committing to a fight.
- Multiplayer — Find Players can recover after a lost connection, private lobby invitations can be retried, and the lobby follows host setup changes more smoothly.
- Solo + Multiplayer — Debug review shows recorded unit appearance, orders, health and attack range. Fixed and dismissed reports are kept out of the replay list.
- Solo + Multiplayer — Cannons can be placed on valid dry ground inside their factory zone even when it has no land connection to the factory.

## OpenZ-VK 1.5.287 (6 Dec 2026)

- Multiplayer — Find Players is available in the Windows development downloads. Browse public games, message compatible players, and choose whom to invite directly from a public or private Find Players lobby. Public games can also share an invitation link, and hosts can create an unlisted game for people with the link.
- Multiplayer — Private Find Players lobbies are visible to invited players who accept the invitation. Choose whether to allow Ghost spectators before opening a lobby.
- Multiplayer — Availability can stay on, be set manually, or be limited to Find Players and multiplayer lobbies. You can resume a Solo or Skirmish game that you put on hold while browsing Find Players.
- Replay Games — New Solo and local Skirmish recordings keep production menus and the factory list open for their recorded real-time duration in Ghost view. The minimap stays visible alongside production menus during replays.
- Solo + Multiplayer — The Pyro Tank takes 4 min 40 s to build at base speed. The lobby accounts for its production time when comparing multiplayer builds.
- Solo + Multiplayer — Debug Reports show unit intentions during review and preserve the match pause while you work on the report. Buildings without a rally point are easier to spot in the Factories list.

## OpenZ-VK 1.5.286 (5 Dec 2026)

- Multiplayer — The lobby identifies version and content differences before a match starts and explains when a player needs to update.
- Solo — AI 2026 uses isolated matchups to choose engagements and judges active fights by current battlefield conditions. Skilled and ZOD can plan hit-and-run attacks. ZOD accounts for incoming shells when choosing an escape route and can return fire when it cannot retreat safely.
- Solo + Multiplayer — Updated Pyro Tank and Heavy 1996 artwork. The Pyro Tank has the same hull health as the Medium Tank and a shorter attack range than in the previous pre-release.
- Solo + Multiplayer — Per-player balancing is disabled on original OpenZ maps. When you opt in to submit a Debug Report, queued reports can also be sent from the main menu.
- Map Generator — Setup examples illustrate the selected options, drawn maps appear as they finish, and sparse rock placement leaves paved roads clear. Observe remembers its camera and display settings.

## OpenZ-VK 1.5.257 (5 Dec 2026)

- Solo + Multiplayer — While Debug Mode is on, press Tab twice to rewind up to 60 seconds of battlefield activity. Highlight the relevant units and areas and describe the issue. Each saved report creates one ZIP, and Debug Mode stays on after you save or cancel.
- Solo + Multiplayer — The first Debug Mode activation explains how recording and sharing work. The first Debug Report on an installation explains playback, selection and highlights.
- Solo — In solo and local Skirmish, temporarily hide fog caused by losing radar while you review a Debug Report.
- Solo — AI 2026 groups keep moving toward usable firing positions when attacking a defended fort. They account for whether help can arrive in time when a Pyro Tank attacks and pulls back.

## OpenZ-VK 1.5.256 (5 Dec 2026)

- Solo + Multiplayer — In the Factories list (B), a crossed-out pin beside the timer shows which buildings have no rally point.
- Solo + Multiplayer — The Pyro Tank now takes 5 min 41 s to build at base speed, halfway between the Heavy Tank and the MSLR.
- Solo + Multiplayer — In the Debug Report, double-click a unit to add or remove its highlight, Shift-click to inspect several units, and drag with the left mouse button to draw an area. Right-click an area's number to remove it. The report lists each gesture.
- Solo + Multiplayer — Improved unit rendering when jumping to an earlier moment in the Debug Report.
- Solo + Multiplayer — Saving or canceling a Debug Report turns off Debug Mode and clears the live intention labels when play resumes.
- Multiplayer — Find Players explains PvP availability when you hover over its status button, shows the remaining places in a group invitation, and clears expired listings.
- Solo — ZOD keeps advancing during attacks on defended forts.
- Map Generator — Maps with linked islands leave more room around nearby forts and keep vehicle parks clear of the bridge approaches.

## OpenZ-VK 1.5.255 (4 Dec 2026)

- Map Generator — Set the planet, size, fort spacing, routes and bridges on one screen. Choose a specialty such as car parks with neutral vehicles, repairable crossings, island outposts or factory complexes.
- Map Generator — Use a random or saved seed to draw five maps, optionally inspired by an existing map. Edit the settings and redraw open slots while keeping the maps you held.

## OpenZ-VK 1.5.254 (4 Dec 2026)

- Multiplayer — Find Players can use Epic Online Services to look for compatible players and public games. Choose when you appear online and which alerts you see while playing Solo or Skirmish. Invite a group, send direct messages, or wait for a seat in a full game. Hosts can choose whether ghosts may join a game in progress. The existing multiplayer lobby is still available.

## OpenZ-VK 1.5.253 (4 Dec 2026)

- Solo and local Skirmish — The ZOD portrait now fills the height of the loading screen. When a ZOD illustration appears on the victory or defeat screen, it lines up with the match results and the two are centered together. Win after eliminating a ZOD bot yourself, or get eliminated directly by ZOD, to see a special line on the result screen.

## OpenZ-VK 1.5.252 (4 Dec 2026)

- Solo + Multiplayer — After backing away from snipers, Zod keeps vehicles that cannot escape their pursuit from driving straight back into their fire.

## OpenZ-VK 1.5.250 (4 Dec 2026)

- Solo + Multiplayer — Zod updates its reinforcement plans when a factory switches production, so later factories react to what is still being built.

## OpenZ-VK 1.5.249 (4 Dec 2026)

- Solo + Multiplayer — Zod can redirect a unit to a closer objective when another squad has already captured its assigned flag.

## OpenZ-VK 1.5.247 (4 Dec 2026)

- Solo + Multiplayer — Zod preserves an effective unit already in production when switching would delay its next reinforcement.

## OpenZ-VK 1.5.246 (4 Dec 2026)

- Solo + Multiplayer — Zod can rush the enemy fort, divert its guards or start a siege as soon as it sees a viable opportunity.

## OpenZ-VK 1.5.245 (4 Dec 2026)

- Solo + Multiplayer — After the initial captures, Zod gives more weight to factory territories when choosing where to expand.

## OpenZ-VK 1.5.244 (4 Dec 2026)

- Multiplayer — Try the optional Find Players preview on one computer. Browse local games, invite players, send messages, and switch between Find Players and a paused Solo or Skirmish game. Use the existing lobby for online play.

## OpenZ-VK 1.5.242 (4 Dec 2026)

- Solo + Multiplayer — Zod can build a faster first vehicle at its fort when the enemy already fields a stronger mobile force.

## OpenZ-VK 1.5.239 (4 Dec 2026)

- Solo + Multiplayer — Zod uses the effective firing lines of deployed cannons when deciding which fort approaches still need protection.

## OpenZ-VK 1.5.230 (4 Dec 2026)

- Solo + Multiplayer — Zod rechecks advances that expose a vehicle crew to concentrated fire.

## OpenZ-VK 1.5.225 (4 Dec 2026)

- Solo + Multiplayer — Zod rechecks repair routes when an enemy is pursuing the damaged unit and can divert it or return fire.

## OpenZ-VK 1.5.224 (4 Dec 2026)

- Solo + Multiplayer — Zod places cannons where obstacles leave more of their firing range usable while keeping the local objective covered.
- Solo + Multiplayer — Zod chooses fort defenses according to the available technology, expected attackers and usable firing range.

## OpenZ-VK 1.5.219 (4 Dec 2026)

- Solo + Multiplayer — Zod prioritizes mobile combat units at factories and deploys their stored guns where they can protect a flag.

## OpenZ-VK 1.5.218 (4 Dec 2026)

- Solo + Multiplayer — Zod can send covering fire before an advancing unit enters a losing fight.

## OpenZ-VK 1.5.215 (4 Dec 2026)

- Solo + Multiplayer — Zod can use Electrobots to immobilize opponents that they can reach safely and outrange.

## OpenZ-VK 1.5.206 (4 Dec 2026)

- Solo + Multiplayer — Zod can reinforce a threatened production territory earlier and regroup units from unsafe capture attempts.

## OpenZ-VK 1.5.205 (4 Dec 2026)

- Solo + Multiplayer — Zod distinguishes a committed flag capture from an enemy manoeuvring nearby before stopping production.

## OpenZ-VK 1.5.204 (4 Dec 2026)

- Solo + Multiplayer — With enough starting units to contest early objectives, Zod can commit its fort to an advanced vehicle or a turret.

## OpenZ-VK 1.5.203 (4 Dec 2026)

- Solo + Multiplayer — Zod waits until an enemy is about to touch a flag before cancelling production in its territory.

## OpenZ-VK 1.5.202 (4 Dec 2026)

- Solo + Multiplayer — Zod gives ongoing production more time to finish. Its fort can open with a defensive turret when the starting army can cover the first captures.

## OpenZ-VK 1.5.201 (4 Dec 2026)

- Solo + Multiplayer — Zod can intercept attackers at the edge of its fort territory and place turrets to cover the exposed approach.

## OpenZ-VK 1.5.200 (4 Dec 2026)

- Solo + Multiplayer — Zod starts intercepting a visible attempt to enter its fort earlier, including when the attacker briefly dodges.

## OpenZ-VK 1.5.199 (4 Dec 2026)

- Solo + Multiplayer — Zod considers several incoming enemy unit types and favors reinforcements that fill gaps on the front.

## OpenZ-VK 1.5.198 (4 Dec 2026)

- Solo + Multiplayer — When Zod has a strong lead, it brings more units forward for a siege and keeps firing from safe positions while they assemble.

## OpenZ-VK 1.5.197 (4 Dec 2026)

- Solo + Multiplayer — Zod waits for covering fire before entering contested ground and calls for help when reinforcements can arrive in time to change the fight. It looks for a new escape route when a retreat stalls and can return fire when it is trapped.

## OpenZ-VK 1.5.196 (4 Dec 2026)

- Solo + Multiplayer — Zod uses the units approaching a flag to choose defenders that can cover it together. Unsupported infantry can pause a capture when an enemy tank is about to reach it.

## OpenZ-VK 1.5.195 (4 Dec 2026)

- Solo + Multiplayer — Zod uses measured matchups and expected enemy reinforcements when choosing what to build. It can queue a counter or switch the active build when the counter is needed sooner.
- Solo + Multiplayer — Zod favors stronger options over Grunts, Jeeps and Gatlings. It can still build Grunts to crew accessible neutral vehicles when the opening calls for extra capturers.

## OpenZ-VK 1.5.194 (3 Dec 2026)

- Solo + Multiplayer — Zod considers the risk to exposed vehicle crews when deciding whether to send a vehicle through enemy rifle fire.

## OpenZ-VK 1.5.193 (3 Dec 2026)

- Solo + Multiplayer — Zod uses measured unit matchups to choose fights. Health, nearby support, grenades and enemies engaged elsewhere can change its decision.
- Solo + Multiplayer — Zod can send squads to collect grenades before the early fights and gives more weight to reinforcements that can arrive quickly.

## OpenZ-VK 1.5.192 (3 Dec 2026)

- Solo + Multiplayer — Zod anticipates reinforcements from enemy factories and positions units to cover threatened production flags before an attack arrives. Skilled estimates reinforcements from the units it sees leaving factories.
- Solo + Multiplayer — Zod can shell a factory to delay a dangerous unit when a capture or local fight offers no better use for the shooter.
- Solo + Multiplayer — AI 2026 compares how quickly opponents can enter its fort or destroy it with their combined fire. Zod can cover the entrance and counterattack a vulnerable bombardment force at the same time.

## OpenZ-VK 1.5.191 (3 Dec 2026)

- Solo + Multiplayer — AI 2026 uses less processing time to evaluate firing positions and routes, including when Zod plans a siege.

## OpenZ-VK 1.5.190 (3 Dec 2026)

- Maps Portfolio — The minimap draw has slot-machine sounds when the reels start, roll and stop. Hold and release a map to hear distinct clicks, or use Spin Again to hear the reels start up again.

## OpenZ-VK 1.5.189 (3 Dec 2026)

- Solo + Multiplayer — Zod can commit a larger siege force when ahead, clear defenders and try a different firing position when its approach stalls.
- Solo + Multiplayer — Zod keeps useful fort defense orders longer and can intercept units moving toward a flag that controls production.

## OpenZ-VK 1.5.188 (3 Dec 2026)

- Solo + Multiplayer — AI 2026 compares nearby attacks and captures at every difficulty. Higher difficulties look further ahead and coordinate more units.
- Solo + Multiplayer — Zod can reinforce a losing fight, contest two fronts, and compare a rush at the enemy fort with concentrated fire or clearing its defenses first.
- Solo + Multiplayer — AI 2026 checks whether a factory can finish its unit before a threatened flag falls.

## OpenZ-VK 1.5.187 (3 Dec 2026)

- Solo + Multiplayer — Zod reconsiders nearby captures and attacks as the fight changes. It can switch from shelling a factory to taking its flag, send help to a retreating unit, and rethink a retreat that is failing to gain ground.
- Solo + Multiplayer — Zod compares more combinations of capturers and escorts and adjusts production as the front changes.

## OpenZ-VK 1.5.186 (3 Dec 2026)

- Replay Games — Fixed free-camera input after opening a replay from the library.

## OpenZ-VK 1.5.185 (3 Dec 2026)

- Solo + Multiplayer — Debug area highlights draw a continuous outline at different window sizes. Playback labels fit their controls, and hover help disappears when the pointer leaves a control.

## OpenZ-VK 1.5.184 (3 Dec 2026)

- Solo + Multiplayer — Click Debug beside REC to arm debug capture. Click again to review recent gameplay, or right-click to disarm.

## OpenZ-VK 1.5.183 (3 Dec 2026)

- Solo + Multiplayer — Removed the Wider Howitzer Spread option from all lobbies, including local Skirmish.

## OpenZ-VK 1.5.182 (3 Dec 2026)

- Replay Games — Import several recordings or debug ZIPs at once. The library shows each imported file's format and marks recordings after you open them. Use Back to Replays to return to the same list and choose the next recording.
- Replay Games — Open the incident embedded in a debug ZIP directly from the library.

## OpenZ-VK 1.5.181 (3 Dec 2026)

- Solo + Multiplayer — Debug Mode shows yellow intent text directly over the battlefield, both during play and in the 30-second review.

## OpenZ-VK 1.5.180 (3 Dec 2026)

- Solo + Multiplayer — Debug Mode shows selected units' intentions above their health bars. In the 30-second review, Shift-click to inspect several units and move through the timeline to see when their intentions change. Use Intents to hide or show the labels.

## OpenZ-VK 1.5.179 (3 Dec 2026)

- Solo + Multiplayer — Move the Debug Report by dragging its title. Click units to see their recorded order, and mark units or flat areas directly on the battlefield. The report has Undo, Redo and Clear for highlights.
- Solo + Multiplayer — The incident view preserves the match's lighting and colours. Debug reports are compressed without reducing the captured history and are saved in the game's Debug folder.

## OpenZ-VK 1.5.178 (3 Dec 2026)

- Solo + Multiplayer — Hover over the Debug Mode controls for explanations of the report categories, battlefield highlights, playback, statistics and export options.

## OpenZ-VK 1.5.177 (2 Dec 2026)

- Solo + Multiplayer — After arming Debug Mode, press Tab twice to open a report. Review the capture with Replay Games-style controls, playback speeds from 0.25x to 4x, and territory and unit graphs. The report leaves more of the battlefield visible, with more room to describe what happened and a Maps category for any map.

## OpenZ-VK 1.5.176 (2 Dec 2026)

- Replay Games — Free Cam can pan and zoom while playback is paused, including while a comment is open. Hover over the playback controls for a short explanation in the title row.

## OpenZ-VK 1.5.175 (2 Dec 2026)

- Map Generator — Roads leave more room at the battlefield edge. Bridges cross real rivers or lava with dry approaches, and repair centers leave more room at the entrance.
- Map Generator — Neutral cannons can cover bridge approaches and narrow routes to flags. Rock barriers can slow an opening attack toward a contested objective.
- Maps Portfolio — Generated maps use the rock models of their AI Maps biome. Lava is visible in Observe Map and in new 3D previews.

## OpenZ-VK 1.5.174 (2 Dec 2026)

- Solo + Multiplayer — Removed the misplaced glowing lines beside the Heavy 1996's tracks. Its painted team markings are visible again.

## OpenZ-VK 1.5.173 (2 Dec 2026)

- Solo + Multiplayer — The Heavy 1996 has slightly brighter armor, clean track guards and smaller rear lamp glows. Its larger shell has a deeper cannon report and a much more pronounced impact explosion.

## OpenZ-VK 1.5.172 (2 Dec 2026)

- Map Generator — Open central lanes can have flags facing each other. Rock formations vary by planet, and a neutral howitzer can cover a rock gate when technology allows it.
- Map Generator — Fort placement leaves room for bridge approaches, including in tight layouts.

## OpenZ-VK 1.5.171 (2 Dec 2026)

- Replay Games — Playback controls and Exit Replay appear when you open a recording. Esc closes an open dialog or hides the playback panel. Press Esc with the panel hidden to return to the replay library.
- Replay Games — The pointer stays an arrow while you inspect units.

## OpenZ-VK 1.5.170 (2 Dec 2026)

- Maps Portfolio — Saved map rows have centered text groups and smaller favorite stars.
- Observe Map — Click or drag on the minimap to move the camera. The yellow outline tracks the current view. Adjust flag size and dotted territory borders for the preview.
- Solo — Generated maps offer a mix of unclaimed tanks and guns suited to their factory technology. Changing technology in Maps Portfolio or local Skirmish changes the equipment available to claim.
- Map Generator — New layouts have more paved routes, including on the Sparse setting.
- Map Generator — New layouts place flags on more varied axes, leave space around buildings and offer at least two factory pairs. Rock gates can obstruct paved routes and delay an early rush.

## OpenZ-VK 1.5.169 (2 Dec 2026)

- Solo + Multiplayer — AI 2026 bots can cover important flag captures, use their factories to reinforce contested areas, and weigh fortified approaches before attacking.
- Solo + Multiplayer — Alright, Skilled and Zod can time attacks around enemy production and repairs, including ambushes at exits and captures of occupied repair stations.
- Solo + Multiplayer — Zod can redirect its opening after spotting a stronger enemy force heading for an objective. Skilled and Zod can also spread fire across targets when one already has enough attackers.

## OpenZ-VK 1.5.168 (2 Dec 2026)

- Solo + Multiplayer — Alright bots react faster and can set bridge ambushes, flank tanks, deny captures of abandoned vehicles and coordinate fort attacks. Skilled bots can also spot opportunities for an earlier coordinated fort attack.

## OpenZ-VK 1.5.167 (2 Dec 2026)

- Solo + Multiplayer — Use the Dodging category to flag incidents involving evasive movement, boosts or combat routes. Every Debug report includes the available diagnostic data for all categories.

## OpenZ-VK 1.5.166 (2 Dec 2026)

- Multiplayer — The match ends when the last human player is eliminated. In team games, the alliance with the highest average Attacking Power per surviving bot wins. In free-for-all, the surviving bot with the highest Attacking Power wins.

## OpenZ-VK 1.5.165 (2 Dec 2026)

- Replay Games — The compact playback panel has a single row of controls and a speed slider from 0.25x slow motion to 4x fast-forward. Use Prev Note and Next Note to step through bookmarks and comments in match order.
- Replay Games — Click a unit, drag a selection box or Shift-click to inspect units from any team. Recorded routes and order destinations appear on the map, with a summary of the selected units' orders.

## OpenZ-VK 1.5.164 (2 Dec 2026)

- Replay Games — Show Controls and Exit Replay stay in place when the playback panel is hidden. The camera controls explain that bots have no point of view and identify recordings that only support Free Cam.
- Replay Games — Comments appear in a notification with their replay timestamp.

## OpenZ-VK 1.5.163 (2 Dec 2026)

- Solo + Multiplayer — Press Ctrl+Alt+Up to arm Debug Mode. Use Debug beside REC or press Esc twice to pause and review up to 30 seconds. Bookmark a moment, mark units and areas, inspect routes, and save a shareable bug report.
- Multiplayer — Any participating player with Debug Mode armed can pause the match to prepare a report. Everyone sees who paused, and the pause has no timer.

## OpenZ-VK 1.5.162 (2 Dec 2026)

- Replay Games — Watch with the spectator HUD, including unit counts and Attacking Power. Use Free Cam or follow the recorded camera from the upper-left controls. Move and zoom even while playback is paused, and use Hide Controls or Esc to clear the playback panel.
- Replay Games — Map previews follow the pointer in Recorded Matches. Import opens the Windows file picker.

## OpenZ-VK 1.5.161 (2 Dec 2026)

Replay Games and Map Generator are early proofs of concept for testing and feedback.

- Solo + 1 vs 1 — Open Replay Games from the main menu to watch recorded Solo Play, multiplayer, and Skirmish matches. Rename, import, and export your recordings.
- Replay Games — Pause and drag the timeline, skip unrecorded intervals, add bookmarks and comments, and compare territories and unit counts by team. Watch with Free Cam or choose a reconstructed team view. When the recording contains a camera track, you can also follow the recorder.

## OpenZ-VK 1.5.160 (1 Dec 2026)

- Solo + 1 vs 1 — The Heavy 1996's brake lights stay on the rear lamps when it stops, removing the red streaks beside the tracks. This also applies in Skirmish and multiplayer rooms.

## OpenZ-VK 1.5.159 (1 Dec 2026)

- Solo + 1 vs 1 — The Heavy 1996 has brighter armor and clearer team markings, making it easier to spot on dark terrain. This also applies in Skirmish and multiplayer rooms.

## OpenZ-VK 1.5.158 (1 Dec 2026)

- Solo + 1 vs 1 — The Z 1996 unit preset selects Heavy 1996 by default. The OpenZ unit preset selects the standard Heavy Tank. You can still swap variants in Allowed Units. The same defaults apply in Skirmish and multiplayer rooms.

## OpenZ-VK 1.5.157 (1 Dec 2026)

- Solo — Generate five candidate maps with Map Generator. Keep favorite layouts, preview them in 3D, and play completed maps in local Skirmish.
- Map Generator — Hold any reel while drawing new candidates for the other slots. Each candidate gets a name based on its biome. Expand the selected minimap to see the full layout alongside its legend.
- Maps Portfolio — Rename, export and import layouts. Set each map's default factory technology, fort turrets and starting vehicles.

## OpenZ-VK 1.5.156 (1 Dec 2026)

- Solo + 1 vs 1 — Preview a ground move before clicking. A selection shows one route, and nearby units share it where they can. A selected unit shows its remaining route after the order. The preview and shared group routes have separate controls in the Game options.
- Solo + 1 vs 1 — Right-click open ground twice near the same point within one second to favor a straight approach. Units still route around obstacles.

## OpenZ-VK 1.5.155 (1 Dec 2026)

- Solo + 1 vs 1 — Select Heavy 1996 in Allowed Units to field a single-barrel variant of the Heavy tank. Its one shell delivers the full damage of the standard Heavy's two-shot salvo on the same reload cycle. You can also place and inspect it in the Unit Editor.

## OpenZ-VK 1.5.154 (1 Dec 2026)

- Solo + 1 vs 1 — Units now take road and terrain speed into account on move orders. This also applies to local Skirmish and multiplayer rooms with up to eight players. The remaining route stays on the map while one unit is selected.

## OpenZ-VK 1.5.153 (1 Dec 2026)

- Solo — Try Fastest Routes in the advanced options to take road and terrain speed into account on move orders. The remaining route stays on the map while one unit is selected. The option also applies to local Skirmish.

## OpenZ-VK 1.5.152 (1 Dec 2026)

- All unit thumbnails in Allowed Units and the starting army selector are visible without scrolling.

## OpenZ-VK 1.5.151 (30 Nov 2026)

- Solo + 1 vs 1 — Fort corner turrets and defenders on the ramparts must be fully inside an attacker's weapon range to take direct or splash damage, including from the MSLR 1996 salvo.

## OpenZ-VK 1.5.150 (30 Nov 2026)

- Solo + 1 vs 1 — Ground vehicles can back up on a rearward move order as soon as they can reach an enemy unit with their weapons or an enemy unit can reach them. This applies before the first shot.

## OpenZ-VK 1.5.149 (30 Nov 2026)

- Multiplayer — Create or join a direct TCP/IP game for up to eight players. TCP/IP games use the shared multiplayer lobby, including map and team selection, bots, battle rules and the same loading and in-game menus. The lobby handles players leaving during loading and during a match more reliably.

## OpenZ-VK 1.5.148 (30 Nov 2026)

- Solo + 1 vs 1 — When a ground vehicle is fighting or has just taken enemy fire, a move order behind it makes it back up if that takes less turning.

## OpenZ-VK 1.5.147 (30 Nov 2026)

- Solo + 1 vs 1 + Skirmish — Use REC next to the command bar to start or stop saving a local match recording as the single-player commander or multiplayer host. Recording can resume later in the same match.

## OpenZ-VK 1.5.146 (30 Nov 2026)

- 1 vs 1 + Skirmish — Adjust construction speed for each player and inspect the selected map's fort turrets in Starting Armies.
- Solo + 1 vs 1 — Try the Pyro Tank, with flame bursts and burning ground, and choose the three-rocket MSLR 1996 in Allowed Units.
- Solo + 1 vs 1 — Try the optional smart dodging tank profile, with predictive movement, curves and feints.
- Solo + 1 vs 1 — AI 2026 responds to threats across the battlefield and defends exposed forts more effectively.
- Solo — High scores carry over between versions, with a local backup.
- Unit Editor — Customize Pyro Tank stats and select the MSLR 1996 in scenarios and statistics.
- Solo + 1 vs 1 — Enable team rings in Options to identify unit ownership.

## OpenZ-VK 1.5.145 (30 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank now takes 280 seconds to build before production modifiers.

## OpenZ-VK 1.5.144 (30 Nov 2026)

- Solo, Skirmish and multiplayer: In Options > Game, turn on Team Rings to see who owns each unit. The option is off by default, including in Skirmish.

## OpenZ-VK 1.5.143 (30 Nov 2026)

- Skirmish + multiplayer — Use Player Balancing to speed up or slow down construction for each player. The slider shows an example as you adjust it. Skirmish lists you and the AI bots by name, alongside their fort numbers.

## OpenZ-VK 1.5.142 (30 Nov 2026)

- Solo + 1 vs 1 — Tracked tanks, including the MSLR 1996, turn toward a move order behind them and drive forward with the default combat profile.

## OpenZ-VK 1.5.141 (30 Nov 2026)

- Unit Editor: The Pyro Tank's Custom stats let you change Firing Duration and Cooldown. Set Firing Duration to 0 for continuous fire, or Cooldown to 0 to remove the pause and make the barrels cool instantly when firing stops.
- Solo + 1 vs 1 — The Pyro Tank has 20% less health than the Medium Tank. The barrels heat up while firing and cool according to the selected timing.

## OpenZ-VK 1.5.140 (29 Nov 2026)

- Unit Editor: Select the Pyro Tank in Stats, Balance and the table to view its card or edit its Custom stats. Its damage per second accounts for the cooldown between bursts.

## OpenZ-VK 1.5.139 (29 Nov 2026)

- 1 vs 1 + Skirmish — Starting Armies shows the selected map's original fort turrets. If forts differ, choose a team to inspect its slots. After editing a turret, use **Use Map Turrets** to restore the original layout.

## OpenZ-VK 1.5.138 (29 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank's cannons glow progressively through the five-second firing phase and fade over the three-second cooldown. The glow also follows custom firing and cooldown durations.

## OpenZ-VK 1.5.137 (29 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank now has the same health as the Medium Tank. Its flames deal 25% more direct damage and retain full strength at maximum range while moving. They also leave burning ground at the main target, with the same rules as the Pyros' flames.

## OpenZ-VK 1.5.136 (29 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank's cooldown display follows its firing cycle when custom stats change the timing.

## OpenZ-VK 1.5.135 (29 Nov 2026)

- Fixed the MSLR 1996 rockets appearing as large gray blocks in flight.

## OpenZ-VK 1.5.134 (29 Nov 2026)

- Unit Editor: Select the MSLR 1996 directly in Stats, Balance or the table. Its card explains how the three rockets share the salvo damage and how its flat trajectory affects firing over cover.

## OpenZ-VK 1.5.133 (29 Nov 2026)

- Solo + 1 vs 1 + Skirmish — The cyan MSLR 1996 now has its own production image.

## OpenZ-VK 1.5.132 (29 Nov 2026)

- Solo + 1 vs 1 + Skirmish — The Pyro Tank and MSLR 1996 have new production images and team-colored portraits for all eight forces. The cyan MSLR production image still uses the existing fallback.

## OpenZ-VK 1.5.131 (29 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank now has health halfway between the Medium Tank and the Heavy Tank.

## OpenZ-VK 1.5.130 (29 Nov 2026)

- Solo + 1 vs 1 — AI 2026 watches for attacks around the corners of its fort. Mobile defenders can respond to blind spots while defensive turrets cover the entrance.

## OpenZ-VK 1.5.129 (29 Nov 2026)

- Solo + 1 vs 1 — AI 2026 anticipates threats to its fort. It can keep a strong unit within reach and build a defensive turret when the fort stays exposed.

## OpenZ-VK 1.5.128 (29 Nov 2026)

- Solo + 1 vs 1 — The Pyro Tank deals full damage at maximum range when stationary. Damage still falls off near maximum range while it moves.

## OpenZ-VK 1.5.127 (29 Nov 2026)

- Solo + 1 vs 1 — Fixed the Pyro Tank's missing headlights and rear lights at night.

## OpenZ-VK 1.5.126 (29 Nov 2026)

- Solo + 1 vs 1 — Territory borders at x1 use twice as many points along each edge as x2 and x4.

## OpenZ-VK 1.5.125 (29 Nov 2026)

- Solo + 1 vs 1 — AI 2026 keeps track of its army across the battlefield and can respond on several fronts. Difficulty changes how quickly it reacts and which units it sends.
- Solo + 1 vs 1 — AI 2026 gives priority to defending a threatened fort. It can cover the entrance, intercept an attacker or take an opening at the enemy fort when it has time to get there first.

## OpenZ-VK 1.5.124 (29 Nov 2026)

- Unit Editor — Place the MSLR 1996 and the OpenZ launcher from the vehicle palette, and save either variant in a scenario.

## OpenZ-VK 1.5.122 (28 Nov 2026)

- Solo + 1 vs 1 — Pick either missile launcher in Allowed Units while keeping the OpenZ or Z 1996 preset selected.

## OpenZ-VK 1.5.121 (28 Nov 2026)

- Solo + 1 vs 1 — The MSLR 1996 tilts its rack to fire three rockets in a shallow arc. Loaded rockets are visible from both ends of the tubes.

## OpenZ-VK 1.5.120 (28 Nov 2026)

- Solo + 1 vs 1 — Allowed Units now lets you choose the MSLR 1996 or the OpenZ missile launcher. The choice applies to factories and to launchers you can capture on the map. Both variants have the same production cost.
- Solo + 1 vs 1 — The MSLR 1996 has its own driver portrait. Its three rockets are visible when loaded and reappear one second before it can fire again.

## OpenZ-VK 1.5.115 (28 Nov 2026)

- Solo: Choose the OG Z missile launcher in Gaming Options. It has a taller cabin and fires three unguided rockets side by side in a straight line.

## OpenZ-VK 1.5.113 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks can boost farther and spread an S-shaped dodge over the full burst. Their main routes steer through longer curves.

## OpenZ-VK 1.5.112 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks can boost more often while dodging. Their zigzags change bend sooner when there is room to keep moving.

## OpenZ-VK 1.5.111 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks can accelerate along longer routes around an opponent. During a defensive boost they can curve or weave through an opening that the dodge radar has checked.

## OpenZ-VK 1.5.110 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks favor angled departures in duels and carry their movement through more turns. They leave more room to maneuver between forward-and-reverse feints.

## OpenZ-VK 1.5.109 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks try to find firing positions with room to lead a moving target. They can change position when obstacles keep cutting off that firing angle, and they slow into turns to keep rolling through more corners.

## OpenZ-VK 1.5.108 (28 Nov 2026)

- Solo + 1 vs 1 — Experimental tanks can take a route around obstacles to reach an open firing position and resume it after a dodge. Tanks with more health can press closer, and threatened tanks favor smaller corrections when a shot is likely to arrive quickly.

## OpenZ-VK 1.5.107 (27 Nov 2026)

- Solo + 1 vs 1 — Experimental tank dodges favor sideways and outward routes. Tanks use shorter bursts, try a different direction after getting blocked, and can fire as soon as an obstructed shot opens up.

## OpenZ-VK 1.5.106 (27 Nov 2026)

- Solo + 1 vs 1 — zExperimentalDodging tanks look for room to dodge around obstacles and leave more space around allies. They can break away through an open route when crowded and drive through enemy infantry when run-over is enabled. They sometimes miss an obstacle, especially in reverse.

## OpenZ-VK 1.5.105 (27 Nov 2026)

- Solo — AI 2026 can pick a safer direction when retreating from one enemy would expose a unit to another. Zod checks every retreat, Skilled usually checks, and Alright sometimes overlooks the danger.
- Solo — AI 2026 can avoid enemy fire along the way to repairs. It gives extra priority to safe bridge repairs when allied units are nearby.

## OpenZ-VK 1.5.104 (27 Nov 2026)

- Solo — Local high scores carry over between versions. The game keeps a backup and loads it if the main score file is missing or unreadable.

## OpenZ-VK 1.5.103 (27 Nov 2026)

- Solo + 1 vs 1 — zExperimentalDodging tanks steer through smoother, more varied curves. They can feint forward and reverse, and pull away when an opponent gets too close. Gunners try to predict whether the target will continue its curve.

## OpenZ-VK 1.5.102 (27 Nov 2026)

- Solo + 1 vs 1 — Try zExperimentalDodging, an optional tank profile. Tanks learn enemy firing rhythms, accelerate into forward and reverse curves, and sometimes brake sharply to dodge. They try to keep their attack target within firing range.

## OpenZ-VK 1.5.101 (26 Nov 2026)

- Multiplayer and Skirmish — Set up teams or free-for-all matches with the updated player colors and the All for One rule.
- Solo + 1 vs 1 — Try the updated Z Classic tank dodges, or experiment with custom manoeuvring in the Unit Editor.

## OpenZ-VK 1.5.100 (26 Nov 2026)

- Solo + 1 vs 1 — Fort tower guns are protected from explosions on the fort's base. Explosions near the guns now account for their position and height.

## OpenZ-VK 1.5.99 (26 Nov 2026)

- Unit Editor — Continuous tank manoeuvring is available for custom profiles. Tanks can carry speed from a dodge into an attack and feint while turning.

## OpenZ-VK 1.5.98 (26 Nov 2026)

- Unit Editor — The optional Range Aware direction strategy lets tanks accelerate while turning to dodge a shot, favoring routes that also keep their target in range.

## OpenZ-VK 1.5.97 (26 Nov 2026)

- Solo + 1 vs 1 — Z Classic tanks accelerate sooner into a dodge and keep their escape direction through an incoming volley. Heavy tanks retain their defensive burst when damaged.

## OpenZ-VK 1.5.96 (26 Nov 2026)

- Solo + 1 vs 1 — Z Classic tanks can reverse to dodge a shot, turning their hull toward the nearer direction of travel. The Light has the strongest burst and quickest response. The Medium and Heavy pivot, accelerate and brake more slowly.

## OpenZ-VK 1.5.95 (26 Nov 2026)

- Solo + 1 vs 1 — Reduce movement slowdowns in large battles, including traffic at bridges and narrow passages.

## OpenZ-VK 1.5.94 (26 Nov 2026)

- 1 vs 1 — Built-in voice chat and microphone controls have been removed from online lobbies and matches. Text chat is still available.

## OpenZ-VK 1.5.93 (26 Nov 2026)

- Solo — Options > Main shows the original OpenZ difficulty controls again. Choose between 1996 and 2026 AI on the mission selection screen.

## OpenZ-VK 1.5.92 (26 Nov 2026)

- Multiplayer and Skirmish — The eight player colors now include mint green, lemon yellow, deep violet, cyan, white and chocolate brown alongside red and blue. Mammoth turrets carry a larger patch of team color, and the post-match chart uses the updated colors.

## OpenZ-VK 1.5.91 (26 Nov 2026)

- Solo + 1 vs 1 — Vehicles stay visible and vulnerable while being repaired, but stop firing until they leave the pad. Capture the station's flag during a repair to take control of the vehicle; its previous orders are cleared.
- Skirmish — Each human or bot seat has its own unit color and matching ground rings. Rings no longer reveal units hidden by fog or robots inside vehicles.
- 1 vs 1 — A Skirmish invitation remains available while the host is alone in the lobby.
- Solo + 1 vs 1 — Additional starting units follow the available roster, including Mammoth and Bizon where allowed. Starting shuttles and hero squads are placed correctly and count toward the unit limit.
- 1 vs 1 — Online teams stack vertically, with full-width draggable cards for players and bots. Human cards show readiness, microphone state and available connection information; a wrench marks custom advantages.
- Solo + 1 vs 1 — In Skirmish, switch between the large Minimap and 3D Preview. Numbered fort markers match roster colors and starting positions.
- Solo + 1 vs 1 — Skirmish groups bot AI and difficulty choices on each row. Choose fort turrets and additional units for the match or for individual players. Team Defeat is now called All for One.

## OpenZ-VK 1.5.88 (26 Nov 2026)

- Solo and Skirmish — AI 2026 holds its ground in even fights and fights back when a damaged or slower unit cannot get away. Skilled and Zod look for covering fire when they withdraw and can counterattack with nearby reinforcements.
- Solo and Skirmish — AI 2026 robots avoid chasing tanks on their own. Skilled and Zod can bring a second Sniper or Psycho squad in from another angle while the tank is firing at the first squad.

## OpenZ-VK 1.5.87 (25 Nov 2026)

- Online multiplayer and Skirmish — Drag participants into teams directly from the roster. Drag a numbered fort badge to change starting position. Find Team Defeat under Battle Rules.
- Online multiplayer — TCP/IP uses the multiplayer lobby. The roster shows individual advantages, voice activity and connection quality. Open the version warning to compare releases before launching.
- Online multiplayer — The chat shows your microphone level, gain and transmission state. Use the labeled controls to mute, choose a voice mode or open audio settings.
- 1 vs 1 — A temporary TCP/IP disconnection can pause the match while the guest reconnects to the same seat.

## OpenZ-VK 1.5.86 (25 Nov 2026)

- Solo — The original OpenZ-VK Arctic map now appears as Chilly Willy V2 so you can tell it apart from the campaign map.

## OpenZ-VK 1.5.85 (25 Nov 2026)

- Online lobby — Follow the host as they set up the match. A cyan marker shows where the host points and clicks while you use the chat. Turn off Follow Host or open another setup panel to browse the official settings in read-only mode.
- Multiplayer and Skirmish — Bot and All for One labels display without stray squares.

## OpenZ-VK 1.5.84 (25 Nov 2026)

- Solo + 1 vs 1 — Neutral starting units stay in place when the difference in travel cost is small. A relocated gun keeps the road junctions it could cover.
- Multiplayer and Skirmish — Matched neutral units keep their original positions if the map offers no suitable relocation.

## OpenZ-VK 1.5.83 (25 Nov 2026)

- Controls has a Build keys tab. Factory shortcuts use single keys and take priority while a factory menu is open. You can bind separate shortcuts to stop production or stop and clear the queue. The game asks before assigning a key that is already in use.
- Online results show a 30-second countdown before returning to the lobby. You can return early and see who is still viewing the results.
- The invitation prompt opens automatically when the host first enters a new online lobby.

## OpenZ-VK 1.5.82 (25 Nov 2026)

- Tap J to toggle dotted territory borders, or hold it to show them until you release it. The shortcut keeps your dot size and can be reassigned in the controls menu.

## OpenZ-VK 1.5.81 (25 Nov 2026)

- AI Maps — Each map preview opens with a wide view, then flies continuously between landmarks and terrain details. The new previews run twice as long.

## OpenZ-VK 1.5.80 (25 Nov 2026)

- Territory borders use one row of dots along shared edges, with the colour of the first territory in the map's order.

## OpenZ-VK 1.5.79 (25 Nov 2026)

- Solo + 1 vs 1 — Neutral guns and vehicles are balanced by the shortest walkable route from each fort. Roads make a route faster when they help, and off-road placements can still be matched.

## OpenZ-VK 1.5.78 (25 Nov 2026)

- Solo and Skirmish — The 2026 difficulties use the same checks for deciding when to advance, retreat or return to a fight. The difficulty still controls how cautious the bot is and how often it accepts a bad fight.

## OpenZ-VK 1.5.77 (25 Nov 2026)

- Solo + 1 vs 1 — Empty guns and vehicles start at equal distances from the forts in comparable positions near roads, junctions, flags, factories and bridges. Unmatched units are removed. The OpenZ campaign with 1996 AI keeps its original setup.
- Solo and Skirmish — 2026 AI starts with at most as many units as each human player. Extra starting units chosen in Player Balancing still apply.

## OpenZ-VK 1.5.76 (25 Nov 2026)

- Local and online Skirmish — Switching an existing bot to 2026 AI immediately assigns a modern difficulty. With fog active, 2026 bots can scout toward known flags when they lack visible objectives.
- Solo and Skirmish — 2026 bots account for enemies that can intercept an advance. After withdrawing from a losing fight, they wait longer before trying the same front again.

## OpenZ-VK 1.5.75 (25 Nov 2026)

- Solo + 1 vs 1 — With fog active, forts, buildings, rocks, flags and the map's starting empty tanks and guns retain their normal appearance and can still be used to plan opening orders. Bridges show the condition set by the map.
- Solo + 1 vs 1 — Buildings keep their last known appearance in the fog. Damage, destruction and repairs become visible when friendly units scout the area or radar coverage updates it. In team games, teammates' units and radars contribute to the same battlefield picture.

## OpenZ-VK 1.5.74 (25 Nov 2026)

- 1 vs 1 — After surrendering or being eliminated in an online Skirmish, the host can follow the remaining human players in Ghost mode. Select a numbered seat or cycle with Q and E. Select FREE CAM or press F to return to the free camera.

## OpenZ-VK 1.5.73 (25 Nov 2026)

- Solo + 1 vs 1 — Arctic, Desert and Volcanic AI Maps have smoother banks around bridge pillars. On Arctic maps, snow also sits lower around the foot of each ramp.
- Solo + 1 vs 1 — Water and lava connect across bridge spans in Desert and Volcanic AI Maps, and roads meet the bridge ramps on City AI Maps.
- Solo + 1 vs 1 — Arctic bridges keep their original design when damaged, destroyed or repaired.

## OpenZ-VK 1.5.72 (24 Nov 2026)

- Solo — The battlefield selector describes what to expect from each 2026 AI difficulty.

## OpenZ-VK 1.5.71 (24 Nov 2026)

- Solo + 1 vs 1 — With the Z Classic profile, Light, Medium and Heavy tanks turn their hulls toward the direction of travel before accelerating. Light tanks change direction quickest, and Heavy tanks take the longest to build speed and brake.

## OpenZ-VK 1.5.70 (24 Nov 2026)

- AI Maps — V5 terrain is now used throughout the converted map catalog, including the new snow material on Arctic maps.
- AI Maps — Each converted map has its own 3D preview, with views of its terrain, forts, factories and starting troops.

## OpenZ-VK 1.5.69 (24 Nov 2026)

- AI Maps — The experimental Arctic V5 has rounded snowbanks and irregular ice edges where they meet open water.

## OpenZ-VK 1.5.68 (24 Nov 2026)

- Local Skirmish and online multiplayer — Teams can have different numbers of players. Local end-of-match statistics now use the same participant table as online matches with three or more sides.
- Local Skirmish and online multiplayer — Yellow units have brighter paint and visible yellow accents in daylight and at night.
- Solo — Head Start substitutes units from the allowed roster. The campaign deployment screen shows the reinforcements for the selected map and roster.
- Solo + 1 vs 1 — Field howitzer shots are shown as they fire, so swapping crews cannot make them appear in quick succession.
- Solo + 1 vs 1 — Crane drivers can leave using Exit Driver. APCs firing Tough rockets or Pyro flames can target empty guns and tanks with a right-click.
- Solo + 1 vs 1 — Tank tracks follow bridge approaches more closely, and attack orders use the same route checks when they lead over a bridge.

## OpenZ-VK 1.5.67 (24 Nov 2026)

- AI Maps — The experimental V5 Car Park uses the ruined facades from the original 3D map along its perimeter. Arctic has finely crusted snow and colder, lightly rippled open water.

## OpenZ-VK 1.5.66 (24 Nov 2026)

- AI Maps — The experimental V5 examples refine Arctic snow, open water and shorelines, add more volcanic cones to the perimeter, and give The Car Park a ruined concrete barrier.

## OpenZ-VK 1.5.65 (24 Nov 2026)

- Solo, local Skirmish and online multiplayer — Switch between the 1996 and 2026 AI using a compact selector with one row of difficulties. The solo choice is shared with Options > Main. In local Skirmish, set all bots together or mix generations by choosing each bot's difficulty.
- Solo, local Skirmish and online multiplayer — The 2026 AI now weighs who can reach an abandoned tank or gun first. Higher difficulties send a crew to claim it, cover it while waiting for friendly robots, or destroy it before the opponent can board. In team games, bots take allied crews into account.

## OpenZ-VK 1.5.64 (24 Nov 2026)

- AI Maps — The five experimental V5 examples have clearer terrain detail at tactical zoom. Arctic has wind ripples in the snow, patchy snow on gravel roads and finer lake ice. The Car Park clears the ruins beyond the map boundary, and Molten Kombat's cones now sit on the volcanic barrier.

## OpenZ-VK 1.5.63 (24 Nov 2026)

- Solo + 1 vs 1 — The fog of war shows map landmarks, last known unit and rock positions, and the last known state of buildings and bridges.
- Solo + 1 vs 1 — Movement orders keep their destination when the fog returns. Attack orders aim at the target's last known position until it is seen again or that position is searched.

## OpenZ-VK 1.5.62 (23 Nov 2026)

- AI Maps — The experimental V5 examples restore the V4 open water on Arctic, refine the lake ice and soften the cliffs alongside the raised road on The Jungle.

## OpenZ-VK 1.5.61 (23 Nov 2026)

- Solo and Skirmish — The 2026 AI prioritizes an exposed fort entrance. It can also bombard a fort or hunt the remaining enemy units, and uses its available forces to decide how to deal with surviving turrets.

## OpenZ-VK 1.5.60 (23 Nov 2026)

- Solo and Skirmish — The 2026 AI now sends a nearby unit into an undefended enemy fort. A Heavy that has cleared the defenses can enter on its own.

## OpenZ-VK 1.5.59 (23 Nov 2026)

- AI Maps — The five experimental V5 examples use the V4 layouts and bridge designs with finer sand, basalt, paving, grass, snow and ice textures.

## OpenZ-VK 1.5.58 (23 Nov 2026)

- AI Maps — Try an experimental V5 look on one map per planet with `-oz-ai-maps-v5`. The examples feature new cliffs, terrain materials and scenery. Bridge layouts and crossing rules remain the same.

## OpenZ-VK 1.5.57 (23 Nov 2026)

- Solo and Skirmish — Choose the 2026 AI in Noob, Alright, Skilled or Zod. Higher levels coordinate more units, use firing range and repairs more effectively, anticipate production and look for openings at forts. The 1996 opponents remain available.
- Skirmish — Both generations can assist teammates. The 2026 opponents account for shared radar, friendly fire and the risk of losing an allied fort in All for One.

## OpenZ-VK 1.5.56 (23 Nov 2026)

- AI Maps — Arctic maps now use V4, with finer snow and roads, calmer open water, clearer frosted banks and the same bridge clearance as the other planets.

## OpenZ-VK 1.5.55 (23 Nov 2026)

- Online multiplayer and Skirmish — **Wider Howitzer Spread** applies only to howitzers on the ground or mounted on fort towers.
- Online multiplayer and Skirmish — Click a fort turret or starting-unit slot to open the illustrated unit gallery. Pick a unit by its portrait and name or empty the slot.

## OpenZ-VK 1.5.54 (23 Nov 2026)

- AI Maps — Desert, Volcanic, City and Jungle maps have finer ground and road detail. Bridge sides are clearer and long cliffs follow the original layout more closely.

## OpenZ-VK 1.5.53 (23 Nov 2026)

- Local Skirmish — Losing your fort now ends the match and opens the Defeat screen with your match statistics, even when several opponents are still in play.

## OpenZ-VK 1.5.52 (23 Nov 2026)

- Solo + 1 vs 1 — AI Maps now offers Desert (02), Pyro Technics (07), The Jungle (16) and The Car Park (17) alongside the official OpenZ levels.

## OpenZ-VK 1.5.51 (22 Nov 2026)

- Online team matches — Text chat goes to your teammates by default. Select **TO ALL** to send a highlighted message to everyone, including Ghosts.

## OpenZ-VK 1.5.50 (22 Nov 2026)

- Online multiplayer and Skirmish — Teams need the same number of players, with at least two on each side. The lobby warns about uneven teams and blocks launch. Teams mode is available only when the starting positions in use can form equal teams.
- Online multiplayer and Skirmish — With **All for one** enabled, losing one fort destroys every allied fort together. The camera focuses on the first fort to fall. The option is on by default online and off by default in local Skirmish.

## OpenZ-VK 1.5.49 (22 Nov 2026)

- Team matches — Allied bots defend threatened forts and occupied territory, reinforce a teammate’s attack, and look for opportunities to capture an undefended enemy flag. They prioritise their own fort when it is in danger.
- Team matches — Attack orders cannot target teammates’ units or buildings. You can use an ally’s repair centre and keep control of your repaired vehicle.
- Team matches — Allies share radar coverage and the territory bonus to production. The minimap shows each radar sweep in its owner’s colour.
- Team matches — You can capture an ally’s territory when you own fewer factories than that ally and the flag is closer to your fort than theirs. A red cross marks a blocked capture order.

## OpenZ-VK 1.5.48 (22 Nov 2026)

- Online multiplayer — Asking to change the map pauses the match for everyone. The HUD shows who made the request and how much time remains. The requester has 30 seconds to choose a map and its factory tech, and the other players get a fresh 30 seconds to respond. A player must wait three minutes between requests unless the map changes.
- Online multiplayer — Browse maps with the lobby's paged minimap gallery. Compare factory tech with the map defaults and reset it before sending. The vote shows the proposed map and factory tech together.

## OpenZ-VK 1.5.47 (22 Nov 2026)

- Skirmish and online multiplayer — Loading screens show the battlefield minimap and its planet. Skirmish shows when it is setting up teams and bots. Online, you can see when your map has loaded and the match is waiting for the other players.

## OpenZ-VK 1.5.46 (22 Nov 2026)

- Online matches with three or more players — The Victory and Defeat screens show each player's units built, territories, kills and losses. In larger matches, switch between the full table and the Forces Over Time graph.
- Online multiplayer — In human-only matches, return to the lobby immediately or let the results screen's 30-second countdown take you there. Players who are still viewing their results appear as Waiting.

## OpenZ-VK 1.5.45 (22 Nov 2026)

- 1 vs 1 — Two people in an online lobby or match connect directly whenever their networks allow it. If a larger room drops to two people, it switches back to this connection automatically. TURN is available as a fallback.
- Online multiplayer — Battlefield updates use less bandwidth by default over TURN and the Cloudflare relay.

## OpenZ-VK 1.5.44 (22 Nov 2026)

- Online matches with three or more participants — The camera locks onto the final fort as it falls for all players and Ghosts. Earlier eliminations show a notification with the eliminated player's name while the match continues.

## OpenZ-VK 1.5.43 (22 Nov 2026)

- Online multiplayer — The Ghost controls sit to the left of the score. Pick a player by their colour to follow their view, or choose Free Cam to explore the battlefield. On maps with fog of war, Free Cam lets you toggle the fog.
- Online matches with three or more participants — Player pings and connection indicators appear next to the players in the score bar.

## OpenZ-VK 1.5.42 (22 Nov 2026)

- Solo + 1 vs 1 — When you lose your last radar with Zoom Lock enabled, the camera locks at a fixed zoom level with the usual battlefield angle.

## OpenZ-VK 1.5.41 (22 Nov 2026)

- Solo — Factory Tech is available from the deployment bar for both the OpenZ campaign and AI Maps. Each map keeps its own factory settings.

## OpenZ-VK 1.5.40 (22 Nov 2026)

- Skirmish and online matches with three or more participants — Only the eliminated player’s camera follows their fort’s destruction. Everyone else keeps playing and receives an elimination notice. Online, the eliminated player can then watch the rest of the match as a Ghost.

## OpenZ-VK 1.5.39 (22 Nov 2026)

- Solo — Gaming Options and Allowed Units are now in the main deployment bar, to the left of Difficulty and Head Start.
- Solo — Gaming Options highlights the active combat profile and radar-loss rule in yellow. Custom is disabled until you save a combat profile in the Unit Editor.

## OpenZ-VK 1.5.38 (22 Nov 2026)

- Solo and multiplayer — Choose a 1.5, 3, 5 or 10 second minimap radar sweep interval. An active radar's minimap icon turns white during each sweep, and white corner marks identify the building on the battlefield.
- Solo and multiplayer — Choose a flag size of 1x, 1.5x, 2x, 2.5x or 3x. A previously saved 4x setting appears as 3x.

## OpenZ-VK 1.5.37 (22 Nov 2026)

- Skirmish — Added an experimental rendering mode for Desert P08M01 to reduce CPU work when drawing rock walls. Enable it with `-oz-batch-desert-rocks` when launching the game.

## OpenZ-VK 1.5.36 (22 Nov 2026)

- Solo and multiplayer — Minimap radars sweep at the selected 3, 5 or 10 second interval, including in matches with Radar Loss Consequence turned off. Look for **Minimap Radar Sweep Interval** in Options → Game.
- Solo and multiplayer — Dotted territory borders use contrasting outlines so team colours are easier to see on snow, pavement and near lava and water. Neutral dots are dark grey on Arctic maps and white on City maps.

## OpenZ-VK 1.5.35 (22 Nov 2026)

- Solo and multiplayer — Choose one combat profile for the match. Use standard OpenZ behavior, select Z Classic or load a saved custom profile.
- Multiplayer and Skirmish — Choose Free for All or Teams directly. New lobbies start in Free for All. Set each bot to Easy, Medium or Hard.
- Multiplayer and Skirmish — See the effects of balancing and construction settings as you move their sliders. Wider Howitzer Spread also applies to fort guns. Friendly Fire is available in Teams.
- Online multiplayer — Open player actions from the roster, including Change Name on your own row. Browse maps using visible world filters. Recent visible settings notices merge in chat, and voice buttons show icons and hover help.
- Solo and Skirmish — Battlefield options have more space, and Skirmish shows map loading progress before the match. Menu controls have more room around the build identity, and the frame-rate counter is hidden in menus.

## OpenZ-VK 1.5.34 (22 Nov 2026)

- Skirmish and online multiplayer — Reduced repeat work when units check paths and the host prepares battlefield updates on large maps.

## OpenZ-VK 1.5.33 (22 Nov 2026)

- Online multiplayer — Invite friends with a link, choose a map from its full minimap, and drag players and bots between teams. The lobby shows player readiness, ping to the host and a short record of rule changes in chat.
- Online multiplayer — Choose who plays when switching to a map with fewer positions. Ghosts can watch with a free camera or follow a human player's view, cursor, selection and production. Only players with a starting position need to ready up.
- Online multiplayer — Choose extra units in individual slots, set optional AI Help for a participant, and see examples for the production and radar rules before starting.

## OpenZ-VK 1.5.32 (22 Nov 2026)

- Graphics — Pick Low, Medium, High or Custom with one click in the main or pause menu. Custom reveals the OpenZ-VK performance options and remembers your choices when you switch presets.
- Graphics — Set hardware and post-processing anti-aliasing independently. In Custom you can also lighten or turn off volumetric fog, disable water object reflections, and bypass the game's thermal FPS limit. Hover over each setting for help.

## OpenZ-VK 1.5.31 (22 Nov 2026)

- Skirmish — Pick an OpenZ map or an AI map from its full minimap, and see the selected battlefield in 3D. Bots fill the starting positions automatically. Drag participants between teams or choose Free for All.
- Skirmish — Choose AI maps for 2, 3, 4, 6 or 8 players. Six-player games use eight-start battlefields with two positions closed.

## OpenZ-VK 1.5.30 (22 Nov 2026)

- Solo — Switch between the OpenZ campaign and AI Maps from the top of mission selection. Gaming Options and Allowed Units are beside the deployment settings.
- Solo — Browse AI Maps by Z Original, Z Expansion or Zod Engine. You can play the 13 two-start Zod Engine maps against the computer.

## OpenZ-VK 1.5.29 (21 Nov 2026)

- Solo — Only the selected AI map plays a 3D preview with a minimap overlay. Other cards show a static view of the entire battlefield.
- Solo + 1 vs 1 — Removed the Experimental category and its map from AI Maps.

## OpenZ-VK 1.5.28 (21 Nov 2026)

- Graphics — Choose Off, FXAA, SMAA, MSAA 2x or MSAA 4x independently of resolution and graphics quality. The tooltip explains each mode and its relative GPU cost.

## OpenZ-VK 1.5.27 (21 Nov 2026)

- Graphics — Set MSAA to Off, 2x or 4x independently of your graphics preset and resolution. Your choice is saved. A fresh installation starts on High with 4x MSAA.

## OpenZ-VK 1.5.26 (21 Nov 2026)

- Graphics — You can disable volumetric fog during battle or limit multisample anti-aliasing to 2x while keeping your selected resolution and graphics preset. The new options are off by default.
- Graphics — The thermal limit and water reflection options now describe what turning them on disables. Existing choices carry over.

## OpenZ-VK 1.5.25 (21 Nov 2026)

- Solo + 1 vs 1 + Skirmish — Reduced the work required to position units on screen, including when they move close to buildings.

## OpenZ-VK 1.5.24 (21 Nov 2026)

- Graphics — The Lighter Volumetric Fog option reduces the detail of mist and light shafts while keeping the selected screen resolution and object shadows.

## OpenZ-VK 1.5.23 (21 Nov 2026)

- Graphics — You can turn off the game’s thermal frame rate limit. The Detailed FPS Counter now shows GPU temperature when available.

## OpenZ-VK 1.5.22 (21 Nov 2026)

- Graphics — Water reflections take less work to draw. On High and Medium, you can turn off reflections of structures and units in Graphics options while keeping the same screen resolution.

## OpenZ-VK 1.5.21 (21 Nov 2026)

- Solo + 1 vs 1 + Skirmish — Reduced repeated building outline calculations when the camera and building stay still.

## OpenZ-VK 1.5.20 (21 Nov 2026)

- Solo + 1 vs 1 + Skirmish — Reduced the cost of path searches, minimap updates and cursor picking on rock-heavy maps.

## OpenZ-VK 1.5.19 (21 Nov 2026)

- Solo + 1 vs 1 + Skirmish — Battles on large maps spend less time processing scenery and locating targets under the cursor.

## OpenZ-VK 1.5.18 (21 Nov 2026)

- Solo + 1 vs 1 — Reduced the work needed to display crowded battles and maps with many destructible rocks. Unit behavior and graphics settings are unchanged.
- Skirmish — Reduced repeated work for bots and state updates in large local and online matches.

## OpenZ-VK 1.5.17 (21 Nov 2026)

- Skirmish — Local and online setup share five lobby tabs. Local Skirmish supports two to eight participants, including 1 vs 1 against a bot with balancing, starting armies and battle rules.
- Online Skirmish — The host can start a match with bots before any guests join. Readiness applies to human participants.
- Skirmish — The 23 AI Maps with three, four or eight starting positions use the V3 terrain and show a 3D preview alongside the numbered tactical map.
- Solo — Open Factory Tech in AI Maps to see a mission's original vehicle factory, robot factory and fort levels. Adjust the factory levels for that mission or restore the original technology.

## OpenZ-VK 1.5.16 (20 Nov 2026)

- Multiplayer Skirmish — Set up the map, shared starting army, team balancing, battle rules and individual advantages in five lobby tabs. Close unused starts, assign waiting players and select the AI difficulty for each bot.
- Multiplayer Skirmish — Hosts can mute voice, remove players with an optional message, or block their network from rejoining the current lobby.
- Multiplayer Skirmish — Optional progressive production balancing compares each alliance's offensive strength with the strongest opposing alliance.

## OpenZ-VK 1.5.15 (20 Nov 2026)

- Multiplayer Skirmish — Invite up to seven friends with the same magic link. On supported maps, friends can fill available positions or take over positions reserved for bots.
- Multiplayer Skirmish — Online sessions can use a shared relay or switch to direct connections automatically. The game adjusts network updates during play to keep traffic down when connections are busy.

## OpenZ-VK 1.5.14 (20 Nov 2026)

- Multiplayer Skirmish — Assign humans and bots to teams in the online lobby. Join a friend against bots or put bots on both sides. Allies keep their own units and colors and share victory.

## OpenZ-VK 1.5.13 (20 Nov 2026)

- Multiplayer Skirmish — Play free-for-all on 23 converted AI Maps for 3, 4 or 8 starting positions. Play locally against bots or use an invitation to play with a friend and bots.
- Multiplayer Skirmish — Set bot difficulty individually. Online, both humans must be ready and every starting position must be filled before the match can begin.
- Multiplayer Skirmish — Propose another map from the match menu and vote in the chat panel. Surrendering leaves you in the match to watch the remaining forces.
- Multiplayer Skirmish — The force bar shows each side, with a choice of Units, Attacking Power or both.

## OpenZ-VK 1.5.12 (20 Nov 2026)

- 1 vs 1 — Open the online lobby through Multiplayer. The AI Maps gallery can now browse maps by starting capacity, with tactical previews for the three-, four- and eight-player layouts.

## OpenZ-VK 1.5.11 (20 Nov 2026)

- Solo + 1 vs 1 — The force bar can show Units, Attacking Power, or both. The percentage difference appears next to the attacking power score. Units shows the count and unit limit.

## OpenZ-VK 1.5.10 (20 Nov 2026)

- 1 vs 1 — The lobby has separate tabs for maps, starting armies, balancing and battle rules. Both players’ readiness, chat history and microphone controls are visible across tabs. The invitation window explains how to bring a second player into the match.
- 1 vs 1 — The map tab shows the tactical map and the map’s default tech levels. Adjust vehicle and robot factories separately or restore the map defaults. Opening Orders can run for up to 20 seconds, with an in-match countdown.
- 1 vs 1 — Set four shared fort turrets and save or reuse presets for the extra units that start near each fort.
- 1 vs 1 — Use the offensive production-value gap to tune progressive territory caps and earlier fort catch-up. The force bar shows this gap by default. The optional Nerfed Howitzers rule gives howitzer shells a wider spread.
- 1 vs 1 — Each new lobby match starts with OpenZ dynamics selected. Z Classic and custom profiles are available in Battle Rules.

## OpenZ-VK 1.5.9 (20 Nov 2026)

- Solo + 1 vs 1 — Bridge Game is available in both the OpenZ and AI Maps catalogues. AI Maps uses the original conversion in Solo and the balanced conversion in 1 vs 1.
- 1 vs 1 — The lobby shows the selected map's video preview for both catalogues.
- 1 vs 1 — Click Pause Match or hold Esc for 2 seconds to pause directly. The player who paused can resume with the button or by holding Esc again.

## OpenZ-VK 1.5.8 (20 Nov 2026)

- Solo + 1 vs 1 — Units excluded under Allowed Units no longer leave unusable models at their starting positions, including empty vehicles and guns.
- Solo — Mammoth and Bizon can be allowed or excluded separately for Bridge Game.
- 1 vs 1 — Ping and sync rate appear next to the force display during the match.

## OpenZ-VK 1.5.7 (20 Nov 2026)

- Solo + 1 vs 1 — Choose a radar sweep interval of 3, 5 or 10 seconds in Options → Game.

## OpenZ-VK 1.5.6 (20 Nov 2026)

- Solo + 1 vs 1 — With a Radar Loss Consequence selected, owned radar markers light up white as their white sweep expands. Selecting Off restores the standard OpenZ radar markers and minimap behavior.

## OpenZ-VK 1.5.5 (20 Nov 2026)

- Solo + 1 vs 1 — Radar Loss Zoom Lock uses a wider overhead view after you lose your last radar.
- Solo + 1 vs 1 — Minimap Radars adds an outline to visible radars and a sweeping ring around active radars you own. Turn it off in Options → Game to use the standard markers. Reduced Motion keeps the outlines and hides the sweeps.

## OpenZ-VK 1.5.4 (20 Nov 2026)

- 1 vs 1 — Voice chat keeps transmitting while you type. The lobby chat shows your microphone gain, input level and transmission status.
- 1 vs 1 — Microphone / Speakers in the lobby and pause menu lets you adjust voice playback, restore Windows sound if it is muted and open the Windows output selector or volume mixer.

## OpenZ-VK 1.5.3 (19 Nov 2026)

- Solo — Gaming Options in mission selection lets you choose OpenZ or experimental Z Classic dynamics and set what happens when you have no working radar.
- 1 vs 1 — AI Help can give idle units occasional orders, replace weak builds when a factory is captured, or cancel production on capture.
- 1 vs 1 — Restart, map change, lobby return and rules proposals identify the player making the request and explain what each answer does.
- 1 vs 1 — Opening an advanced TCP invitation in the game now connects directly to the lobby. Online invitations show how to open the game from the invitation page.

## OpenZ-VK 1.5.2 (19 Nov 2026)

- Solo + 1 vs 1 — The in-match OpenZ-VK logo is larger, with no background panel.
- Solo + 1 vs 1 — AI Maps cards play their previews automatically as they come into view. The selected map supplies the animated background.
- Solo — AI Maps mission selection no longer plays commentary for official OpenZ maps.

## OpenZ-VK 1.5.1 (19 Nov 2026)

- OpenZ 1.5 brings Bridge Game, the Mammoth and Bizon tanks, and tactical pause in solo battles. The official Bridge Game replaces both AI versions in solo and 1 vs 1.
- In 1 vs 1, the host can exclude the Mammoth and Bizon separately under Allowed Units. Excluded tanks do not appear on Bridge Game.
- In 1 vs 1, either player can pause from the match menu after confirming. Both armies, cameras and the match clock stop. The menus, chat and voice stay available. The player who paused can resume the match.
- Turn on Damaged Tank Shake, Damaged Tank Oil Trails, or both. Each effect starts at 30% health and intensifies as health drops. Oil trails appear while tanks move.
- AI Maps previews now cut between wide map views, low passes between forts and sweeping views of each battlefield's landmarks.
- The 1 vs 1 match menu now makes it clear that the battle keeps running, with more space around the options tab labels.

## OpenZ-VK 0.2.40 (18 Nov 2026)

- Fixed an issue where typing in the 1 vs 1 chat could replace the message you were still writing.

## OpenZ-VK 0.2.39 (18 Nov 2026)

- In the Unit Editor, turn on projectile avoidance to see how much incoming damage each unit dodges. Reset the score at any time or clear it automatically when combat tuning changes.
- Turn on VK Infinite Combat Testing Mode to set up automatic rematches with damage, scores and respawn points 19 metres apart. Turn it off to return to your previous testing setup.
- Change build keys from the pause menu during solo games and 1 vs 1 matches. The chat shortcut appears in duel settings.
- Changes & Updates has separate OpenZ and OpenZ-VK tabs. The fork tab explains the project, links to the OpenZ / ZZone Discord and lists changes by version.

## OpenZ-VK 0.2.38 (18 Nov 2026)

- Easy Tuning refreshes each vehicle's agility when you load, import or reset a profile in the Unit Editor.

## OpenZ-VK 0.2.37 (18 Nov 2026)

- Radar fog turns terrain outside your vision monochrome, with occasional brief signal interference. Last known enemy positions stay marked until your units can check them.

## OpenZ-VK 0.2.35 (18 Nov 2026)

- Choose four fort turret slots per team. The strongest guns cover the entrance, with the next strongest covering the closest road or bridge. The default starts each fort with a howitzer and a missile cannon, and leaves the outside slots empty.
- New lobbies open with the map and game options from your last hosted duel.
- Pause a duel to suggest a new map or ask to return to the lobby. You can chat while choosing a map, and an accepted map change keeps the current rules.
- A connection interruption pauses the duel while the game tries to reconnect. Wait up to 30 seconds or leave early. The network menu shows the TURN allowance at the last connection.
- Set optional build keys in the main menu. Use them from an open factory to switch production or queue another copy of the current unit.
- Choose OpenZ or Z Classic dynamics in the lobby, or select a saved custom profile. In the Unit Editor, tune vehicle dodge agility, including hull pivot speed, and vary each dodge and boost.
- Damaged tanks can leave smoke and oil trails. The 1 vs 1 lobby offers fog of war, a zoom lock, or both when a side loses its last radar.

## OpenZ-VK 0.2.34 (18 Nov 2026)

- Choose allowed units and switch tank and robot dynamics from the solo battlefield selector, in both the OpenZ campaign and AI Maps.
- The Z 1996 roster includes the Light, Medium and Heavy Tanks. The Medium Mech remains available in OpenZ and Custom rosters.

- The OpenZ-VK logo identifies the faction and battlefield selectors. The in-match logo has a transparent background in 1 vs 1.

## OpenZ-VK 0.2.33 (18 Nov 2026)

- **AI Maps** brings 61 V3 battlefields to the solo selection and 1 vs 1 lobby, with looping previews. The lobby gallery pairs each preview with a larger tactical minimap and keeps its world and sort filters.
- The original **Lava Burns Robots** option also controls lava on AI Maps. Jungle rain and crocodile encounters use the terrain of each map.

## OpenZ-VK 0.2.32 (18 Nov 2026)

- All 65 converted maps now use detailed planet terrain in the solo and 1v1 galleries. Arctic uses the snowy rock and steel bridge art from the OpenZ-VK Chilly Willy trial. Molten Kombat has one gallery entry across solo and 1v1.

## OpenZ-VK 0.2.31 (18 Nov 2026)

- The AI Maps solo gallery offers V2 and V3 terrain for **Desert**, **Pyro Technics**, **Molten Kombat**, **Jungle** and **Car Park**. V3 adds windblown sand and gravel shoulders, ashy basalt and scorched lava banks, moss and mud around jungle crossings, and patched concrete around the city streets.

## OpenZ-VK 0.2.30 (18 Nov 2026)

- **Chilly Willy V2** adds an original Arctic layout to the solo AI Maps gallery under OpenZ-VK. Fight across a snowy relay island with breakable slate ridges, blue meltwater and three steel bridges. The east crossing starts in ruins and can be reopened by repair.

## OpenZ-VK 0.2.29 (18 Nov 2026)

- The solo AI Maps gallery adds V2 versions of **16 Jungle**, **17 Car Park** and **02 Desert**, with textured roads and terrain, scenery and animated water drawn from each planet's OpenZ assets. Car Park starts with two ruined bridges, as in the original layout.

## OpenZ-VK 0.2.28 (18 Nov 2026)

- The solo AI Maps gallery now includes V2 versions of **07 Pyro Technics** and **08 Molten Kombat**. They use textured volcanic ground and roads, animated lava, taller destructible rock formations and the detailed grenade crates. The original OpenZ Volcano and the V1 Molten Kombat remain available in their usual menus.

## OpenZ-VK 0.2.27 (17 Nov 2026)

- The host can swap the red and blue players in the 1 vs 1 lobby. Both players can correct their own name before marking themselves ready.
- The hidden duel diagnostics let the host try binary events and state compression separately. Both start off, and the panel shows the amount of game-state data sent or received.

## OpenZ-VK 0.2.26 (17 Nov 2026)

- The 1 vs 1 HUD shows **SYNC** next to ping. It counts the game-state updates per second sent by the host or received by the guest.

## OpenZ-VK 0.2.24 (17 Nov 2026)

- 1 vs 1 matches open directly on the battlefield without a briefing.
- The lobby can give both players up to 10 seconds to issue opening orders. Units and the match clock wait for the countdown to finish. This option is off by default.
- Browse OpenZ maps with the same flyby previews as solo, or open the separate AI Maps gallery to browse converted maps.
- Save and load named presets for the four starting slots outside the fort. The default formation is Light Tank, Heavy Tank, Pyros and Laser.
- In Controls, bind **Stop + produce hovered unit** to a key or enable **Hold L-click**. Use it over a unit in the production menu to clear the queue and start that unit from the beginning.

## OpenZ-VK 0.2.22 (17 Nov 2026)

### Install and update

- A new OpenZ-VK installer guides you through choosing a version, reading its changelog and installing or updating the game. Ready-to-play releases need neither Unity nor Git.
- Updates reuse game files already on your PC instead of downloading everything again. Your settings and saved combat profiles are kept, and damaged or missing game files can be repaired.
- You can also build a main (stable) or dev (development) version yourself with Unity. The installer helps you find or install the required Unity editor. Git is optional and is used automatically when available.
- When a version needs different game resources, the installer helps prepare the matching package. The game now warns you and prevents play if incompatible resources are installed, with instructions to repair the installation.

### Set up your match

- Choose Allowed units on the solo mission selection screen, using OpenZ, Z 1996 or Custom. Your choice applies to both your army and the computer, including starting units and production.

- Choose allowed units with OpenZ, Z 1996 or Custom presets, adjust starting armies and handicaps, and choose each of the four fort cannons separately for the red and blue teams.
- The guest can prepare several lobby changes together and send one proposal for the host to accept or decline. The host remains in control of the match rules.
- Choose tank and robot combat profiles independently. Multiplayer profiles are agreed in the lobby and remain fixed during the match.
- Optional balance settings let you limit the territorial production advantage or give the weaker army a separate fort-production bonus. Leaving the territory cap off keeps the original territorial advantage.

### Combat and Unit Editor

- Tank and robot profile selection now matches the game's menus and includes your saved custom profiles.
- Fresh installations offer OpenZ and Z Classic reference profiles. Z Classic uses a x5 defensive boost, with both boost travel and the whole dodge limited to 6.25 m. Your personal profiles are preserved across updates and are never included in the downloads.
- The Unit Editor offers more control over dodging, turning, acceleration and damage effects, plus repeatable fights, damage and success counters, and paired respawns.
- Open the Unit Editor directly from the installer or from the build's Unit Editor folder.

### Maps and interface

- The solo and multiplayer map galleries are named AI Maps and marked with the poop icon.

- Browse experimental AI Maps from Z Original, Z Expansion and multiplayer collections, with minimaps, terrain filters and sorting, including Arctic, City and Volcanic maps.
- Choose whether the force bar shows unit counts or offensive production value. Resize flags and use dotted territory borders to make battles easier to read.
- Fixed option switches appearing on the far left in the main menu and during matches.
- Centered the fort-placement button label and aligned AI Map icons with their text.
- Added options outside the lobby are highlighted in violet.

Converted maps remain experimental. The separate experimental Map Editor is not included in this release.

## OpenZ-VK 0.2.21 (17 Nov 2026)

- Guests can send a grouped proposal for lobby settings. The host can review, accept or decline it; guests can replace or withdraw their proposal.
- Changing the official lobby rules clears outdated proposals. Accepted changes require both players to confirm readiness again.
- A top-down fort view lets you choose each cannon independently for the red and blue teams.

## OpenZ-VK 0.2.20 (17 Nov 2026)

- Improved multiplayer performance while units move and fight.

## OpenZ-VK 0.2.18 (17 Nov 2026)

- Set maximum dodge and boost durations and travel distances in the Unit Editor. Zero keeps the selected limit unlimited.
- A direction circle lets you adjust how likely units are to dodge in each direction, with percentages and a reset to the reference behavior.
- Saved combat profiles keep these choices. Shorter explanations make the Dynamics and Testing panels easier to use.

## OpenZ-VK 0.2.17 (17 Nov 2026)

- Updated the OpenZ-VK logo in multiplayer menus and map galleries.

## OpenZ-VK 0.2.15 (17 Nov 2026)

- Added the OpenZ-VK logo to the Unit Editor and in-game display.

## OpenZ-VK 0.2.14 (17 Nov 2026)

- Updated the main-menu logo and adjusted menu spacing around it.

## OpenZ-VK 0.2.13 (17 Nov 2026)

- Fixed the map gallery opening behind the multiplayer lobby and clicks reaching the wrong menu.

## OpenZ-VK 0.2.12 (16 Nov 2026)

- Added converted Z Original, Z Expansion and multiplayer maps, including Arctic terrain.
- Browse minimaps by terrain and sort the map list. Multiplayer offers balanced variants where available and warns when a map has no balanced version.
- Guests can inspect maps while the host chooses the battlefield.
- Improved the appearance of damaged bridges and made blue territory borders easier to see on City terrain.

## OpenZ-VK 0.2.11 (16 Nov 2026)

- Added converted Mayhem to the multiplayer map selector.
- Raised its rock obstacles to match the surrounding cliffs and improved its concrete ground and roads.
- Fixed the blue army percentage overlapping the team badge.

## OpenZ-VK 0.2.9 (16 Nov 2026)

- Improved multiplayer performance and match timing during busy battles and on congested connections.

## OpenZ 1.5 (17 Nov 2026)

OpenZ is a free remake of the original Z (The Bitmap Brothers, 1996), the real-time strategy game where flags and territory decide the battle and time is the only resource. Version 1.5 brings BRIDGE GAME, a new city level whose long bridges lie blown up from the start; two big tanks, the MAMMOTH and the BIZON (the only vehicle that can cross water); forts that crumble stage by stage; soft cloud shadows; TACTICAL PAUSE; the OpenZ Launcher, which keeps the Windows game up to date from the next version on; and many changes and fixes.

**Downloads:** `OpenZ_1.5_win64_part1_of_2.zip` and `part2_of_2` (Windows 10 / 11, 64-bit: unzip both into the same folder; the OpenZ Launcher is in the game folder), `OpenZ_1.5_mac_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (Apple chip and Intel), `OpenZ_1.5_linux_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (also for the Steam Deck; unpack both parts into the same folder), the source code in three parts, and `RELEASE_SHA256.txt` with its signature `RELEASE_SHA256.txt.sig` (the OpenZ Launcher checks it).

### New

- A new city level, BRIDGE GAME (level 18), the last card after level 17: the three long bridges in the middle lie blown up from the start, robots wade across, vehicles go round over the one bridge still standing, a crane can rebuild a bridge; a ruined harbour, half-sunk tower stumps and rusty containers in the water, the city's night storm, a briefing for each side, a line of each general on the level card, and an empty BIZON and MAMMOTH to take.
- UNIT EDITOR: two big tanks, the MAMMOTH and the BIZON, each driven by a Psycho, with their own voice lines, real moving tracks with worn, dusty links, lamps and glowing team strips at night, and dozens of flying pieces when destroyed. No factory builds them: place them in the Unit editor, or take the empty ones that wait on level 18.
- UNIT EDITOR: the MAMMOTH fires from two heavy barrels in turn and rams an enemy vehicle with a crew that comes close in front of it, rolling it onto its back. Enemy robots caught behind the rolling hull are crushed.
- UNIT EDITOR: the BIZON, the toughest and slowest tank of all, never backs away: it climbs onto an enemy vehicle or ground gun right in front of it, rides over it and crushes it flat. It is the only vehicle that can cross water, and even lava, which slowly burns it.
- Soft shadows of passing clouds drift across the battlefield by day and fade out at night and in the rain.
- Forts show their damage stage by stage: soot, cracks, breaches, broken parapets, smoke and fire, until a heavy ruin stands just before the fort falls.
- The big cannon on a fort's roof goes up in a towering geyser of fire with a column of flame and a shake of the screen when it is shot off a standing fort, and after a won battle the beaten fort's cannon is blown off before the final talk, leaving a burning ruin.
- Crocodile attacks: no more siren. A robot of yours nearby calls out a warning instead, in one of six lines.
- UNIT EDITOR: a DAY / NIGHT switch under BACKGROUND, track prints and dust on the Desert dunes and Snow field floors, and an eye button in the top right corner that hides and shows the whole interface, like F10.
- TACTICAL PAUSE in OPTIONS (on by default): press Space to freeze time, look around, give orders and change production, then Space again to go on. Switched off, Space goes to the last message as before.
- UNIT EDITOR: seven test explosions on the SPECIAL tab (COLUMN, FUEL, CHAIN, GEYSER, FLAK, SHOCK, BURST): drag one onto the field, or click it and then the field.
- Now and then a vehicle or gun that blows up in view goes up in one of four big new explosions, the heavy tank, the MAMMOTH and the BIZON every time (jeeps, light tanks, the GATLING and the GUN never), a turret thrown high may burst in the air, and every destroyed building sends out a shock wave.
- OPTIONS > GRAPHICS: a new row 3D PICTURE (SHARP, SOFT, SOFTEST) sets how small GRAPHICS QUALITY LOW draws the battlefield; menus and text stay sharp. LOW only, not on the Mac.
- OPTIONS > GAME: a new row ROBOT SIZE, under VEHICLE SIZE, draws the robots smaller, down to 60 %; only the look changes. The default is 100 %, as before.
- A repaired bridge comes back with see-through orange pieces flying into place like a puzzle while orange light sweeps over it; a repaired factory, radar or repair station comes back the same way.
- Every river, canal and swamp reflects the glitter of the sun and the light of fires and explosions, softly in battle and brighter in the briefings; the ripples on levels 17 and 18 are low and calm.
- The OpenZ Launcher (Windows), a small program in the game folder: start the game with it, and from the next version on it downloads, checks and installs each new version by itself; settings and saves stay as they are.
- A squad losing people on your screen calls for help on the radio with real urgency while the fight is still on, never after it has fallen or the duel is won.
- Machine gun and sniper bullets that hit sound like hits: one sound on a robot, another on metal, another on a building.
- Water mirrors the bridges, banks and units in it, and rockets and shells landing in it throw up white spray.

### Changed

- Missile cannons on fort towers fire half as fast (every 2.2 s); missile cannons on the ground are unchanged.
- A vehicle that captures a flag and has no further order rolls a short way off it to a free spot beside the flag.
- Captured or abandoned vehicles and guns fill into their new colour over a moment instead of switching at once.
- Crocodiles no longer stop and slowly surface before they strike: they swim straight in and lunge.
- When a tank or the mech blows up while its driver is still climbing out, the blast throws him clear: he lies stunned for a moment, then gets up.
- Heavy hits knock chips of painted armour off where the shell strikes, and the chips lie on the ground for a while.
- The smoke at a tank's muzzle and behind shells and rockets is a soft grey wisp instead of a row of white balls.
- Level 2 has one dust devil, a tall twisting column of sand with dust swirling round its foot.
- UNIT EDITOR: EXIT DRIVER sits in a picked tank's card, flags can stand on PLATFORM and TOWER decks and ramps, and towers and platforms collapse into concrete slabs and rubble with dust and sound.
- The fort's mega cannon wreck now shakes the screen when it crashes down.
- The Bizon and the Mammoth now wear desert paint like the heavy tank.
- MINIMAL UI: the OPTIONS tip now says that in a match the MINIMAL UI key (U, see CONTROLS) switches it.
- MINIMAL UI: in a match, H with nothing selected now switches it too, as H hides the panels in the Unit editor; with units selected, H still orders HOLD POSITION.
- While your squad marches, the one robot nearest a flag that is not yours runs off to take it, and the one nearest an empty gun by the way goes to man it; the rest keep walking.
- Units shoot at the guns on an enemy fort's towers as soon as the tower is within their reach, before the robots on the roof or anything else.
- Pits and ravines lower than the ground around them no longer block sight or shots; they still cannot be crossed.
- Bridges go down about as fast as in Z: an MLRS needs six volleys instead of eleven, and other weapons need fewer shots too.
- A destroyed bridge goes up in a chain of blasts, a long bridge in three big charges along its span.
- A crane repairs a bridge from the bank at its end instead of driving out onto the broken span, to a new construction sound, and you hear 'Bridge repaired' once.
- GRAPHICS QUALITY LOW leaves out the sun and fire glints on the water and draws the far scenery more simply, to run lighter.
- Grunts, Psychos, the jeep and the GATLING hit robots on foot harder.
- A missile cannon takes 40 % longer to build than a howitzer: 4:11 instead of 3:02.
- A transport ship sent to a spot where it cannot land flies to the nearest place where it can.
- The MAMMOTH and the BIZON: the driver rides up in the hatch for most of a fight, so a good sniper can pick him off.
- UNIT EDITOR: the zoom tools sit in the BACKGROUND box, the RED / BLUE / NEUTRAL buttons are bigger and show their team colour, the FPS counter sits in the top bar, and a paused fight darkens the corners.
- The dark smoke of a turret bursting in the air clears in a few seconds, and a fort taken by one of your units falls without a shock wave.
- The loading bar no longer stands still at the end: while the battlefield is built the screen says so. New loading pictures for level 2 and the CAR PARK card.
- Mac: lighter on big screens and older Macs. Macs with Intel or AMD graphics start on LOW, and the loading screen gets the graphics ready before the battle.

### Fixed

- Tanks no longer lose their hatch lid when they are hit hard.
- Crater marks fade softly into any ground, with no pale ring round the edge.
- Shell hits leave soft scorch marks with no ring round them.
- A tank stepping aside from a shell no longer throws up round pale balls of dust.
- The card of a selected tank or gun names its real driver, so after a driver swap it no longer looks as if a Grunt still drives it.
- Wrecks and wading robots sit in the water instead of on top of it.
- A vehicle with a track over the water dips that side into it, and a turret thrown onto the river's edge goes into the water instead of lying on top of it.
- Tanks and robots kick up the same soft dust everywhere, the Unit editor and the big tanks included, darker at night, with no round puffs.
- UNIT EDITOR: unit names show only when you point at a unit or pick it, instead of staying stuck over every unit, and a tank on a platform ramp lies along the ramp.
- GRAPHICS QUALITY LOW is much lighter on big screens: the battlefield is drawn at a smaller size there, while menus and text stay sharp.
- Slow graphics chips: the first start picks GRAPHICS QUALITY LOW, LIGHTEST FOR SLOW PCS and FRAME RATE LIMIT 30 by itself; shadows and the other lightest rows are off on LOW only.
- Linux: the game keeps a copy of your settings in its own folder and puts them back if they get lost.
- On the jungle level the gravel paths from the factories to the roads no longer fade away when you zoom out.
- Wrecks, thrown turrets, gun seats and the helmets and packs of fallen robots no longer hang in the air, and no fire burns in mid-air.
- The jeep's wheels have hubcaps instead of a hole in the middle.
- RESOLUTION: a left click picks the next larger size, a right click (or Shift + click) the next smaller one; with FULLSCREEN off the window always fits on your screen with its title bar.
- Choosing DX11 under GRAPHICS API really starts the game on DX11 (it used to stay on DX12).

### Experimental

- Touch screen and gamepad input (the TOUCH and GAMEPAD row on the ADVANCED tab of OPTIONS).
- Mac and Linux versions, as separate downloads.

CHANGES & UPDATES in the main menu lists every change, those of 1.4, 1.3, 1.2, 1.1 and 1.0 included, and opens with the main additions of 1.5.

---

## OpenZ 1.4 (7 Nov 2026)

OpenZ is a free remake of the original Z (The Bitmap Brothers, 1996), the real-time strategy game where flags and territory decide the battle and time is the only resource. Version 1.4 brings MAYHEM, a fourth difficulty that hides the battlefield under the fog of war; drivers who jump out of their tanks; new camera and build options; a faster game; and many changes and fixes.

**Downloads:** `OpenZ_1.4_win64_part1_of_2.zip` and `part2_of_2` (Windows 10 / 11, 64-bit: unzip both into the same folder), `OpenZ_1.4_mac_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (Apple chip and Intel), `OpenZ_1.4_linux_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (also for the Steam Deck; unpack both parts into the same folder) and the source code in two parts.

### New

- MAYHEM, a fourth difficulty after HARD: the computer plays as on HARD, and the whole battlefield starts under the fog of war. A drifting cloud opens wherever your units, buildings and flags have been, and ground you have explored stays open for the whole match. Enemies in unexplored ground stay hidden: on the battlefield, on the minimap, and under the pointer too (no box, name or health bar gives them away). MAYHEM keeps its own high scores, and the end screen names it. EASY, MEDIUM and HARD have no fog, and there is no fog row in OPTIONS.
- MAYHEM's cloud is drawn for each kind of planet: soft mist layers over the desert, rolling cloud banks over the city, the jungle and the volcano, all tinted like the ground below. The cover never stands still: it thins and thickens slowly, back and forth, so now and then you catch a glimpse of the ground underneath.
- MAYHEM: capture a radar and its fog opens in a wide circle round it (48 m), growing out smoothly over a couple of seconds.
- MAYHEM: the enemy builds 10 % faster. Every unit and gun in its fort and factories is ready in 90 % of the time the same one takes in yours (a grunt in about 65 seconds instead of 72). Your own build times, and EASY, MEDIUM and HARD, are as before.
- EXIT DRIVER for the light, medium and heavy tank and the mech (the button above the unit panel, or E): the hatch opens and the driver springs out fast with one quick flip and lands on his feet beside the hull, then walks off. For 30 seconds no robot climbs in by himself, so you can right-click the robot you want onto it and put in a new driver.
- A tank or the mech whose driver jumps out or is sniped stops dead in that moment and its guns fall silent: no more driving, turning or firing until someone climbs back in.
- Better drivers make better tanks: a light, medium or heavy tank or the mech with a driver who is not a grunt steps aside from incoming shells a little faster and turns into the step a little quicker. A small edge, not a new trick: grunt drivers and every other vehicle dodge exactly as before.
- Rally points from the minimap: after SET RALLY, a click on the minimap sets the rally point there, just as on the battlefield (a right-click works too with nothing selected), and Shift with clicks makes a route.
- OPTIONS, GAME tab: RANGE RINGS ON SELECTED UNITS. FADE, the default, shows the firing-range rings for about 2 seconds after you select, as before. ALWAYS keeps them on for as long as your units stay selected.
- Build menus have one REPEAT switch with three answers for when the list runs out: OFF (the factory goes idle), LAST (the last unit keeps being built, the default as before) or ALL (the whole list loops, each finished unit going back to the end). The computer never loops its lists.
- OPTIONS, GAME tab: three new camera rows. SCROLL SPEED (50 to 300 %) sets how fast the map moves with the keys, the screen edge and dragging. RIGHT-DRAG SCROLL: hold the right mouse button and drag to move the map; a quick right-click still gives the order. MIDDLE MOUSE, in place of FREE CAMERA: TURN VIEW, DRAG MAP, or DRAG MAP with Alt to turn the view. The defaults play as before, and if you had switched FREE CAMERA off you get DRAG MAP.
- Robots standing near the enemy fort's door with nothing to do run inside by themselves and finish the fort, as soon as no enemy robot, vehicle or ground gun guards the gate. Your own orders and HOLD POSITION come first, vehicles still go in only when you click, and the computer storms forts as before.
- UNIT EDITOR: the drop count has X10 and X20 beside X1, X3 and X5, so big battles are set up in a few clicks (X10 = 2 rows of 5, X20 = 4 rows of 5, neatly spaced).
- UNIT EDITOR: the NUKE grows a new glowing mushroom cloud with a hot core and fine detail. Its stem fades away first while the head still glows, and its column of fire is gone before the head starts to thin, so nothing bright shows through the fading cloud. Then the head thins out on its own, and the dust rolls out in puffs of many sizes that settle softly into the ground. The bomber that brings it shows only a light streak of speed. The nukes in the levels are unchanged.

### Changed

- One Windows download for everyone, in two parts instead of three: there is nothing to choose any more.
- Gatling: 10 % more range (16.5 m instead of 15 m) and 15 % more damage per shot (45 instead of 39). It fires as fast as before. Every gatling gets it, yours and the computer's; custom unit stats saved before 1.4 keep the old gatling until RESET STATS.
- Laser robot: closer to Z's feel. Its gun glows green for a moment before each shot, and the beam then flies a little quicker (45 m/s instead of 37.5 m/s) with a slimmer, crisper glow. Damage, range, fire rate and sound are as before.
- General EvilZod turns to face his target before he fires: his shots no longer leave before he has turned.
- General EvilZod: his power dash recharges twice as fast (7.5 s instead of 15 s; a veteran 6.5 s instead of 13 s). When his dash is ready, he is being shot at and no enemy is inside his shot range, he dashes at the nearest enemy within 25 m by himself. Your orders and HOLD POSITION come first, and while he guards the blue fort as its last defense he keeps his spot.
- Enemy health bars need a radar: while you own no standing radar, enemy robots, vehicles and guns show no health bar, not even when you point at them. Capture a radar and their bars fade in a moment later; lose your last one and they fade out. A radar flag both sides are fighting over does not make the bars blink. Your own units and empty vehicles and guns keep their bars, and the Unit editor shows every bar.
- The dramatic music comes in as soon as a fort is really under fire, yours or the enemy's: one tank, one missile launcher or one squad that can hurt the fort is enough, even from long range, and it stays while the fort is being hit. It is clearly louder than the battle songs and the strongest tracks play first. It still comes at most once every 5 minutes, and MUSIC off in OPTIONS still turns it off.
- A right-click on the enemy fort's door, the ground in front of its gate, or anywhere on its walls, roof or ramp sends your selected units in: a click area about eight times as big as before. A right-click on its tower guns, its big roof gun or its roof sniper still attacks them.
- STOP sits at the end of the build progress bar, beside the unit it stops (it was in the bottom row), and a small X beside SET RALLY clears the rally points in place of the wide CLEAR RALLY button.
- Camera: when the game slows down for a moment, the map lags behind less and has less to catch up. While the game runs smoothly nothing changes, and the scroll, zoom and turn speeds are the same.
- Level 7's card on the battlefield screen plays its familiar flight over the volcano, recorded again sharp and smooth (the old clip froze now and then).
- The loading screen now gets a level ready before it comes up (level 7 used to stutter through its first briefing). On the very first start of this version the loading screen can wait once, up to 30 seconds, with its bar moving.
- MAYHEM: HEAD START's extra vehicles are locked off (MAYHEM was too easy with them). On EASY, MEDIUM and HARD, HEAD START works as you set it.
- MAYHEM: enemies and empty vehicles come into view smoothly at the edge of the fog instead of popping up.
- General EvilZod's win lines after a kill come much less often: he no longer has one for nearly every kill.
- After jumping out of a vehicle, the driver always brings his gun up quickly once he lands, whatever kind of robot he is.
- No unit keeps shooting at a vehicle once its crew is out, not even a fort's guns or the computer's units: they turn to real targets.
- A robot killed by a rocket falls by his death only, without the hit wobble fighting it.

### Faster

- The game runs faster: the same battles take about 10 to 20 % less work from your computer, so busy views keep a higher frame rate.

### Fixed

- Radar voices tell the truth: "RADAR ACTIVATED" no longer shows for a ruined radar, "Radar lost." really plays when your last radar is taken (and never while another one of yours still stands), and it always pairs with "Radar is back online." when you win one back. Voice lines no longer talk over each other.
- A turret blown off a tank or a gun still spins through the air; once it touches down it slides a little at most and then lies still: no more rising, hopping or sliding up a slope.
- Level 7: each time a lava pterodactyl swoops down to attack where you can see it, it screams once, with one of three new screams picked at random and never the same one twice in a row. Before, an attack now and then came with no scream at all, or with one that did not sound right.
- UNIT EDITOR: General EvilZod is offered only for the blue side, and Alan and Brad only for the red side (they were also listed under NEUTRAL).
- The main menu shows the right version number (1.3's menu still read 1.2).
- The level-select screen's blurred background is now a smooth soft blur; before it showed big flickering blocks.
- After the briefing, the fog of war now eases in slowly and smoothly (about 1.6 s) instead of snapping in.
- The rank star in the unit panel no longer stays huge after the HUD has been hidden.

### Experimental

- Touch screen and gamepad input (OPTIONS, ADVANCED tab, the TOUCH and GAMEPAD row).
- The Mac and Linux versions, as separate downloads. Both were made on a Windows PC and have not been tried on a real machine yet.

CHANGES & UPDATES in the main menu lists every change, those of 1.3, 1.2, 1.1 and 1.0 included, and opens with the main additions of 1.4.

---

## OpenZ 1.3 (4 Nov 2026)

OpenZ is a free remake of the original Z (The Bitmap Brothers, 1996), the real-time strategy game where flags and territory decide the battle and time is the only resource. Version 1.3 brings level 7, the Volcano, with lava that burns robots, erupting volcanoes, lava dragons and its own briefing scenes; General EvilZod as a hero for the blue side; a nuke in the Unit editor; and many changes and fixes.

**Downloads:** `OpenZ_1.3_win64_part1_of_3.zip`, `part2_of_3` and `part3_of_3` (Windows 10 / 11, 64-bit: unzip all three into the same folder), the faster Windows build (experimental: the parts named `OpenZ_1.3_win64_FASTER_EXPERIMENTAL_...`, unzipped all into one folder of their own), `OpenZ_1.3_mac_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (Apple chip and Intel), `OpenZ_1.3_linux_EXPERIMENTAL_part1_of_2.tar.xz` and `part2_of_2` (also for the Steam Deck; unpack both parts into the same folder) and the source code in two parts.

### New

- **Level 7, the Volcano.** Pyro Technics, the classic volcanic level, returns in 3D, playable on both sides, as the card after level 2 on the battlefield screen (now four cards). A central road runs between two forts with a maze of rock on either side, ash-dark ground and glowing lava that bubbles and pops, brightest at night. Grey rock pillars and volcanoes stand round the map, and some of them erupt now and then with fountains, smoke, rumbles and lava bombs that glow while they are hot. Hot air wavers over the lava, the lava cools towards its shore, the roads have faint worn centre dashes and darker gravel tracks from the doors, and an empty medium tank waits in two corners to be captured.
- Level 7 has four new music tracks, its own day and night sounds and a new loading picture of its sunrise. Zod and General EvilZod each have a line for the new card on the battlefield screen.
- **LAVA BURNS ROBOTS** (OPTIONS, on by default): on your direct order robots walk into the lava the shortest way, slow down, glow from the feet up and melt if they stay about 12 seconds. One of them complains as they go in, and robots left in the lava with no orders walk back out to the nearest shore. A robot that dies in the lava sinks with the glow climbing from its legs. Vehicles and the computer never go in. Switched off, lava is a wall as in the original.
- **Level 7's own scenes.** In Zod's briefing Alan and Brad soak in a hot tub among the volcanoes while a blue robot wades past. In EvilZod's briefing he marches BS-01 straight through the lava ("The floor is still lava, sir."). Winning as red, Alan and Brad toast the win in their hot tub with a clink of their cans. Both briefings play in the corner window over the full-screen lava fly-over.
- **Volcanic wildlife.** Lava dragons fly over level 7 in place of the pterodactyls. Their flame burns every robot under it, of both teams, but a healthy robot never dies of one pass, and they hate flying shuttles but never bring one below a quarter of its health. The huts are lava nests with a glowing cave that break into an open crater, home to raptors, mini raptors, pig dinos and yellow worms.
- **General EvilZod, a hero for the blue side**, in the Unit editor: nearly twice a robot's height in team-coloured armour with a cloak and an oversized shotgun. His shot is a short burst of pellets with a muzzle blast that hits every robot close in front of him, throws sparks off vehicles and guns, throws back the robots it kills up close and rocks the vehicles it hits. His power dash leaves energy ribbons, afterimages and a scorched trace, with a half-shield in front, and skids to a stop before he fires. Between fights he looks around and reloads; he has his own voice lines; and when he falls, electric arcs run through him and he bursts apart, cloak and all.
- **General EvilZod in the levels.** Playing blue, after a lost match he waits in front of the blue fort on the retry. Playing red, once blue holds nothing but its fort after 10 minutes, he comes out once as its last defense and fights the enemies in his range on his way out. Once he is killed, he does not come back in that match.
- **UNIT EDITOR: NUKE** in the dock's extras: drag it onto the field and the bomber from the level endings drops it there, one every 30 seconds (the tile shows the time left). Everything within 30 m is destroyed, and from 30 to 45 m everything is badly damaged (it loses 75 % of its full health at 30 m, down to 25 % at 45 m), both teams alike, whoever drops it. The placement shows both rings. The nuke of the levels is unchanged.
- **UNIT EDITOR: two light floors** in BACKGROUND, Snow field and Desert dunes. On them the field marks are drawn in dark ink, so team colours, rings and labels stay easy to read.
- The computer mans empty guns it passes on its way or finds near its border, one squad per gun, and never pulls a squad off a flag run or out of a fight.
- Units shelled by a fort tower gun move to a spot from where they can shoot back.
- **New voice lines**: complaints about the lava, help calls under fire, wipeout lines on a big boom, more menacing pyros, and Alan and Brad's remarks after a hard shuttle landing.
- **FRAME RATE LIMIT** has two new choices, 40 and UNLIMITED (VSYNC); 60 stays the default.
- **New GRAPHICS rows for slower PCs**: SUN SHADOW STEPS, SMOOTH FRAMES ON SLOW PCS, GRAPHICS API, MASS BATTLES, SHADOWS, AMBIENT OCCLUSION, TREES AND PLANTS, WRECKS AND DEBRIS, and one LIGHTEST FOR SLOW PCS switch. Every row starts on the usual look. FPS COUNTER has a DETAILED setting.
- **Mac (experimental)**: one download that runs natively on Macs with an Apple chip and on Macs with an Intel processor.

### Changed

- The jeep is drawn 8 % smaller, so it no longer looks as big as a tank; its speed, health and size on the map are unchanged.
- Robots driving a jeep and robots on the gatling, howitzer, missile cannon and gun are drawn bigger, and the big robot types sit further back in the jeep, behind the windscreen. The grunt in the top hatch of the light, medium and heavy tank is drawn a little bigger.
- Vehicles leaving a factory or the fort shrink much less in the doorway: a tank now leaves at about 80 % of its size instead of about 60 %.
- Fort cannon: a strong armoured neck with two heavy chrome rams lifts the head, and the head rises and drops together with the barrel.
- Shots between the ground and a fort tower or a platform deck fly over the wall to their target, both ways, and shots at fort tower guns fly up to the gun on the tower top.
- The nuke's shockwave is a soft, half see-through ring that stays one smooth curve over hills and mountains.
- Grunts carry gun-metal grey rifles with a real metal shine instead of yellow ones.
- Flags: the cloth turns to face the camera on every level, and level 7's grey flags send out a soft ring so they are easy to find on the dark ground.
- Medium tank: it reloads 15 % slower (1.30 s), so a heavy tank wins a straight one-on-one again. It still beats a light tank.
- Grenades hit 15 % harder, and their blasts are drawn bigger, closer to the area they really hurt. Their range and the area they hurt are unchanged.
- A destroyed factory no longer comes back with a finished unit: it stands again after 10 to 11 minutes, empty and idle.
- Shuttle: about one crash landing in three is a really hard one, with more sparks, a louder crunch and a bigger shake. It costs a quarter of the ship's health but never destroys it. The pieces of a destroyed shuttle tumble as they fly.
- A destroyed gun or howitzer spins for about 30 % less time before it lands and burns a moment longer.
- Fire: the lower hull and tracks of a burning vehicle glow hot in the flames, on every map.
- The camera feels the same at any frame rate: quick wheel notches all count, a touchpad zooms smoothly, and the pan moves evenly.
- The game draws its scenery in a lighter way and runs smoother on slower PCs, with the same picture and the same rules; mouse-over on big maps is smoother, and on slower PCs the main menu picks a lighter copy of its fly-bys by itself.
- Faction screen: Zod comments on your pick only the first time; after that a pick goes straight on to the level selection.
- Playing the blue side, the mouse cursors are blue (the same shapes and sizes).
- General EvilZod speaks a touch louder in the blue briefings and scenes.
- Orders: a unit that cannot hurt what you right-click walks there instead of standing still, and only the robots that take an order answer it.
- Heavy tank: when it stands idle right beside a rock, it shoots the rock it is clipping.
- Unit editor: General EvilZod is offered only for the blue side, and Alan and Brad only for the red side (also in level 16's blue start).

### Fixed

- Car Park: the stop signs face the camera and read the whole word STOP, and the warning about stolen vehicles comes only once an enemy robot has really climbed into a vehicle there.
- Destroyed guns on fort towers burn dark and fall apart like other gun wrecks instead of flying off white.
- Flying wrecks: a destroyed fort cannon, tank turret or tower gun top lands where it flies, without a snap or a jump, turns evenly through its flight, and its broken pieces stay and settle instead of vanishing at once.
- Vehicles and wrecks no longer end up stuck in the ground, and CLEAR FIELD in the Unit editor removes every one of them.
- The help call's portrait stays up long enough to click, and a cut-off call ends with SIGNAL LOST.
- Linux: the main menu's fly-bys play, and the RESOLUTION row reaches every size the screen offers, 4K included.
- Level 7, winning as blue: the circle round the nuke smoke has a soft edge.
- Level 7, winning as red: the hot tub ending plays, and no broken piece of the fort cannon hangs in the air over the fire.
- The main menu's very first start no longer crawls.
- General EvilZod: his death pieces are his own parts, his cloak falls with him instead of hanging in the air, and he no longer clips the fort door when he comes out.
- Unit editor: EvilZod's cloak holds still while you drag him from the dock.

### Experimental

- Touch screen and gamepad input (OPTIONS, ADVANCED tab, the TOUCH and GAMEPAD row).
- The Mac and Linux versions, as separate downloads. Both were made on a Windows PC and have not been tried on a real machine yet.
- Faster Windows build (experimental): besides the normal download (Mono) there is a faster one (IL2CPP), about 20 % faster on weaker PCs. Start with the normal one; if it feels slow on your PC, try the faster one, and if anything feels wrong in it, go back to the normal one.

CHANGES & UPDATES in the main menu lists every change, those of 1.2, 1.1 and 1.0 included, and opens with the main additions of 1.3.

---

## OpenZ 1.2 (29 Oct 2026)

OpenZ is a free fan remake of the original Z (The Bitmap Brothers, 1996), the real-time strategy game where flags and territory decide the battle and time is the only resource. Version 1.2 lets you play the blue side, General EvilZod's faction, and brings a Unit editor, a new medium tank, new looks for five units, a computer opponent that flies shuttles and repairs its vehicles, new voice lines, many fixes and an experimental Linux version beside the Mac one.

**Downloads:** `OpenZ_1.2_win64_part1.zip`, `part2` and `part3` (Windows 10 / 11, 64-bit: unzip all three into the same folder), `OpenZ_1.2_mac_EXPERIMENTAL.tar.xz`, `OpenZ_1.2_linux_EXPERIMENTAL.tar.xz` (also for the Steam Deck) and the source code in two parts.

### New

- **The blue side**, a full faction of its own: General EvilZod of Evil Takeover Industries, as confident and strong as Zod, with his small, easily scared sidekick BS-01 (no mouth, big glowing eyes). Play all three maps from the blue fort while the computer plays red.
- **A faction screen** before every level: PLAY opens two recruiting posters, General Zod of ZodCorp for the red side and General EvilZod for the blue side. Point at a poster to read its general's dossier card; Zod has a word to say about your pick.
- EvilZod's own scenes in his comms window: a briefing over a fly-over of each map; when the red fort falls, his World-Domination-inator drops a blue nuke on it, then his victory scene; when your fort falls, his defeat scene. On the level selection he has his own lines for each map.
- **A new vehicle, the medium tank**: between the light and the heavy tank, built right after the mech in every fort and factory that builds the mech. A little tougher and slower than the mech, it fires the light tank's cannon with a hard turret kick, speeds up when it manoeuvres under fire and aims a little less surely until it becomes a veteran. The computer builds both, about one of each.
- **New looks** for the heavy tank, the light tank, the MLRS, the mech and the gun: the same size, weapons and behaviour, with their own pictures in the build menu. At night the new mech's blue eyes light the ground like a jeep's headlights. In the levels every unit uses its new look.
- The mech's machine gun now fires at robots between its rocket salvos, and a badly damaged mech can lose it. For the extra gun the mech has 5 % less health, and the build menu calls it a "Mech with rockets and a machine gun."
- **Unit editor**, a new main menu section under PLAY: place the units of both teams on an empty field, add flags, an obstacle and grenade crates, and watch them fight on their own. Compare their stats in four sets (OpenZ, ZodEngine, Z-Wiki and your own Custom numbers), and save and load your setups.
- **Custom unit stats in the levels**: once you have saved Custom stats in the Unit editor, the UNIT STATS switch over DEPLOY (key N) plays any level with your numbers for both teams. Custom matches stay out of the high scores.
- The computer opponent uses shuttles now: it flies squads to flags nobody defends. It also sends its damaged heavy vehicles to its repair station and back, and guards its border flags.
- The shuttle shows who is inside and how many, on its card and over the ship.
- A wrench key pops up above R while a damaged vehicle is selected and you own a repair station: one click sends it for repairs and back.
- HIGH SCORES count the wins of both sides, and every row shows the general who won it, ZOD or EVILZOD.
- New voice lines: 15 repair lines for the vehicles, 10 for the mech, 22 for the medium tank, 10 more for the pyros, and "No way!" and friends when a lone robot is sent against something far stronger. As in the original Z, the announcer now also says "Radar activated." and "Your fort is under attack!", and a robot that takes an empty vehicle calls "Vehicle captured!".
- CHROMATIC ABERRATION in the graphics options (off by default): a soft lens fringe towards the edges of the screen.

### Changed

- Flags are easier to see: lamps and glows at night, coloured rings by day.
- Level 16, the Jungle, zoomed all the way out: the land now runs on beyond the map's edge with old ruins, groves, hills and swamps, and the camera no longer drifts far past the map's sides. The widest zoom there is a little closer.
- Snipers are a little weaker, and grunt and psycho rifles now hurt them. Jeeps now and then shoot the drivers out of light tanks, medium tanks and mechs too.
- FREE CAMERA is now on by default (OPTIONS, GAME): hold the middle mouse button to turn and tilt the view. If you had switched it off, it stays off.
- The closest zoom stays a view of the battle; with FREE CAMERA a low tilt pulls the camera back.
- The OPENZ DISCORD button in the main menu uses an invite that does not expire.
- Every tank, the MLRS, the mech and the gun now kick back on every shot and settle again, and the turrets and the MLRS's launcher turn smoothly between targets without shaking.
- Tracks follow the ground over slopes, bumps and bridge ramps and roll as the vehicle drives. The medium and heavy tanks' tracks are a dark military grey, and a standing tank's tracks stay still while you zoom.
- A destroyed gun falls apart at once, and wrecks stay where they lie while you look at them; they sink only once the camera has moved away.
- In the briefing fly-overs the robots are on the phone or drinking rocket fuel until you get control, and the fly-bys behind the main menu were filmed again with the new looks.
- Unit editor: a RESET STATS button, simple windows like a game's menus, room for 200 units a side, a right click that never moves the camera, and CLEAR FIELD also clears wrecks and debris.
- The blue side: EvilZod's HQ has a military base wall and a steel deck floor, his Car Park briefing's view from above turns slowly, the SHUTTLE switch (key U) works for blue too, and the Car Park has an empty shuttle on each side. Head start vehicles always park clear of the shuttles.
- Pictures: every vehicle and gun picture in the build menus has the same desert tan look and size, the empty units in the Unit editor share one clean grey look, and the shuttle's pictures are relit to match the others.

### Fixed

- The drivers of the crane and the APC can be shot when they come up to fire; the empty vehicle can then be captured.
- Shift orders add to what your units are already doing, and robots walking out of a vehicle can be selected at once.
- The hand-grab cursor over grenade crates, as in the original Z.
- Kill cheers and quips are heard again in big fights, and the "Boom!" cheer comes right after a big enemy vehicle or gun is destroyed.
- A destroyed MLRS's tracks fall apart, and a factory's build time shows at every zoom.
- No black screen when a level starts without its fly-over. Every fly-over shows the rising sun from its first picture, and with CALM MODE on a level no longer starts under a white layer.
- Repairs: vehicles sent with R reach every repair station, take turns on the pad and come back to where they stood.
- New vehicles leaving a fort or a factory no longer poke through the door, and the mech's standing feet no longer slide when it turns.
- Once the match is won or lost, units can no longer be selected or given orders, and the battlefield screen's comms card is gone as soon as the loading screen comes up.
- Playing the blue side, every vehicle and gun picture is in blue paint (also with YOUR TEAM COLOUR set to blue).
- The Jungle far out: no grey curtain over the land, the mist runs on to the horizon, the rain splashes land out there too, and the thick jungle beyond the map's rim stands on the ground again.
- The mech's broken move line is replaced, and the announcer's radar line fits: "Radar online." at the first radar, "Radar is back online." only after every radar was lost.
- The game no longer stops for half a second the first time a robot pulls out a phone or a drink.
- Looks: health bars are a very slightly darker green, empty light tanks look like the old empty light tank again, and the new MLRS has a closed hull between its tracks.
- Unit editor: dragging from the dock always picks the unit up, the grenade crate opens, pops and bursts as in the levels, field items answer with the click sound, and nobody calls out winning or losing.

### Experimental

- Touch screen and gamepad input (OPTIONS, ADVANCED tab, the TOUCH and GAMEPAD row).
- The Mac version.
- The Linux version.

CHANGES & UPDATES in the main menu lists every change, those of 1.1 and 1.0 included, and opens with the main additions of 1.2.

---

## OpenZ 1.1 (21 Oct 2026)

The first big update to the faithful open-source 3D fan remake of **Z** (The Bitmap Brothers, 1996). OpenZ 1.1 opens a third battlefield, **Level 16: Jungle**, where **Alan & Brad** finally join your army as a hero squad and their **shuttle** becomes the first unit in OpenZ that flies. On top of that: sniper headshots, jeeps that run robots over, high scores and army ranks, a smarter computer opponent and a long list of polish and fixes on every level. Free as always, never sold, 100% original assets.

In the game, the **CHANGES & UPDATES** screen of the main menu opens with the biggest additions under **NEW IN 1.1**, followed by every change OpenZ makes to the original game.

**Downloads:** `OpenZ_1.1_win64.zip` (Windows 10 / 11, 64-bit), `OpenZ_1.1_mac_EXPERIMENTAL.zip` (Mac, experimental) and the source code in parts (`OpenZ_1.1_source_part1.zip`, `part2`, ...: unpack all parts into the same folder).

---

### New

#### Level 16: Jungle

- A third battlefield: **Level 16, Jungle**. It sits between Desert and Car Park on the battlefield screen, which now shows three levels.
- Its own world: ruins and overgrown pyramids, huts, campfires and lamps, waterfalls, swaying rope bridges, a cracked old road and gravel paths from the factories and forts to the road.
- Jungle life: **crocodiles** wait in the deep swamp pools and take one robot from a squad that wades through, rolling him under or diving away with him. Robots near a hunting crocodile hurry to the bank, and their routes keep out of the swamp.
- Parrots, snakes and small animals that come out of the huts, and **monkeys** on the steps of the big temples that run off when danger comes near. Birds and monkeys leave at night and in the rain.
- Jungle weather: daytime rain with puddles on the paths and the low grass, wind in the plants, wet ground.
- Tall trees that stand in the way can be shot down, like rocks: they fall and leave a stump. Two overgrown pyramids can be destroyed.
- When a fort blows up in the jungle, the shock wave throws the trees around it and the birds flee.
- The wobbly rope bridges creak, knock and strain as units cross them, louder with heavier vehicles.
- Its own spoken briefing: Alan and Brad on their sun loungers, a sunrise flyover with birds crossing the sun, and a crocodile chase.
- Its own **WIN and LOSE endings**: Alan and Brad on their loungers watch a fort go up in a mushroom cloud, the enemy's when you win, their own when you lose.
- Two preview flybys, a sunrise battle and a night battle, on the Jungle card of the battlefield screen and in the main menu's background (the Desert always plays first).

#### The playable shuttle

- Alan and Brad's **shuttle** stands beside your fort on Level 16, in team colours, with lights and exhaust smoke. It is there on Easy and Medium; switching off the **SHUTTLE** box on the battlefield screen (on by default) leaves it out.
- It carries one squad straight over swamps, cliffs, forts and trees, then lands and lets them out at its back.
- Squads board and leave through an animated ramp at its back, like the troop carrier. Boarding, unloading and the door are quick, so it keeps up with real gameplay.
- You can order the squad out right at touchdown, even after a crash landing: they step out as soon as the shuttle has righted itself.
- A real flying machine: engine jets, a soft dust cloud under it, a gentle hover, smooth speeding up and slowing down with tilts in the turns, climbing over hills, forts and trees, trees bending under it and birds flying clear.
- Its legs fold flat under the belly in flight and come down again before it lands.
- Its shadow on the ground shows where it will come down, and turns red where it cannot land; Alan tells you when a spot is no good.
- Its route is drawn from the shuttle in the sky down to the goal. Hold **Shift** to give it several points: it flies the whole route and lands at the last one.
- Soft, springy landings with a landing mark and dust. Rough landings bounce, shake the camera and right themselves.
- Lights and searchlights at night.
- It smokes when damaged, and a clean landing on the repair station fixes it.
- Shot down in the air, it goes up in a big blast: it breaks apart into burning pieces, a handful of rocket fuel cans (Alan and Brad's favourite drink) fly out and clink down, and everyone aboard dies, their bodies thrown up and around before they fall with the wreck. Robots still on the ramp when it is destroyed on the ground survive.
- An easter egg: double right-click a far spot and the shuttle does a **kickflip** on the way, rolling forward through the air like a corkscrew, with ribbon trails and a long whoosh. It is a real corkscrew dash with a clear whoosh and the shuttle is harder to hit during it. On long flights under fire it now and then dodges like this by itself, with new quips.
- Landing spots are fair: the legs always stand on dry ground, and it never lands on a flag or a gun.
- Robots leaving it always finish their walk out before they fight or can be hit; their selection rings appear once they are really out.
- On **Level 17: Car Park**, an empty shuttle stands in the car park on every difficulty for you to take, and on Easy and Medium the SHUTTLE box parks one by your fort too. The computer does not fly shuttles yet.

#### Alan & Brad: hero squad

- On Level 16, **Alan & Brad join your army** as a hero squad of two. They start on their sun loungers by a campfire.
- Much tougher than Grunts: they hit far harder, shoot further and repair themselves by 20% of their health a minute, up to full (the unit panel shows SELF-REPAIR 20%/MIN). Alan carries 5 grenades.
- Their own icons and voice lines. They drink rocket fuel when no enemy is near.
- They only board vehicles or guns when you order it.

#### All levels

- **Sniper headshots:** a Sniper's hit on a robot on foot is a headshot 15% of the time and kills at once, even a Tough. The head pops off with its own sound, the body drops where it stood, and your sniper sometimes calls it out. Sniping drivers works as before.
- A kneeling or lying Sniper is a smaller target: rifles, lasers and guns hit him less often and blasts hurt him less.
- **Jeeps run robots over:** jeeps on both sides drive at Toughs, Lasers, Electrobots, Snipers and Alan & Brad to run them over instead of standing in a gunfight (Grunts, Psychos and Pyros only up close), then drive back to where they were. Your move orders always come first. A Laser or a hero often shoots the driver of a jeep charging at him, and a Tough stands his ground and fires at it, so it is a fair fight.
- **Pyros burn buildings:** hold **Ctrl** when you order the attack, and Pyros set buildings and bridges on fire (without Ctrl nothing changes).
- **High scores and ranks:** every battle ends with a score and one of 14 army ranks, from Private to General, shown in one line on the end screen; only a win makes you an officer. A **HIGH SCORES** button (key **T**) on the battlefield screen shows the ten best wins of each level and difficulty, with rank, score, time, kills, losses, units built and zones. Kept on your computer only.
- **Ready guns:** finished guns wait as small READY icons beside their building. Click one to place it, or drag it straight onto the map.
- A selected gun's range ring greys out the ground it cannot hit behind rocks, cliffs and buildings. Its dashed sector lines are drawn only round real blind spots, so a gun with clear ground all round (often the howitzer) shows no lines at all.
- A factory you capture that still runs its default production shows a gently pulsing "!" on its badge until you have set its production and its rally point; pointing at it tells you what is still to do, and clicking the badge opens its production.
- Neutral flags are marked now and then by a soft ring of light on the ground, so they are easier to find.
- Robot bodies thrown by a blast whoosh through the air and land with a metal thud.
- The laser robot's shot lights the ground at his feet with a short green flash.
- New radio calls in the commander's window, and new robot answers such as "Yes sir!" and "Affirmative"; the grunts say "Grunts reporting!" and "Unit ready!".
- A tip for slow computers: when the game runs slowly (never in the first two minutes), a one-time note suggests lighter graphics; clicking it pauses the game and opens the graphics settings.
- An OpenZ Discord link in the credits and under the bug-report button.
- The CHANGES & UPDATES screen has a new **NEW IN 1.1** part with the major additions.

---

### Changed

#### Units and combat

- A Tough's rocket shot looks heavier: the bazooka kicks back harder, his upper body rocks and his free arm swings with it, while his boots stay planted.
- A Tough holds his aim through a kill, then turns smoothly to the next target (no more twitching between targets).
- Toughs and Snipers no longer step aside from shells and grenades: they stand and fire. Other robots step aside less often.
- Grenades: the blast is drawn at its real size, reaches a little wider and does 15% more damage. A direct hit on a vehicle does full damage, a near miss a little less.
- The burning ground a Pyro leaves slowly hurts enemy units that stay in it (a little every second; never your own units).
- A unit that becomes a veteran gets back 15% of its health (never over full).
- Tank and mech drivers who come up through the hatch now fire their own weapon (a laser driver fires a laser); other drivers fire a rifle, like the crane driver. No driver comes up on a bridge or in a fort or factory door.
- The defender on a fort's roof is now a sniper: longer range, and he still throws grenades when he has no clear shot.
- Units ordered into the enemy fort run straight in through its door, without dodging or waiting for each other.
- Units walk or drive round a rock when the way round is short, instead of blasting it.
- Robots' feet stay planted on the ground while they walk.
- Robots under fire no longer leave a fight on their own to grab a flag (a flag you click is still taken).
- The shuttle has 20% more health.

#### Computer opponent

- The computer now and then gathers a strike group in front of its fort and sends it together at your biggest army (after 8 minutes of play; can be switched off in Options).
- It builds a wider mix of units: from minute 8 on also heavy tanks and missile launchers, and Toughs, Psychos and Snipers in turn instead of mostly Pyros.
- On **EASY**, its big decisions come about 30% slower.

#### Wrecks, explosions and effects

- Light and heavy tanks break into real broken pieces of their own charred paint, with torn tracks and a loose wheel.
- A destroyed fort roof cannon crashes down heavily with dust and a concrete thud and breaks into broken pieces of dark, scorched metal in its own paint. The fort then shows a wrecked, burnt mount instead of a bare platform.
- Big falling pieces (vehicle wrecks, blown-off turrets, thrown robots, building chunks) never end up inside rocks, guns or buildings; a wreck piece in a unit's way settles into the ground and fades as the unit reaches it.
- A big wreck or fort cannon that comes down on a tree knocks the tree over.
- Debris and vehicle parts that fall into water splash, make rings and a sound, and rest partly under the surface.
- The fires burning on wrecks and ruins each flicker in their own rhythm instead of all blinking together.
- Fort explosions: the shock wave runs over hills instead of into them, and the dust is a soft fog that fades in and out.
- Dead robots and their parts slowly fade to a paler, greyer team colour, so they are never mistaken for live units.
- The Car Park preview flyby in the main menu and on its battlefield card is new: the red side fights back with every vehicle round its fort, and the fort falls in the new explosion.

#### Interface and controls

- The in-game interface can be rearranged by dragging its panels; the layout is remembered.
- A new key (**U**) hides and shows the bottom interface panels during a game.
- With a build menu open, **R** sets the factory's rally point (R again cancels); otherwise R repairs as before. The CONTROLS list shows both.
- Build menus: a bigger close button, a wide green SET RALLY button with a map pin, and PLACE now sits right after the guns with the waiting gun's picture.
- While a build menu is open, the message popups at the top stay away.
- The green area where you may place a gun looks cleaner and calmer: soft cells that match the real gun spots, faint "+" marks, rounded corners and an edge that fades out beside trees; it lies smoothly on craters and slopes.
- Gun range rings look exactly like the units' range rings (the same dotted ring, only the size differs).
- Move-order waypoint dots are dimmer at night.
- The closest zoom is a little less close and the widest zoom a little less wide.
- The interface scale starts at 100% on every screen. A scale saved by 1.0 is reset to 100% once; a scale you then choose in Options is kept.

#### Graphics and performance

- The MEDIUM and LOW graphics presets are lighter for weak computers; HIGH is unchanged.
- The frame counter (when switched on) also shows the processor and graphics time of each frame.

---

### Fixed

- Snipers walk up, stop and fire: no more walking back and forth, and a sniper lies down only where he will stay for the rest of the fight.
- Toughs walk up, stop and fire: no more walking back after a dodging target or creeping after every kill.
- The Electrobot stands and fires when an enemy is in range instead of dodging back and forth.
- Units zig-zag and swerve far less on the way to their destination.
- A unit following a slower one (for example a mech behind a slow tank) keeps its pace calmly instead of stopping and starting.
- When one member of a squad is left far behind, he becomes a squad of his own instead of stretching the selection frame across the whole screen.
- When a group passes a free flag or an empty vehicle, one robot (the closest) now always takes it.
- No more short stall when a very large group gets one order.
- Drivers can no longer be shot out of their vehicle on a bridge or in a fort or factory door, where the empty vehicle used to block the way.
- A new vehicle coming out of the factory door carries its driver and crew at the right size and place the whole way.
- The rounds of a fort's roof defender start from his rifle (they could start several metres above him).
- Robots killed by an explosion are thrown at the moment of the blast, not half a second later.
- Vehicles and guns explode the moment the shot that kills them hits (a missile salvo could destroy a tank more than a second late).
- Explosions dig craters on every level when deformable ground is on; a crater on a road shows broken paving.
- A broken fort cannon's pieces no longer rest inside each other.
- The forts' big cannon rides on heavy hydraulic rams under its head, seen when you look into the fort from low with the free camera.
- Vehicles shake far less near shores.
- Waypoint dots no longer sink into the ground.
- Drag-selecting over a fort or factory no longer opens its build menu.
- The factory reminder's tip sits right under the "!" on the badge, and its ring no longer touches the word TECH.
- With NIGHT & RAIN switched off, every map stays in daylight with no rain or storm (the Car Park still had them), and at night the picture brightens to day smoothly over a few seconds instead of in a flash.
- On the LOW graphics preset, tree shadows fade out smoothly at the widest zoom instead of popping.
- On the battlefield screen, the commander names a level only after you click its card (not when the screen just opens or when you only point at a card).
- The news announcer at the start of Desert and Car Park starts a moment after the briefing window opens, so its opening jingle is no longer lost while the level loads.
- No load or unload pointer while the shuttle is in the air.
- Fire puffs on a burning shuttle sit on its hull.
- Missile cannons aim the right way round.
- The shuttle never shows its inside up close to the camera.
- Robots leaving a troop carrier always finish their walk out before they fight or can be hit.
- Zod's rocket-fuel win joke now has a can and two giggles.

---

### Options

New settings rows (default in brackets):

| Setting | Default | What it does |
|---|---|---|
| **FREE CAMERA** | OFF | ON = hold the middle mouse button to turn and tilt the camera; the controls list then names it. |
| **FRAME RATE LIMIT** | 60 | 30 or 60 frames a second. |
| **RESOLUTION** | your screen's own | A lower resolution for slower computers. |
| **ENEMY STRIKE GROUPS** | ON | OFF = the enemy sends single units only. |
| **FRIENDLY UNITS OVERLAP** | NO | YES = your own units may pass through each other, as in the original game (they still go round buildings and rocks). The computer's units do too, so one grenade or shell can hit a whole bunch of them. |
| **FAST UNITS PASS SLOW ONES** | OFF | ON = faster units overtake slower ones. |
| **TRACKPAD SCROLL** | ZOOM | MOVE MAP = a two-finger swipe moves the map, Ctrl / Cmd + scroll zooms. |
| **SHUTTLE ORDERS** | LANDABLE SPOTS ONLY | ANYWHERE = you may also send the shuttle where it cannot land; it then hovers there until you move it. |

Renamed rows:

- The weather setting is now called **NIGHT & RAIN**, with a short, plain tip.
- The two shake settings are now **CAMERA SHAKE ON EXPLOSIONS** and **CALM MODE · NO FLASHES OR BLINKING**.

---

### Experimental (provided as is)

- **Mac version** (`OpenZ_1.1_mac_EXPERIMENTAL.zip`): an Intel build, not signed. On the first start, right-click the game and choose **Open**; see `HOW_TO_START_ON_A_MAC.txt`.
- **Touch screen and gamepad** input. Not yet tried on real devices.
- **TRACKPAD SCROLL** (MOVE MAP) has not been tried on a real Mac trackpad.

Please tell us how these work for you.

---

### Known issues

- With 60 or more units in one order, not every unit sets off at the same moment.
- On a slow frame rate, two camera cuts in the briefing window can come a fraction of a second late.
- On the Jungle at night, the blind-spot marks on a gun's range ring are harder to read than by day.
- One piece of debris on the Desert can rest slightly off the water surface.
- The shuttle's feet can sink very slightly into the ground on landing, and its broken hull pieces vary a little in colour from one crash to the next.

---

### Found a bug? Got an idea?

Use the bug-report button in the game, or come and tell us in the OpenZ Discord. Every report gets read.

OpenZ is an unofficial fan project, not affiliated with or endorsed by Rebellion or The Bitmap Brothers. Code GPL-3.0, assets CC BY-NC-SA 4.0.

## OpenZ 1.0 (12 Oct 2026)

First release: Level 2 (Desert) and Level 17 (Car Park).

[Back to the main page](../README.md)
