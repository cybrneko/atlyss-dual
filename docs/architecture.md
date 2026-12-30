# ATLYSS Dual Screen · r1 technical notes

## Process boundaries

The compatibility tool targets a Windows x64 Unity Mono game on an ARM64 Linux handheld. Unity loads managed C# inside Proton. The SDL process runs as a native ARM64 program outside the Windows process. Only two things cross the boundary: pixels and relative touch input.

```text
Steam · normal ATLYSS entry
  dual                         or    launch (existing loader)
  ├─ display-session.sh              shared session setup
  │   └─ map-display                 ARM64 SDL2 → gamescope-secondary
  └─ Steam Linux Runtime → ARM64 Proton → ATLYSS.exe
       └─ Doorstop → BepInEx 5 → ThorMap.dll
            ├─ minimap and lower canvas → asynchronous readback → helper
            ├─ native SettingsManager and SettingsCell
            └─ CameraFunction ← authenticated loopback drag packets
```

The Steam [wrapper](../dual) checks the verb, executable, application ID and lower socket. Other invocations go directly to the configured runtime and Proton. For a dual launch it makes a temporary directory under the per-user cache, links installed game content and copies the Mono Managed tree. BepInEx, the plugin, winhttp.dll and its configuration are staged here. This lets Doorstop find its entry point without replacing an installed assembly. The launcher forwards additional game arguments and waits for Proton to finish.

The [standalone wrapper](../launch) runs the original command unchanged inside a display session. It uses the caller's existing BepInEx installation. Both variants rely on Wine's Z: mapping of the host filesystem and a shared network namespace. They hold a per-user flock, choose a fresh mailbox, start the helper with the lower Wayland socket and wait briefly for its ready marker. The helper runs without Steam's overlay preload. On ordinary exit the shell stops and waits for the helper before removing the temporary tree. A forced kill can leave a cache directory. The wrapper does not delete arbitrary old trees at startup.

### Profile and Cloud paths

ATLYSS reads data relative to Unity's game data path. Copying the entire installation for each launch would create diverging local profile sets. The Steam wrapper links profileCollections and Settings to their real locations, creating the original directories if missing. The stock executable, Steam prefix and app identity stay in use. Files under Managed are temporary copies. The standalone tool leaves profile routing to the original launch command. Controls.cs uses BepInEx's ConfigFile with a separate path linked from the session into the device's XDG configuration directory. The mod never opens a character file for serialization or calls the Steam Cloud API.

## Rendering

[ThorMap.cs](../plugin/ThorMap.cs) targets the installed Windows Mono assembly, Unity 2022.3.62f2. Assembly metadata and serialized scene inspection established the private UI reference and object hierarchy. The plugin waits for InGameUI and binds to its minimap image. The game renders map geometry and markers through map cameras into a 400 × 400 texture. A RawImage displays that texture under a 250 × 182.5 rectangular mask. A child supplies the original frame. The name card is also the parent of the clock, cycle icon and peer count. Moving that whole branch would move unrelated HUD elements.

The plugin checks the hierarchy and copies the mask, map and border into a world-space canvas, isolated on layer 31 behind a disabled orthographic camera. It copies the card's Image and live TextMeshPro title separately. The rendering loop mirrors the current texture, UVs, color, rotation and anchored position. The original clock parts move together. A CanvasGroup hides the upper map and title, and the code disables just the backdrop graphic once a lower frame is published. Unsupported hierarchies, failed readback or a stalled helper restore the upper HUD. The game retains its stock gameplay camera, projection, viewport and controls.

Three sizes matter:

- The scene's existing map texture is resized in place to **1024 × 1024**. This preserves the camera target reference. Original dimensions are restored on teardown or target replacement.
- The lower UI camera draws **1024 × 768** RGBA. The map frame is approximately **864 × 631** within that image. The helper scales the whole canvas proportionally into a 1240 × 1080 surface.
- Neither camera projection nor zone coverage is zoomed. A larger render target gives the markers and map lines more samples. The game continues to own location, visibility and marker data.

[Backdrop.cs](../plugin/Backdrop.cs) locates the resident menu stone and character-selection graphics once. It renders the stone as a nine-slice panel, then the eye with its stock aspect handling and two lower flourishes. The helper uploads these two static textures once. The icon is centered, with no feathers. Menus and unavailable maps use the idle view. Images expire with the session. The repository screenshots illustrate the mod and are excluded from both packages.

### Why readback

The tested Unity player uses D3D11 through DXVK. Turnip exposes DMA-BUF, external memory FDs and format modifiers. Unity hands this plugin a D3D resource, not a Linux image handle. Reusing a native EGL exporter would require negotiating shareable allocations, synchronization, modifiers and FD passage across the DXVK and compositor boundary. DMA-BUF support in the driver alone does not establish that this particular texture can be exported.

Instead, Unity manually renders the lower canvas and requests AsyncGPUReadback. It never samples the composited upper HUD. Only one readback may be outstanding, with submissions limited to 20 Hz. [display.c](../presenter/display.c) uses hardware-accelerated SDL texture upload, vertical orientation correction and alpha composition over the panel. The map path crosses CPU memory and performs synchronous file writes after readback. A cache on a disk-backed filesystem can incur I/O. Actual zero-copy interop remains a possible research direction.

### Frame transfer and recovery

The lower process creates an empty `slot` before announcing `ready`. [FrameChannel.cs](../plugin/FrameChannel.cs) writes one 3 MiB RGBA image to the slot and closes it, then creates an empty `frame` marker. The presenter reads the slot only after seeing this marker and removes the marker after reading. The producer checks for acknowledgement before rendering again. This bounds the queue to one and keeps unfinished writes off the screen. The helper discards a pending frame before acknowledging the `blank` signal on a menu transition.

In r1, a Wine-side file rename published each completed frame. A single `IOException` during that rename disabled the map component until the game built another HUD. With a matched plugin and presenter the map path no longer needs that rename. The helper still accepts a full r1 frame, and the plugin retains the old handoff for an r1 helper without a slot. Update both files together to use the new transfer path.

Recoverable I/O or readback errors skip a frame and back off from 50 ms to at most one second between attempts. After about two seconds of failed writes or a stuck slot, the upper HUD shows the map again. A successful publication clears the retry state and moves the map back down on that same HUD. If the helper exits entirely, relaunch the game to start another helper. Structural errors such as an incompatible widget still stop the capture component.

## Input

[touch.h](../presenter/touch.h) tracks the initiating device and finger only. Finger down supplies the origin, movement supplies a relative delta, and lift, loss of focus or hiding ends the drag. The helper suppresses SDL touch-to-mouse conversion. It waits for input independently of the map refresh cadence.

[TouchLook.cs](../plugin/TouchLook.cs) opens a nonblocking UDP socket bound to loopback. A private handshake file contains the port and a random per-launch token. Little-endian packets contain the token (16 bytes), Unix time in milliseconds (8), event kind (4), and two float32 deltas (8). They expire after 85 ms. Menus, unfocused gameplay and skipped camera updates discard input. An interrupted gesture requires a new down event.

The game reads mouse axes and gamepad overrides in InputControlManager. A Harmony transpiler inserts an addition to the final camera axes in CameraFunction just before pitch and yaw integration. Stock sensitivity and pitch clamps run afterwards. Touch contributes 0.025 units per lower-screen pixel times the independent multiplier and axis signs. It never writes the stick values or generates desktop input. Character selection uses a different camera method.

[Controls.cs](../plugin/Controls.cs) copies native toggle and slider rows before SettingsManager.Start builds the gamepad navigation lists. Widget events are replaced so resetting a copied slider cannot change the original. The stock Apply and Close paths save and restore mod values. The layout diagram exchanges only the two press descriptions. Harmony checks for one matching input query in each of three action methods before substituting the click at runtime. Those sites cover sheathing, target acquisition and target release. The native GetButton, GetButtonDown, GetButtonUp and analog paths are shared by other actions and remain intact. The scene paths, managed signatures and compiler-generated targeting methods are version-sensitive.

The tested Windows game assembly had SHA-256 `f7bac6d658923c85908fd207ba83665659c727fe6e43aa8b1037521089e72d52`. This is a version reference for developers, not a launch restriction.

The live UI references and Harmony hooks are checked against the installed build. The loader logs warnings on unsupported hierarchies. Keep copies of the game and test on a private profile after updates.

## Building and testing

Run commands at the project root. The target is AArch64 Linux with the Thor's shared SDL2 ABI. The host needs Bash, GNU coreutils, tar, gzip, curl, unzip, SSH, Mono mcs, a native C compiler, Python 3.12+, SDL2 headers, an AArch64 GNU cross compiler and patchelf. The Nix shell uses your nixpkgs revision. The release dependencies are checked by SHA-256. Building requires a locally installed copy of the game for compile-time references.

1. Enter `nix-shell`. Run `./fetch-sdl user@handheld` with an accessible handheld. Alternatively stage a dereferenced copy of its /usr/lib64/libSDL2-2.0.so.0 in out/sys. This library is only used for linking.
2. Run `./package "/path/to/ATLYSS"`. The managed build checks upstream archives and compiles plugin/*.cs. The native build cross-compiles the presenter and removes its build rpath. Packaging stages explicitly selected files in a fresh tree. Only the Steam bundle receives the loader, notices and corresponding Doorstop source. Neither script patches the installed game.
3. Run `./tests/run`. The Mono frame test blocks writes and marker creation, simulates a stalled reader, and checks fallback, recovery and r1 interoperability using a temporary directory. An SDL dummy-driver test reads back the native output to check both frame formats. Allow localhost sockets. The C test sends SDL events through the production finger handler and decodes real loopback packets, including taps, finger replacement, secondary contacts and cancellation. Python extracts both archives under a temporary path with spaces. It checks the checksums, common payload, ABI, scripts and package contents. A fake runtime and presenter exercise pass-through, arguments, failure exit status, profile sharing, config persistence and cleanup. This step never opens Steam.

4. Run `./tests/hooks "/path/to/ATLYSS"` on the build host. It uses Mono and Harmony to decode the game's method bodies and pass them through the same four transpilers used at runtime. It checks the camera insertion and exercises the three action substitutions with the swap on and off. This reads local references and never loads a character, writes to a game assembly or starts the player. Native scene and widget checks still require the device.

For local hardware QA only, `./tests/build-capture "/path/to/ATLYSS"` builds a separate plugin and readback helper in out/tests after the package build. Use an isolated copy with a disposable offline profile. Replace the helper only in that test copy, put Capture.dll beside ThorMap.dll, and locate the live run.*/frames directory under the cache. Write one command to the capture file at a time. The commands settings, controls and last open the Controls tab and select the final row, back closes settings, single enters character selection, select chooses the current character and quit exits. Wait for each scene before issuing another command. These commands can affect the selected profile. Never use the driver in a regular install or online session.

For the lower screen, create capture-next in the frames directory. The capture build writes capture.rgba before the next present. For a static idle screen, create blank after capture-next to request redraw. Interpret it as top-down 1240 × 1080 RGBA8. No framebuffer capture, command reader, dummy controller, test profile, or test plugin ships. The more invasive scripted input checks below used a temporary lab driver and are historical hardware results, not assertions made by the offline suite.

## Validation

| Check | Evidence | Remaining limits |
| --- | --- | --- |
| Steam package | Extracted the r1 archive to the tool directory on ARM64 Armada OS. Steam started the regular ATLYSS entry through the installed tool. BepInEx loaded one plugin, the lower helper announced the backdrop and the game reached the menu. An ordinary window close ended both processes and removed the session directory. | No full playthrough launched from the Steam UI. |
| Standalone | Ran the packaged wrapper, plugin and helper through the Steam runtime and ARM64 Proton against a private game tree with an existing BepInEx loader. Tested title and Controls, quit and helper termination. A second run with a capture-instrumented helper entered Sanctum and published 1024 × 1024 map data. | Direct wrapper invocation with a test driver. The exact Steam launch-options chain with other mod managers remains unverified. |
| HUD | Repeated single-player launches, walking, moving markers, Stats open/close, Save & Quit, re-entry into Sanctum, map → eye and reattachment. Checked game and lower render captures. Disabling the renderer restored the upper HUD. | Different-zone travel, dungeon-specific visibility and prolonged combat remain unverified. |
| Transfer retry (post-r1) | On Thor with an isolated profile, blocked the pixel write three times and paused just the reader for 3.25 seconds. The same Sanctum HUD resumed delivery all four times. Upper HUD captures confirmed a temporary fallback followed by automatic restoration. The session ran 13 minutes with continued helper reads. | A stationary soak and injected faults do not establish the underlying cause of Wine’s original memory error or cover multi-hour play. |
| Input | Scripted finger events and controller queries on Thor. A 100-pixel drag produced 7° at 2.8 and 3.5° at 1.4. Taps and menu drags produced no rotation. A 1.2× setting produced 9° at camera sensitivity 3. The stick sample still produced 90°. Native navigation, reset, Apply, Cancel, restart persistence and diagram changes passed. | Maintainer also tested physical touch aiming, controls, gamepad use and the lock-on/sheathing swap against enemies. Other controller profiles are unverified. |
| Saves | Save & Quit wrote the isolated profile during gameplay validation. Links were inspected on-device. Steam's ordinary launch left all installed profile and settings contents identical. Steam rewrote its own Auto-Cloud metadata timestamp. | A changed character has not been round-tripped between machines. Achievements and multiplayer were not tested. |

Gameplay scenarios used single-player with copied settings and profiles. The Steam smoke test used the existing app entry without selecting a character. The launchers keep the normal prefix. Steam logs showed Cloud upload success for the app. That status alone cannot confirm that another machine receives a changed character. If testing a transfer, use a spare character, back up both hosts, quit in-game and confirm that Steam has finished syncing before launching on the other host. Never run both copies at once.

### Performance observations

On the Thor running ARM64 Proton and Turnip, two consecutive stationary samples in Sanctum counted Unity unscaled frame durations for about ten seconds each. A development build with the location plate produced **452 frames in 10.04 s (45.0 FPS)**, with 50 frames over 25 ms. The same process with the plugin disabled produced **468 frames in 10.02 s (46.7 FPS)**, with 32 frames over 25 ms. Maxima were 35.9 and 36.0 ms. This baseline retained the loader and idle presenter. These short samples predate the final controls and idle artwork. They do not establish release 1% lows or an incremental wattage.

A helper observation over 14 seconds measured approximately 15 map updates per second, about 45 MiB/s of pixel transfer. At 20 Hz the theoretical rate is 60 MiB/s before upload. Instantaneous readings near 30 W in both conditions are too noisy for a power comparison. For a longer test use the same area, camera orientation, time of day, cap and starting temperature, sample battery discharge and frame times for several minutes per condition, and repeat with a stock Proton launch.
