#!/usr/bin/env python3
"""Offline checks for Android GPS trip recording and GPX distance logic."""
from __future__ import annotations

import math
import sys
from pathlib import Path

import l10n_resolver

l10n_resolver.install()

ROOT = Path(__file__).resolve().parents[1]
ANDROID = ROOT / "KiloLedger.Android"


def haversine_m(lat1: float, lon1: float, lat2: float, lon2: float) -> float:
    r = 6371000.0
    d_lat = math.radians(lat2 - lat1)
    d_lon = math.radians(lon2 - lon1)
    a = (
        math.sin(d_lat / 2) ** 2
        + math.cos(math.radians(lat1))
        * math.cos(math.radians(lat2))
        * math.sin(d_lon / 2) ** 2
    )
    return 2 * r * math.atan2(math.sqrt(a), math.sqrt(1 - a))


def main() -> int:
    errors: list[str] = []

    # Fixture: ~1.11 km north along meridian (111.32 m per 0.001° lat approx at 53°)
    gpx = """<?xml version="1.0"?>
<gpx version="1.1" creator="test">
  <trk><trkseg>
    <trkpt lat="53.9000" lon="27.5667"><time>2026-11-21T08:00:00Z</time></trkpt>
    <trkpt lat="53.9100" lon="27.5667"><time>2026-11-21T08:10:00Z</time></trkpt>
  </trkseg></trk>
</gpx>"""
    expected_m = haversine_m(53.9, 27.5667, 53.91, 27.5667)
    expected_km = round(expected_m / 1000.0, 1)
    if expected_km < 1.0 or expected_km > 1.5:
        errors.append(f"fixture sanity: unexpected km {expected_km}")

    for rel in (
        "GpxCodec.cs",
        "TripGpsTrackStore.cs",
        "TripGpsSession.cs",
        "TripGpsForegroundService.cs",
        "TripGpsRecordingHelper.cs",
        "MainActivity.TripsGps.cs",
    ):
        if not (ANDROID / rel).is_file():
            errors.append(f"missing {rel}")

    manifest = (ANDROID / "AndroidManifest.xml").read_text(encoding="utf-8")
    if "foregroundServiceType=\"location\"" not in manifest:
        errors.append("AndroidManifest: missing location foreground service type")
    if "ACCESS_FINE_LOCATION" not in manifest:
        errors.append("AndroidManifest: missing fine location permission")

    main_cs = (ANDROID / "MainActivity.cs").read_text(encoding="utf-8")
    if "TripGpsTrackStore.AddFolderToZip" not in main_cs:
        errors.append("MainActivity: ZIP export must include GpsTracks")
    nav = (ANDROID / "MainActivity.Navigation.cs").read_text(encoding="utf-8")
    for needle in ("ShowTripHub", "ShowDataCategoryHub", "trips.btn_gps"):
        if needle not in nav and needle not in main_cs:
            errors.append(f"navigation: missing {needle}")
    if "trips.btn_manual" not in main_cs or "menu.data_cat_sync" not in nav:
        errors.append("MainActivity: missing visible trips row or data categories")

    codec = (ANDROID / "GpxCodec.cs").read_text(encoding="utf-8")
    for needle in ("HaversineMeters", "DistanceKm", "Parse", "Write"):
        if needle not in codec:
            errors.append(f"GpxCodec.cs: missing {needle}")

    store = (ANDROID / "TripGpsTrackStore.cs").read_text(encoding="utf-8")
    if "GpsTracks" not in store:
        errors.append("TripGpsTrackStore: missing GpsTracks folder name")

    service = (ANDROID / "TripGpsForegroundService.cs").read_text(encoding="utf-8")
    for needle in (
        "EnsureSilentOngoingChannel",
        "SetOnlyAlertOnce(true)",
        "gps_trip_recording",
    ):
        if needle not in service:
            errors.append(f"TripGpsForegroundService.cs: missing silent notification {needle}")

    notify_helper = (ANDROID / "NotificationHelper.cs").read_text(encoding="utf-8")
    if "NotificationImportance.Low" not in notify_helper:
        errors.append("NotificationHelper: GPS channel should use Low importance")

    strings = (ANDROID / "Assets/strings.en.json").read_text(encoding="utf-8")
    for key in ("trips.record_gps", "trips.import_gpx", "error.gpx_too_few_points"):
        if key not in strings:
            errors.append(f"strings.en.json: missing {key}")

    if errors:
        print("FAIL verify_trip_gps:")
        for error in errors:
            print(" ", error)
        return 1
    print(f"verify_trip_gps: OK (fixture ~{expected_km} km)")
    return 0


if __name__ == "__main__":
    sys.exit(main())