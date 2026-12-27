#!/usr/bin/env python3
"""set-version.py <version>: writes down which version of the game this is, everywhere where it says so."""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
PLACES = {
    "Directory.Build.props": r"(<Version>)[^<]*(</Version>)",
    "OpenPolytopia/project.godot": r'(?m)^(config/version=")[^"]*(")$',
}

version = sys.argv[1] if len(sys.argv) == 2 else ""
if not re.fullmatch(r"\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?", version):
    sys.exit(f"::error::'{version}' is not a version. It has to look like 0.2.0, or like 0.2.0-rc.1.")
for name, place in PLACES.items():
    file = ROOT / name
    text, count = re.subn(place, lambda found: found[1] + version + found[2], file.read_text(encoding="utf-8"))
    if count != 1:
        sys.exit(f"::error::{name} has to say which version it is once, and it does so {count} times.")
    file.write_text(text, encoding="utf-8")
    print(f"{name}: {version}")
