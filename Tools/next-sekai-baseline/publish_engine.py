"""Copy a compiled play mode into the project.

    python -I publish_engine.py <compile output> <engine directory> <layout file>

The engine directory receives EnginePlay.bytes and EngineConfiguration.bytes (gzip JSON) and EngineRom.bytes (raw
little-endian floats), which the game loads. The layout file (gzip JSON) names the memory offsets of globals and
entity fields; only the golden tests read it. Gzip output uses a fixed timestamp, so republishing the same
compile output gives the same bytes.
"""

import gzip
import sys
from pathlib import Path


def write_gzip(path: Path, data: bytes) -> None:
    path.write_bytes(gzip.compress(data, compresslevel=9, mtime=0))
    print(f"{path}: {path.stat().st_size} bytes")


def main() -> None:
    build = Path(sys.argv[1])
    engine = Path(sys.argv[2])
    layout = Path(sys.argv[3])
    engine.mkdir(parents=True, exist_ok=True)
    layout.parent.mkdir(parents=True, exist_ok=True)
    write_gzip(engine / "EnginePlay.bytes", (build / "play.json").read_bytes())
    write_gzip(engine / "EngineConfiguration.bytes", (build / "configuration.json").read_bytes())
    (engine / "EngineRom.bytes").write_bytes((build / "rom.bin").read_bytes())
    write_gzip(layout, (build / "layout.json").read_bytes())


if __name__ == "__main__":
    main()
