# ATLYSS Dual Screen r2 · Steam

For AYN Thor with ARM64 Armada OS, the secondary Gamescope session, Proton Experimental (ARM64), Steam Linux Runtime 4 ARM64 and the Windows x64 Mono build of ATLYSS. This is an unofficial mod. Start with a clean game install. For an existing BepInEx setup use the standalone archive instead.

**Updating from r1:** Exit ATLYSS and Steam. Move the old ATLYSSDual folder outside compatibilitytools.d for rollback, then follow steps 2 and 3. Keep your existing Proton prefix, ATLYSS files and controls.cfg.

1. Install the game, Proton and runtime in Steam. Launch stock ATLYSS once, quit in-game and wait for Cloud to finish. Back up ATLYSS_Data/profileCollections and ATLYSS_Data/Settings.
2. Exit Steam. Extract the archive on the handheld, keeping its top directory and executable permissions. From the download directory:

   ```sh
   mkdir -p ~/.steam/steam/compatibilitytools.d
   tar xzf ATLYSS-Dual-r2-Steam.tar.gz -C ~/.steam/steam/compatibilitytools.d
   ```

3. Start Steam. Open ATLYSS → Properties → Compatibility. Force **ATLYSS Dual • Thor**. Leave Launch Options empty. Start the regular game entry.

The lower screen shows an eye while the minimap is unavailable. Drag one finger on the lower screen to look around. Settings → Controls → Camera Control includes Touch Aiming, Touch Aiming Sensitivity and Swap Lock-On / Sheathe. Use the standard Steam Input layout for stock click assignments. Apply saves the mod preferences in ~/.config/atlyss-dual/controls.cfg by default.

Use the game's own Quit action. To revert, choose your previous Proton tool and restart the game. With Steam shut down you can remove the ATLYSSDual tool folder. Keep the game, saves and Proton prefix. Logs are in ~/.cache/atlyss-dual/session.log by default.

The launcher expects the runtime and Proton under the Steam client library's steamapps/common directory. The map requires the gamescope-secondary Wayland socket. Steam Cloud round trips, achievements and multiplayer are unverified. Details and troubleshooting: https://github.com/cybrneko/atlyss-dual
