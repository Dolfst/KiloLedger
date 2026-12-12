#!/usr/bin/env python3
"""Smoke: KiloLedger.Android vector icon pack wired in ButtonIcons and layout."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ANDROID = ROOT / "KiloLedger.Android"
DRAWABLE = ANDROID / "Resources" / "drawable"
BUTTON_ICONS = ANDROID / "ButtonIcons.cs"
MAIN = ANDROID / "MainActivity.cs"


def main() -> int:
    errors: list[str] = []
    bi = BUTTON_ICONS.read_text(encoding="utf-8")
    kinds = re.findall(r'public const string (\w+) = "([^"]+)";', bi)
    if len(kinds) < 25:
        errors.append("ButtonIcons: expected expanded icon kind constants")
    for name, slug in kinds:
        path = DRAWABLE / f"ic_kl_{slug}.xml"
        if not path.is_file():
            errors.append(f"missing drawable for {name} -> ic_kl_{slug}.xml")
    if "GetDrawable" not in bi or "ic_kl_" not in bi:
        errors.append("ButtonIcons must resolve vector drawables ic_kl_*")
    if "Bitmap.CreateBitmap" in bi:
        errors.append("ButtonIcons should not use procedural bitmap icons")
    main_cs = MAIN.read_text(encoding="utf-8")
    for needle in (
        "ButtonIcons.Data",
        "ButtonIcons.Trips",
        "ButtonIcons.Gps",
        "ButtonIcons.Gpx",
        "ButtonIcons.TripReport",
        "ButtonIcons.StopGps",
        "ButtonIcons.QuickFuel",
    ):
        if needle not in main_cs:
            errors.append(f"MainActivity: missing {needle}")
    if errors:
        print("FAIL verify_android_icons:")
        for e in errors:
            print(" ", e)
        return 1
    print(f"verify_android_icons: OK ({len(kinds)} kinds, {len(list(DRAWABLE.glob('ic_kl_*.xml')))} vectors)")
    return 0


if __name__ == "__main__":
    sys.exit(main())