# ATLYSS Dual Screen r2 · existing BepInEx installation

Use this edition if your Windows x64 Mono copy of ATLYSS already starts through BepInEx 5 and HarmonyX under ARM64 Proton on Armada OS. The tested loader version is 5.4.23.6. You need the lower Gamescope Wayland socket, a native ARM64 SDL2 runtime and the standard host shell tools including flock. The native display helper is specific to this environment. There is no generic Windows or desktop mode.

**Updating from r1:** Quit the game. Replace the extracted helper directory and update ThorMap.dll in your active profile. Keep the existing loader and Launch Options if the wrapper path is unchanged. Update both components to avoid the r1 file rename.

1. Close ATLYSS and let Steam finish syncing. Back up ATLYSS_Data/profileCollections, ATLYSS_Data/Settings and your existing mod configuration. Record your current Steam Launch Options.
2. Extract the entire ATLYSSDual-BepInEx directory to a permanent location, for example:

   ```sh
   mkdir -p "$HOME/.local/share"
   tar xzf ATLYSS-Dual-r2-BepInEx.tar.gz -C "$HOME/.local/share"
   cd "$HOME/.local/share/ATLYSSDual-BepInEx"
   realpath launch
   ```

3. Copy **only BepInEx/plugins/ThorMap.dll** into the active BepInEx/plugins directory or mod-manager profile. Keep the launch script, display-session.sh and map-display together in the extracted directory. Check that launch and map-display are executable.
4. Keep your current working ARM64 Proton and BepInEx configuration. In ATLYSS → Properties → General → Launch Options put the quoted absolute path printed above before the game command. Example with a placeholder:

   ```text
   "/absolute/path/to/ATLYSSDual-BepInEx/launch" %command%
   ```

   If your existing options contain environment assignments such as WINEDLLOVERRIDES, keep them before the quoted path. Include %command% once. If another wrapper is required, pass it as the command after launch. Do not also force the bundled ATLYSS Dual tool.
5. Launch through Steam. Check the BepInEx console or LogOutput.log for Thor Map and the helper log at ~/.cache/atlyss-dual/session.log. The mod uses THOR_MAP to find the temporary session. Copying the DLL alone does not start the display.

One finger aims. Adjust the three rows at the end of Settings → Controls → Camera Control. Choose Apply to save to ~/.config/atlyss-dual/controls.cfg by default. Use in-game Quit. Restore your prior Launch Options and remove ThorMap.dll and the extracted helper directory to uninstall. Keep the loader and game prefix.

Steam Cloud transfers, achievements, multiplayer and interactions with other plugins remain unverified. See https://github.com/cybrneko/atlyss-dual for hardware validation and limitations.
