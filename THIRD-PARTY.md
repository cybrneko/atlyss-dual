# Third-party components

ATLYSS Dual Screen is an unofficial mod. ATLYSS and its artwork, text, fonts
and game code belong to their respective owners. A local installation supplies
the build references and runtime UI. The distributions contain no ATLYSS content.

Both editions link to the host SDL2 library (zlib license, https://libsdl.org).
Steam, Proton, Wine, DXVK, Unity, Armada OS and Gamescope are external runtime
dependencies. No copies of those runtimes are included.

The Steam edition includes the Windows x64 loader from
[BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6).
The standalone edition uses the loader provided by the player. See the
[license texts](https://github.com/cybrneko/atlyss-dual/tree/r1/notices)
and the Steam archive's notices directory.

| Component | Version | License file |
| --- | --- | --- |
| [BepInEx and Preloader](https://github.com/BepInEx/BepInEx) | 5.4.23.6 | BepInEx.txt (MIT) |
| [Harmony extensions and HarmonyXInterop](https://github.com/BepInEx/BepInEx.Harmony) | bundled | BepInEx.Harmony.txt (MIT) |
| [HarmonyX](https://github.com/BepInEx/HarmonyX) | 2.9.0 | HarmonyX.txt (MIT) |
| [Mono.Cecil and extensions](https://github.com/jbevain/cecil) | 0.10.4 | cecil.txt (MIT) |
| [MonoMod RuntimeDetour and Utils](https://github.com/MonoMod/MonoMod) | 22.1.29.1 | MonoMod.txt (MIT) |
| [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0) | 4.6.0 | UnityDoorstop.txt (LGPL 2.1) |

The Steam bundle supplies the unmodified Doorstop loader (winhttp.dll)
and corresponding source and build instructions in notices/doorstop-source.tar.gz.
The DLL is replaceable. You may modify and reverse engineer the loader to debug
your modifications under its license. The MIT license in the project root
applies to the project's own code.
