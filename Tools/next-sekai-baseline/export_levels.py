"""Export the upstream engine's built-in test levels as LevelData JSON.

Runs inside the upstream engine's virtual environment:

    python -I export_levels.py <upstream checkout> <output directory>

Each level is written to <output>/<level name>/level-data.json with a level.json holding its name and title.
The levels are part of the MIT-licensed upstream source; their background music is not exported.
"""

import json
import sys
from pathlib import Path


def main() -> None:
    upstream = Path(sys.argv[1]).resolve()
    output = Path(sys.argv[2]).resolve()
    sys.path.insert(0, str(upstream))

    from sonolus.build.level import build_level_data

    from sekai.test_level import load_levels

    for level in load_levels():
        directory = output / level.name
        directory.mkdir(parents=True, exist_ok=True)
        data = build_level_data(level.data)
        (directory / "level-data.json").write_text(json.dumps(data, indent=1), encoding="utf-8")
        (directory / "level.json").write_text(
            json.dumps({"name": level.name, "title": level.title}, ensure_ascii=False, indent=1), encoding="utf-8"
        )
        print(f"{level.name}: {len(data['entities'])} entities")


if __name__ == "__main__":
    main()
