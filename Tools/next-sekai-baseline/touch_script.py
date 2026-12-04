"""Write a scripted-touch file for baseline.py --touches from a level's baseline (no touches).

    python -I touch_script.py <baseline.json[.gz]> <touches.json>

The script is meant to exercise the engine's input code, not to play well: every scored note gets a finger on its
hit box centre, offset from the note's time by a repeating pattern (on time, a little late, early, late, very early,
no finger at all), so the judgments come out Perfect, Great, Good and Miss. Flick notes get an upward swipe (right
for some directions, wrong for others), release notes a finger that lifts at the offset time, and some damage notes
get touched. Positions are in Sonolus screen units; each touch is a polyline of [time, x, y] points.
"""

from __future__ import annotations

import gzip
import json
import sys
from pathlib import Path

OFFSETS = [0.0, 0.03, -0.055, 0.08, -0.095, None]
TAP_SECONDS = 0.06
RELEASE_HOLD_SECONDS = 0.3
FLICK_SECONDS = 0.04
FLICK_RISE = 0.6


def centre(shared: dict) -> tuple[float, float]:
    corners = ("bl", "tl", "tr", "br")
    x = sum(shared[f"hitbox.bounds.{c}.x"] for c in corners) / 4
    y = sum(shared[f"hitbox.bounds.{c}.y"] for c in corners) / 4
    return x, y


def main() -> None:
    source, out = Path(sys.argv[1]), Path(sys.argv[2])
    raw = source.read_bytes()
    baseline = json.loads(gzip.decompress(raw) if raw[:2] == b"\x1f\x8b" else raw)
    notes = [
        e for e in baseline["entities"]
        if e["archetype"].endswith("Note")
        and not e["archetype"].startswith("Fake")
        and "Anchor" not in e["archetype"]
        and "hitbox.bounds.bl.x" in e["shared"]
    ]
    notes.sort(key=lambda e: (e["data"]["target_time"], e["index"]))

    touches = []
    damage = 0
    for n, note in enumerate(notes):
        name = note["archetype"]
        t = note["data"]["target_time"]
        x, y = centre(note["shared"])
        if "Damage" in name:
            damage += 1
            if damage % 3 == 0:
                touches.append([[t, x, y], [t + TAP_SECONDS, x, y]])
            continue
        offset = OFFSETS[n % len(OFFSETS)]
        if offset is None:
            continue
        at = t + offset
        if "Release" in name:
            touches.append([[at - RELEASE_HOLD_SECONDS, x, y], [at, x, y]])
        elif "Flick" in name:
            touches.append([[at, x, y], [at + FLICK_SECONDS, x, y + FLICK_RISE]])
        else:
            touches.append([[at, x, y], [at + TAP_SECONDS, x, y]])

    script = [{"id": i + 1, "path": [[round(v, 6) for v in point] for point in path]} for i, path in enumerate(touches)]
    out.write_text(json.dumps(script, separators=(",", ":")), encoding="utf-8")
    print(f"{len(script)} touches for {len(notes)} notes", file=sys.stderr)


if __name__ == "__main__":
    main()
