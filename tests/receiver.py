"""Check the production SDL frame reader through the host-only capture shim."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time


def wait(check, description):
    deadline = time.monotonic() + 4
    while not check():
        if helper.poll() is not None or time.monotonic() >= deadline:
            raise RuntimeError(description)
        time.sleep(.01)


with tempfile.TemporaryDirectory() as temp:
    folder = Path(temp)
    helper = subprocess.Popen([sys.argv[1], temp], env=dict(
        os.environ, SDL_VIDEODRIVER="dummy", SDL_RENDER_DRIVER="software"))
    try:
        wait((folder/"ready").exists, "No ready marker")
        slot, marker = folder/"slot", folder/"frame"
        assert slot.exists()
        capture = folder/"capture.rgba"
        pixel_count = 1024 * 768
        red = bytes((255, 0, 0, 255)) * pixel_count
        blue = bytes((0, 0, 255, 255)) * pixel_count

        # Writing pixels alone cannot publish. Only the commit marker does.
        (folder/"capture-next").touch()
        slot.write_bytes(red[:4096])
        time.sleep(.05)
        assert not capture.exists()
        slot.write_bytes(red)
        marker.touch()
        for index, expected in enumerate((red, blue)):
            if index:
                # The previous plugin publishes a full frame by rename.
                (folder/"capture-next").touch()
                (folder/"part").write_bytes(blue)
                (folder/"part").rename(marker)
            wait(lambda: not marker.exists() and capture.exists(),
                 "Frame delivery failed")
            image = capture.read_bytes()
            # The dummy SDL driver picks the resolution. Both fixtures are solid.
            center = len(image) // 2 + 512
            assert image[center:center+3] == expected[:3], "Wrong frame displayed"
            capture.unlink()
    finally:
        helper.terminate()
        helper.wait(timeout=4)
    assert not (folder/"ready").exists()
    print("OK: native presenter slot and r1 input")
