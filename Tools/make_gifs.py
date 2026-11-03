"""Turns the frames recorded by ReadmeClips (Logs/Clips/<name>/0000.png...) into the README's GIFs in Docs/media.

Record first, headless with graphics (about five minutes for every clip):

    Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testCategory Media

then run `python Tools/make_gifs.py` (needs ffmpeg on PATH). Pass clip names to rebuild only those.
Each GIF uses its own two-pass palette, so the greybox and the night-time Cathedral both keep their colours.
"""

import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CLIPS = ROOT / "Logs" / "Clips"
OUT = ROOT / "Docs" / "media"
FPS = 25        # ReadmeClips.Fps: the rate the frames were recorded at
GIF_FPS = 12.5  # every other frame: a whole number of GIF centiseconds (8) per frame, and half the size
WIDTH = 600     # fills most of GitHub's ~830 px column while keeping each GIF a few MB

# name -> (first frame, last frame or None for the end). Trims cut the warp-in and any walk-off into the next bay.
TRIMS = {
    "overview": (20, 230),
    "movement": (0, 92),
    "combat": (0, None),
    "parry": (0, 118),
    "chain-swing": (0, 222),
    "chain-yank": (0, None),
    "chain-zip": (0, None),
    "dread": (0, 210),
    "turn-based-battle": (0, None),
    "abilities": (0, None),
}


def build(name: str, first: int, last: int | None) -> None:
    source = CLIPS / name
    if not source.is_dir():
        print(f"skip {name}: no frames in {source}")
        return

    count = len(list(source.glob("*.png")))
    last = count - 1 if last is None else min(last, count - 1)
    target = OUT / f"{name}.gif"
    trim = (f"select='between(n\\,{first}\\,{last})',setpts=N/{FPS}/TB,fps={GIF_FPS},"
            f"scale={WIDTH}:-1:flags=lanczos")
    # Ordered (Bayer) dithering repeats from frame to frame, so the unchanged background compresses away; error
    # diffusion makes it shimmer and costs several times the size.
    graph = (f"{trim},split[a][b];[a]palettegen=max_colors=128:stats_mode=diff[p];"
             f"[b][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle")
    subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-y", "-framerate", str(FPS), "-i", str(source / "%04d.png"),
         "-filter_complex", graph, "-loop", "0", str(target)],
        check=True,
    )
    size = target.stat().st_size / (1024 * 1024)
    print(f"{target.relative_to(ROOT)}  {last - first + 1} frames  {size:.1f} MB")


def main() -> None:
    if shutil.which("ffmpeg") is None:
        sys.exit("ffmpeg is not on PATH")

    OUT.mkdir(parents=True, exist_ok=True)
    names = sys.argv[1:] or list(TRIMS)
    for name in names:
        first, last = TRIMS.get(name, (0, None))
        build(name, first, last)


if __name__ == "__main__":
    main()
