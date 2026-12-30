# ATLYSS Dual Screen

An unofficial ATLYSS mod for the **AYN Thor running ARM64 Armada OS**. Keep the game on the upper screen and put the live minimap on the lower one. Drag a finger across the map to fine-tune your aim while playing with a controller.

[**Download r2**](https://github.com/cybrneko/atlyss-dual/releases/tag/r2) · [Steam installation](docs/steam.md) · [Existing BepInEx installation](docs/standalone.md) · [Technical notes](docs/architecture.md)

| Upper display | Lower display |
| --- | --- |
| ![ATLYSS gameplay in Sanctum with the clock at upper left and quests and action bar in place](docs/images/gameplay.jpg) | ![The enlarged Sanctum minimap with original border, player arrow, markers and location name](docs/images/map.jpg) |

The upper game viewport keeps its resolution and aspect ratio. The clock and day/night indicator move to the upper left. The lower panel shows the original map and location name at a higher resolution, with the same geographical coverage. While the map is unavailable, the character-select eye rests on a dim stone panel.

| Lower display while idle | Native controls |
| --- | --- |
| ![Centered, uncompressed eye without feathers on ATLYSS's stone backdrop](docs/images/idle.jpg) | ![Three additional native controls below the camera inversion toggles](docs/images/controls.jpg) |

Screenshots are separate captures from the Thor. The mod reads the installed game's graphics at runtime. Neither download contains game art, game assemblies, saves or the capture driver.

## Installation

**Upgrading from r1?** Quit ATLYSS first. Replace the Steam tool folder, or update both the standalone helper directory and the plugin in the active profile. The new pair avoids the per-frame rename that could strand the map on the upper HUD. Your control settings carry over.

Choose **one** of the two r2 downloads. Both use the lower Gamescope Wayland session and an ARM64 Linux display helper.

- **[Steam compatibility tool](https://github.com/cybrneko/atlyss-dual/releases/download/r2/ATLYSS-Dual-r2-Steam.tar.gz)** · Recommended for a stock install. Includes the loader. Install Proton Experimental (ARM64) and Steam Linux Runtime 4 ARM64, then exit Steam and extract the archive below. [Detailed instructions](docs/steam.md)
- **[Standalone BepInEx plugin and helper](https://github.com/cybrneko/atlyss-dual/releases/download/r2/ATLYSS-Dual-r2-BepInEx.tar.gz)** · For an existing Windows x64 BepInEx 5 setup under ARM64 Proton. Copy the plugin to your active profile and use the supplied launch wrapper. Keep the existing loader. [Standalone setup and launch options](docs/standalone.md)

For the Steam tool, run these commands from the download directory on the Thor.

```sh
mkdir -p ~/.steam/steam/compatibilitytools.d
tar xzf ATLYSS-Dual-r2-Steam.tar.gz -C ~/.steam/steam/compatibilitytools.d
```

Restart Steam. Go to **ATLYSS → Properties → Compatibility**, force **ATLYSS Dual • Thor**, and launch ATLYSS with empty Launch Options. Leave other games on their normal compatibility tools. Quit through the game's menu.

To check a download, place [SHA256SUMS](https://github.com/cybrneko/atlyss-dual/releases/download/r2/SHA256SUMS) beside the downloaded archive and run `sha256sum --ignore-missing -c SHA256SUMS` there.

## Playing

Drag one finger anywhere on the lower screen to move the gameplay camera. Lift it to reposition. Taps do nothing. Touch adds to the right stick without sending mouse clicks or changing controller mode. A drag interrupted by a menu needs a fresh touch when you resume.

Open **Settings → Controls → Camera Control** and scroll past camera inversion. The three extra rows use ATLYSS's gamepad navigation and Apply/Cancel buttons.

| Setting | Default | What it changes |
| --- | --- | --- |
| Touch Aiming | On | Enables drag aiming. Turning it off leaves the minimap live. |
| Touch Aiming Sensitivity | 1.0× | Multiplies touch motion by 0.1× to 3.0×. The game's camera sensitivity and inversion still apply. Stick speed is independent of this multiplier. |
| Swap Lock-On / Sheathe | Off | Use L3 for target lock and release, R3 for sheathing. The diagram swaps those two press labels. Movement, camera direction, recentering, inventory sorting and slider reset keep their original bindings. |

Use **Apply** to save and **Cancel** to discard changes. Reset beside the touch slider returns it to 1.0×. The mod stores its three settings locally in `~/.config/atlyss-dual/controls.cfg` by default. If Steam Input already exchanges L3 and R3, return those clicks to their usual assignments before enabling the in-game swap.

## Saves, updates and removal

Use the regular Steam entry. The compatibility tool keeps ATLYSS's app ID and prefix and points the temporary launch tree at the existing profiles and settings. There is no save migration. The standalone edition uses your existing game directory. Back up `ATLYSS_Data/profileCollections` and `ATLYSS_Data/Settings` before the first launch. Wait for Steam Cloud to finish before switching devices.

A normal Steam launch on the Thor left character and settings files byte-identical. Steam reported a successful Cloud upload. **Bidirectional Cloud sync with changed saves, achievements and multiplayer are unverified.** See [hardware checks and limitations](docs/architecture.md#validation).

To return to stock, switch to your previous Proton tool. For standalone, restore your previous launch options and remove ThorMap.dll. The installation guides cover cleanup. After an ATLYSS update, check for a compatible build if the native HUD or camera changes.

## Scope and troubleshooting

The tested environment is the Windows Mono game under ARM64 Proton on Armada OS with a second Gamescope session. Other operating systems, decks, handhelds and unrelated Unity games are outside the tested scope. Combining the tool with other loaders or UI and input patches may cause conflicts.

- **Only the top screen works.** Check that `$XDG_RUNTIME_DIR/gamescope-secondary` is a socket. Check the selected compatibility tool, the ARM64 runtime and the helper's executable permission. The launcher passes through to Proton when the secondary socket is missing.
- **The lower panel stays blank.** Allow the main menu to load first. Look in `~/.cache/atlyss-dual/session.log` for backdrop and output messages. Check Unity's Player.log for messages prefixed with `[Thor]`. For standalone, check BepInEx's LogOutput.log and confirm that the launch wrapper starts before Proton.
- **The map returned to the upper HUD.** This is the fallback when frame transfer stops. The updated plugin retries automatically while the helper is running. If the helper exited, save and quit in-game before relaunching. In r1 a single failed file move can leave the map on top for that entire session. Update both the helper and plugin to get the new transfer path.
- **Stock clicks appear reversed.** Check both the ATLYSS Controls tab and the per-game Steam Input layout. The plugin sees the buttons Steam already mapped.

## Build and contribute

Build on x86-64 Linux with the installed Windows Mono game, an Armada SDL2 link library, and the toolchain in [shell.nix](shell.nix). The Thor is needed only to fetch the ABI library or run hardware tests. From a checkout with Nix and nixpkgs available:

```sh
nix-shell
./fetch-sdl user@handheld
./package "$HOME/.steam/steam/steamapps/common/ATLYSS"
./tests/run
./tests/hooks "$HOME/.steam/steam/steamapps/common/ATLYSS"
```

The two archives and checksums appear in `out/`. See [architecture and test instructions](docs/architecture.md) for build dependencies, how the map is rendered, test coverage and performance measurements.

## Credits and license

ATLYSS is by Kiseff. This unofficial project is independent of the game developer, AYN, Valve and the OS team. Thanks to the ATLYSS modding community, BepInEx, HarmonyX, UnityDoorstop, SDL, Proton, DXVK and Gamescope contributors.

The mod's original code is [MIT licensed](LICENSE). [Third-party notices](THIRD-PARTY.md) cover the included loader and its dependencies. The game and the in-game imagery shown in the screenshots belong to their respective owners.
