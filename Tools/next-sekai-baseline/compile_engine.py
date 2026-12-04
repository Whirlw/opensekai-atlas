"""Compile the pinned Next SEKAI play mode and record the memory layout of its globals and archetype fields.

Runs inside the upstream engine's own virtual environment:

    python -I compile_engine.py <upstream checkout> <output directory>

Writes play.json (engine play data), configuration.json (options and UI), rom.bin (raw little-endian float32 ROM)
and layout.json (block offsets of level-memory globals and per-archetype field offsets).
"""

import gzip
import json
import sys
import time
from pathlib import Path


def main() -> None:
    upstream = Path(sys.argv[1]).resolve()
    output = Path(sys.argv[2]).resolve()
    sys.path.insert(0, str(upstream))

    from sonolus.build.engine import package_engine, unpackage_data
    from sonolus.script.internal import context as context_module
    from sonolus.script.project import BuildConfig

    globals_seen = {}
    original = context_module.Context.get_global_base

    def recording_get_global_base(self, value):
        result = original(self, value)
        if self.mode_state.mode.name == "PLAY" and id(value) not in globals_seen:
            block = int(value.blocks.get(self.mode_state.mode))
            globals_seen[id(value)] = (value, block, self.mode_state.environment_mappings[value])
        return result

    context_module.Context.get_global_base = recording_get_global_base

    import sekai.project as project

    started = time.time()
    config = BuildConfig(build_play=True, build_watch=False, build_preview=False, build_tutorial=False)
    packaged = package_engine(project.engine.data, config)
    print(f"Compiled play mode in {time.time() - started:.1f} s")

    output.mkdir(parents=True, exist_ok=True)
    play = unpackage_data(packaged.play_data)
    (output / "play.json").write_text(json.dumps(play, separators=(",", ":")), encoding="utf-8")
    (output / "configuration.json").write_text(
        json.dumps(unpackage_data(packaged.configuration), indent=1), encoding="utf-8"
    )
    (output / "rom.bin").write_bytes(gzip.decompress(packaged.rom))

    layout = {"globals": {}, "archetypes": {}}
    for value, block, offset in globals_seen.values():
        name, fields = describe_global(value)
        if name is None:
            continue  # Sonolus runtime blocks; their layout is fixed by the specification.
        layout["globals"][name] = {"block": block, "offset": offset, "size": value.size, "fields": fields}

    from sekai.play.mode import play_mode

    for archetype in play_mode.archetypes:
        archetype._init_fields()
        entry = {}
        for storage, attribute in (
            ("data", "_imported_fields_"),
            ("data", "_data_fields_"),
            ("memory", "_memory_fields_"),
            ("shared", "_shared_memory_fields_"),
        ):
            for field in getattr(archetype, attribute, {}).values():
                for i, flat in enumerate(field.type._flat_keys_(field.name)):
                    entry.setdefault(storage, {})[flat] = field.offset + i
        layout["archetypes"][archetype.name] = entry
    (output / "layout.json").write_text(json.dumps(layout, indent=1), encoding="utf-8")


def describe_global(value):
    """Name a level-memory global after the class or module variable that declares it, with its flat field offsets."""
    fields = {}
    for module in list(sys.modules.values()):
        if module is None or not getattr(module, "__name__", "").startswith("sekai"):
            continue
        for attribute, candidate in list(vars(module).items()):
            if candidate is value:
                for i, flat in enumerate(value.type._flat_keys_("value")):
                    fields[flat] = i
                return f"{module.__name__}.{attribute}", fields
            # Global classes are replaced in their module by an instance of themselves.
            owner = candidate if isinstance(candidate, type) else type(candidate)
            if owner.__dict__.get("_global_info_") is value:
                for field_name, field in vars(owner).items():
                    if type(field).__name__ == "_GlobalField":
                        for i, flat in enumerate(field.type._flat_keys_(field_name)):
                            fields[flat] = field.offset + i
                return f"{owner.__module__}.{owner.__name__}", fields
    return None, fields


if __name__ == "__main__":
    main()
