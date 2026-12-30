"""Exercise the packaged tools without Steam, a game process, or any real profiles."""
import hashlib
import os
from pathlib import Path
import socket
import subprocess
import tarfile
import tempfile
import unittest

OUT = Path(__file__).resolve().parents[1] / "out"
PLUGIN = "BepInEx/plugins/ThorMap.dll"


def script(path, commands):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("#!/usr/bin/env bash\nset -eu\n" + commands)
    path.chmod(0o755)


class Packages(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="dual test ")
        self.addCleanup(temp.cleanup)
        self.root = root = Path(temp.name)
        self.game = root / "installed game"
        self.data = self.game / "ATLYSS_Data"
        (self.data / "Managed").mkdir(parents=True)
        (self.data / "Managed/fixture").write_bytes(b"managed")
        (self.game / "ATLYSS.exe").touch()
        self.steam = root / "ATLYSSDual"
        self.mod = root / "ATLYSSDual-BepInEx"
        for variant in ("Steam", "BepInEx"):
            with tarfile.open(OUT / f"ATLYSS-Dual-r2-{variant}.tar.gz") as tar:
                for item in tar:
                    path = Path(item.name)
                    self.assertFalse(path.is_absolute() or ".." in path.parts)
                    self.assertTrue(item.isfile() or item.isdir())
                    self.assertNotIn(path.suffix.lower(), {".exe", ".png", ".assets", ".jpg", ".cs", ".cfg"})
                    if path.suffix == ".dll" and "core" not in path.parts:
                        self.assertTrue(item.name.endswith("/" + PLUGIN) or path.name == "winhttp.dll")
                tar.extractall(root, filter="data")
        self.env = dict(HOME=str(root), PATH=os.environ["PATH"], XDG_RUNTIME_DIR=str(root),
                        SteamAppId="2768430", STEAM_COMPAT_INSTALL_PATH=str(self.game))
        self.common = root / ".steam/steam/steamapps/common"
        self.runtime = self.common / "SteamLinuxRuntime_4-arm64/_v2-entry-point"
        self.command = [self.steam / "dual", "waitforexitandrun", "--", self.game / "ATLYSS.exe", "a b"]
        sock = socket.socket(socket.AF_UNIX)
        self.addCleanup(sock.close)
        sock.bind(str(root / "gamescope-secondary"))

    def test_contents(self):
        for name in ("map-display", PLUGIN, "display-session.sh"):
            self.assertEqual((self.steam/name).read_bytes(), (self.mod/name).read_bytes())
        self.assertEqual([PLUGIN], [str(p.relative_to(self.mod)) for p in self.mod.rglob("*.dll")])
        self.assertIn(b"\x7fELF", (self.steam/"map-display").read_bytes()[:4])
        self.assertEqual((self.steam/"map-display").read_bytes()[18:20], b"\xb7\x00")
        for item in ("winhttp.dll", "doorstop_config.ini", "BepInEx/core/0Harmony.dll",
                     "BepInEx/core/BepInEx.dll", "notices/doorstop-source.tar.gz"):
            self.assertTrue((self.steam/item).is_file(), item)
        for item in (self.steam/"dual", self.mod/"launch", self.mod/"map-display"):
            self.assertTrue(os.access(item, os.X_OK))
        for row in (OUT/"SHA256SUMS").read_text().splitlines():
            digest, name = row.split()
            self.assertEqual(hashlib.sha256((OUT/name).read_bytes()).hexdigest(), digest)

    def run_tool(self, base, command, expected):
        script(base / "map-display", """
test "$WAYLAND_DISPLAY" = gamescope-secondary
touch "$1/ready"
trap 'touch "$HOME/stopped"; exit 0' TERM
while :; do sleep .02; done
""")
        result = subprocess.run(command, env=self.env, timeout=10)
        self.assertEqual(result.returncode, expected)
        self.assertTrue((self.root / "stopped").is_file())
        self.assertEqual(list((self.root / ".cache/atlyss-dual").glob("run.*")), [])

    def test_steam_session(self):
        (self.data/"profileCollections").mkdir()
        (self.data/"profileCollections/profile").write_text("test character")
        script(self.runtime, """
test "$1" = --verb=waitforexitandrun
test "$2" = --
test -x "$3"
test "$4" = waitforexitandrun
test "$5" = "$PWD/ATLYSS.exe"
test "$6" = "a b"
test "$SteamAppId" = 2768430
test -f BepInEx/plugins/ThorMap.dll
test -f "${THOR_MAP#Z:}/ready"
test "$(cat ATLYSS_Data/profileCollections/profile)" = "test character"
echo saved > ATLYSS_Data/profileCollections/profile
touch ATLYSS_Data/Settings/test
echo edited > ATLYSS_Data/Managed/fixture
exit 19
""")
        script(self.common/"Proton Experimental (ARM64)/proton", "exit 1")
        self.run_tool(self.steam, self.command, 19)
        self.assertEqual((self.data/"profileCollections/profile").read_text(), "saved\n")
        self.assertTrue((self.data/"Settings/test").exists())
        self.assertEqual((self.data/"Managed/fixture").read_bytes(), b"managed")
        self.assertFalse((self.game/"winhttp.dll").exists())

    def test_standalone(self):
        app = self.root / "existing loader"
        script(app, """
test "$1" = "argument with spaces"
test -e "${THOR_MAP#Z:}/ready"
echo custom >"${THOR_MAP#Z:}/controls/controls.cfg"
test -z "${WINEDLLOVERRIDES:-}"
""")
        self.run_tool(self.mod, [self.mod/"launch", app, "argument with spaces"], 0)
        self.assertEqual((self.root/".config/atlyss-dual/controls.cfg").read_text(), "custom\n")

    def test_single_display_passthrough(self):
        self.env["XDG_RUNTIME_DIR"] = str(self.root / "absent")
        script(self.runtime, 'test -z "${THOR_MAP:-}" && test "$5" = "$STEAM_COMPAT_INSTALL_PATH/ATLYSS.exe"')
        subprocess.run(self.command, env=self.env, check=True)
        self.assertFalse((self.root/".cache/atlyss-dual").exists())


if __name__ == "__main__":
    unittest.main()
