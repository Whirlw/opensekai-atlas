"""A headless Sonolus play-mode runtime for compiled engines.

It executes the node trees produced by compile_engine.py with sonolus.py's own interpreter and adds the parts the
interpreter leaves out: entity blocks, the play lifecycle (preprocess, spawn ordering, spawning, initialize,
updateSequential, touch, updateParallel, terminate), and the runtime functions that draw, spawn and play sound.

Drawing, sound and particles are recorded, not rendered. The lifecycle follows
https://wiki.sonolus.com/engine-specs/play-lifecycle/overview. Where the specification leaves the order open
(entities with the same callback order), entities run in level order, and entities spawned by the Spawn function
come after level entities.

Arithmetic follows IEEE 754 as the Sonolus runtime does (JavaScript numbers): division by zero gives an infinity or
NaN and a math domain error gives NaN, where sonolus.py's interpreter would raise.
"""

from __future__ import annotations

import gzip
import json
import math
import operator
import struct
from dataclasses import dataclass, field
from pathlib import Path

from sonolus.backend.interpret import Interpreter, _rem
from sonolus.backend.node import FunctionNode
from sonolus.backend.ops import Op

RUNTIME_ENVIRONMENT = 1000
RUNTIME_UPDATE = 1001
RUNTIME_TOUCH_ARRAY = 1002
RUNTIME_UI_CONFIGURATION = 1007
LEVEL_OPTION = 2002
ENGINE_ROM = 3000
ENTITY_MEMORY = 4000
ENTITY_DATA = 4001
ENTITY_SHARED_MEMORY = 4002
ENTITY_INFO = 4003
ENTITY_DESPAWN = 4004
ENTITY_INPUT = 4005
ENTITY_SCORE = 4006
ENTITY_LIFE = 4007
ENTITY_DATA_ARRAY = 4101
ENTITY_SHARED_MEMORY_ARRAY = 4102
ENTITY_INFO_ARRAY = 4103
TOUCH_STRIDE = 15
UI_CONFIGURATION_SIZE = 64

WAITING, ACTIVE, DESPAWNED = 0, 1, 2


@dataclass
class Entity:
    index: int
    archetype_id: int
    data: list[float]
    memory: list[float]
    shared: list[float]
    from_level: bool
    name: str | None = None
    state: int = WAITING
    despawn: list[float] = field(default_factory=lambda: [0.0])
    input: list[float] = field(default_factory=lambda: [0.0] * 4)
    score: list[float] = field(default_factory=lambda: [0.0] * 4)
    life: list[float] = field(default_factory=lambda: [0.0] * 4)
    spawn_order: float = 0.0


@dataclass
class Touch:
    """A scripted touch: a polyline of (time, x, y) points in screen coordinates."""

    id: int
    path: list[tuple[float, float, float]]
    last: tuple[float, float] | None = None
    started: bool = False
    ended: bool = False

    @property
    def start(self) -> float:
        return self.path[0][0]

    @property
    def end(self) -> float:
        return self.path[-1][0]

    def position(self, t: float) -> tuple[float, float]:
        if t <= self.path[0][0]:
            return self.path[0][1], self.path[0][2]
        for (t0, x0, y0), (t1, x1, y1) in zip(self.path, self.path[1:], strict=False):
            if t <= t1:
                u = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
                return x0 + (x1 - x0) * u, y0 + (y1 - y0) * u
        return self.path[-1][1], self.path[-1][2]


def ieee_div(a: float, b: float) -> float:
    if b != 0:
        return a / b
    if a == 0 or math.isnan(a):
        return math.nan
    return math.copysign(math.inf, a) * math.copysign(1.0, b)


def ieee_mod(a: float, b: float) -> float:
    if b == 0 or math.isinf(a) or math.isnan(a) or math.isnan(b):
        return math.nan
    return a % b


def ieee_rem(a: float, b: float) -> float:
    if b == 0 or math.isinf(a) or math.isnan(a) or math.isnan(b):
        return math.nan
    return _rem(a, b)


def ieee_pow(a: float, b: float) -> float:
    try:
        result = float(a) ** float(b)
    except ZeroDivisionError:
        return math.inf
    except OverflowError:
        return math.inf
    return math.nan if isinstance(result, complex) else result


def ieee_unary(fn):
    def apply(x: float) -> float:
        try:
            return fn(x)
        except ValueError:
            return -math.inf if fn is math.log and x == 0 else math.nan
        except OverflowError:
            return x

    return apply


def integral(fn):
    """floor, ceil, trunc and round, which return integers in Python and so fail on infinities and NaN."""

    def apply(x: float) -> float:
        return x if math.isinf(x) or math.isnan(x) else float(fn(x))

    return apply


RMW = {"Add": operator.add, "Subtract": operator.sub, "Multiply": operator.mul, "Divide": ieee_div,
       "Mod": ieee_mod, "Rem": ieee_rem, "Power": ieee_pow}


def load_nodes(raw: list[dict]) -> list:
    """Rebuild the node DAG. Children always precede their parents in compiled output."""
    nodes: list = []
    for i, node in enumerate(raw):
        if "value" in node:
            nodes.append(float(node["value"]))
            continue
        args = node["args"]
        if any(a >= i for a in args):
            raise ValueError(f"Node {i} refers forward; the node order assumption does not hold")
        nodes.append(FunctionNode(Op[node["func"]], tuple(nodes[a] for a in args)))
    return nodes


def read_level_data(path: Path) -> dict:
    raw = path.read_bytes()
    if raw[:2] == b"\x1f\x8b":
        raw = gzip.decompress(raw)
    return json.loads(raw.decode("utf-8"))


class PlayRuntime(Interpreter):
    def __init__(
        self,
        build: Path,
        level: dict,
        *,
        aspect_ratio: float = 16 / 9,
        options: dict[str, float] | None = None,
        unavailable_sprites: set[str] | None = None,
    ):
        super().__init__()
        self.play = json.loads((build / "play.json").read_text(encoding="utf-8"))
        self.configuration = json.loads((build / "configuration.json").read_text(encoding="utf-8"))
        self.layout = json.loads((build / "layout.json").read_text(encoding="utf-8"))
        self.nodes = load_nodes(self.play["nodes"])
        self.archetypes = self.play["archetypes"]
        self.archetype_ids = {a["name"]: i for i, a in enumerate(self.archetypes)}
        self.sprite_names = {s["id"]: s["name"] for s in self.play["skin"]["sprites"]}
        self.data_length = self.play["entityDataLength"]
        self.memory_length = self.play["entityMemoryLength"]
        self.shared_length = self.play["entitySharedMemoryLength"]
        self.aspect_ratio = aspect_ratio
        self.current: Entity | None = None
        self.entities: list[Entity] = []
        self.function_spawns: list[Entity] = []
        self.spawn_queue: list[Entity] = []
        self.draws: list[list] = []
        self.sounds: list[list] = []
        self.next_handle = 1
        self.time = 0.0
        self.handlers = {
            Op.Draw: self._draw,
            Op.Spawn: self._spawn,
            Op.Play: self._play,
            Op.PlayScheduled: self._play,
            Op.PlayLooped: self._play_looped,
            Op.PlayLoopedScheduled: self._play_looped,
            Op.StopLooped: self._ignore,
            Op.StopLoopedScheduled: self._ignore,
            Op.SpawnParticleEffect: self._particle,
            Op.MoveParticleEffect: self._ignore,
            Op.DestroyParticleEffect: self._ignore,
            Op.StreamSet: self._ignore,
            Op.ExportValue: self._ignore,
        }
        self.arithmetic = {
            Op.Divide: lambda args: self._reduce(args, ieee_div),
            Op.Mod: lambda args: self._reduce(args, ieee_mod),
            Op.Rem: lambda args: self._reduce(args, ieee_rem),
            Op.Power: lambda args: self._reduce(args, ieee_pow),
            Op.Unlerp: lambda args: self._unlerp(args, clamp=False),
            Op.UnlerpClamped: lambda args: self._unlerp(args, clamp=True),
            Op.Remap: lambda args: self._remap(args, clamp=False),
            Op.RemapClamped: lambda args: self._remap(args, clamp=True),
        }
        for op, fn in ((Op.Log, math.log), (Op.Arcsin, math.asin), (Op.Arccos, math.acos), (Op.Sin, math.sin),
                       (Op.Cos, math.cos), (Op.Tan, math.tan)):
            self.arithmetic[op] = lambda args, fn=ieee_unary(fn): fn(self.run(args[0]))
        for op, fn in ((Op.Floor, math.floor), (Op.Ceil, math.ceil), (Op.Trunc, math.trunc), (Op.Round, round)):
            self.arithmetic[op] = lambda args, fn=integral(fn): fn(self.run(args[0]))
        for name, fn in RMW.items():
            self.arithmetic[Op[f"Set{name}"]] = lambda args, fn=fn: self._set_rmw(args, fn)
            self.arithmetic[Op[f"Set{name}Shifted"]] = lambda args, fn=fn: self._set_rmw_shifted(args, fn)
            self.arithmetic[Op[f"Set{name}Pointed"]] = lambda args, fn=fn: self._set_rmw_pointed(args, fn)
        for sprite_id, name in self.sprite_names.items():
            if unavailable_sprites and name in unavailable_sprites:
                self.availability[(Op.HasSkinSprite, sprite_id)] = False
        self._init_blocks(options or {}, (build / "rom.bin").read_bytes())
        self._load_level(level)

    # Memory ---------------------------------------------------------------------------------------------------------

    def _init_blocks(self, options: dict[str, float], rom: bytes) -> None:
        ratio = self.aspect_ratio
        self.blocks[RUNTIME_ENVIRONMENT] = [0.0, ratio, 0.0, 0.0, 0.0, -ratio, ratio, -1.0, 1.0]
        self.blocks[RUNTIME_UPDATE] = [0.0] * 5
        self.blocks[RUNTIME_TOUCH_ARRAY] = []
        # Every UI element at its configured default: scale 1 and alpha 1.
        self.blocks[RUNTIME_UI_CONFIGURATION] = [1.0] * UI_CONFIGURATION_SIZE
        values = []
        for option in self.configuration["options"]:
            name = option.get("name")
            values.append(float(options.get(name, option.get("def", 0.0))))
        unknown = set(options) - {o.get("name") for o in self.configuration["options"]}
        if unknown:
            raise ValueError(f"Unknown options: {', '.join(sorted(unknown))}")
        self.blocks[LEVEL_OPTION] = values
        self.blocks[ENGINE_ROM] = [v for (v,) in struct.iter_unpack("<f", rom)]

    def get(self, block: float, index: float) -> float:
        block = int(block)
        index = int(index)
        storage = self._storage(block, index)
        if storage is None:
            return 0.0
        values, offset = storage
        return values[offset] if offset < len(values) else 0.0

    def set(self, block: float, index: float, value: float):
        block = int(block)
        index = int(index)
        storage = self._storage(block, index)
        if storage is None:
            raise RuntimeError(f"Write to read-only or unknown block {block}[{index}]")
        values, offset = storage
        if offset >= len(values):
            values.extend([0.0] * (offset - len(values) + 1))
        values[offset] = value
        return value

    def _storage(self, block: int, index: int):
        entity = self.current
        match block:
            case 4000:
                return entity.memory, index
            case 4001:
                return entity.data, index
            case 4002:
                return entity.shared, index
            case 4003:
                return [float(entity.index), float(entity.archetype_id), float(entity.state)], index
            case 4004:
                return entity.despawn, index
            case 4005:
                return entity.input, index
            case 4006:
                return entity.score, index
            case 4007:
                return entity.life, index
            case 4101:
                return self.entities[index // self.data_length].data, index % self.data_length
            case 4102:
                return self.entities[index // self.shared_length].shared, index % self.shared_length
            case 4103:
                target = self.entities[index // 3]
                return [float(target.index), float(target.archetype_id), float(target.state)], index % 3
            case _:
                if block not in self.blocks:
                    self.blocks[block] = []
                return self.blocks[block], index

    # Runtime functions ----------------------------------------------------------------------------------------------

    def _run(self, node):
        if type(node) is FunctionNode:
            handler = self.handlers.get(node.func)
            if handler is not None:
                return handler([self.run(arg) for arg in node.args])
            arithmetic = self.arithmetic.get(node.func)
            if arithmetic is not None:
                return arithmetic(node.args)
        return super()._run(node)

    def _reduce(self, args, fn) -> float:
        if not args:
            return 0.0
        acc, *rest = (self.run(arg) for arg in args)
        for value in rest:
            acc = fn(acc, value)
        return acc

    def _unlerp(self, args, *, clamp: bool) -> float:
        lo, hi, value = (self.run(arg) for arg in args)
        result = ieee_div(value - lo, hi - lo)
        return max(0, min(1, result)) if clamp else result

    def _remap(self, args, *, clamp: bool) -> float:
        from_min, from_max, to_min, to_max, value = (self.run(arg) for arg in args)
        if clamp:
            return to_min + (to_max - to_min) * max(0, min(1, ieee_div(value - from_min, from_max - from_min)))
        return to_min + ieee_div((to_max - to_min) * (value - from_min), from_max - from_min)

    def _draw(self, args: list[float]) -> float:
        sprite_id, x1, y1, x2, y2, x3, y3, x4, y4, z, a = args[:11]
        if sprite_id < 0:
            # Engines draw with -1 when a skin lacks the sprite; Sonolus draws nothing.
            return 0.0
        self.draws.append(
            [self.sprite_names.get(int(sprite_id), int(sprite_id)), x1, y1, x2, y2, x3, y3, x4, y4, z, a]
        )
        return 0.0

    def _spawn(self, args: list[float]) -> float:
        archetype_id = int(args[0])
        memory = [float(v) for v in args[1:]]
        memory += [0.0] * max(0, self.memory_length - len(memory))
        entity = Entity(
            index=len(self.entities),
            archetype_id=archetype_id,
            data=[0.0] * self.data_length,
            memory=memory,
            shared=[0.0] * self.shared_length,
            from_level=False,
        )
        self.entities.append(entity)
        self.function_spawns.append(entity)
        return 0.0

    def _play(self, args: list[float]) -> float:
        self.sounds.append([self.time, int(args[0]), *args[1:]])
        return 0.0

    def _play_looped(self, args: list[float]) -> float:
        handle = self.next_handle
        self.next_handle += 1
        self.sounds.append([self.time, int(args[0]), "loop", handle])
        return float(handle)

    def _particle(self, args: list[float]) -> float:
        handle = self.next_handle
        self.next_handle += 1
        return float(handle)

    def _ignore(self, args: list[float]) -> float:
        return 0.0

    # Level ----------------------------------------------------------------------------------------------------------

    def _load_level(self, level: dict) -> None:
        entities = level["entities"]
        names = {e["name"]: i for i, e in enumerate(entities) if e.get("name") is not None}
        bpm_changes = []
        for i, source in enumerate(entities):
            archetype_name = source["archetype"]
            if archetype_name not in self.archetype_ids:
                raise ValueError(f"Entity {i} uses archetype {archetype_name!r}, which the engine does not define")
            archetype_id = self.archetype_ids[archetype_name]
            archetype = self.archetypes[archetype_id]
            data = [0.0] * self.data_length
            imports = {imp["name"]: imp for imp in archetype["imports"]}
            for imp in archetype["imports"]:
                if "def" in imp:
                    data[imp["index"]] = float(imp["def"])
            values = {}
            for entry in source.get("data", []):
                if "ref" in entry:
                    # As sonolus.py's parse_level_data: an unresolved reference reads as 0. The Next SEKAI editor
                    # writes display names (editorName) as references that name no entity.
                    values[entry["name"]] = float(names.get(entry["ref"], 0))
                else:
                    values[entry["name"]] = float(entry["value"])
            for name, value in values.items():
                if name in imports:
                    data[imports[name]["index"]] = value
            if archetype_name == "#BPM_CHANGE":
                bpm_changes.append((values.get("#BEAT", 0.0), values.get("#BPM", 60.0)))
            self.entities.append(
                Entity(
                    index=i,
                    archetype_id=archetype_id,
                    data=data,
                    memory=[0.0] * self.memory_length,
                    shared=[0.0] * self.shared_length,
                    from_level=True,
                    name=source.get("name"),
                )
            )
        bpm_changes.sort(key=lambda change: change[0])
        if bpm_changes:
            if bpm_changes[0][0] != 0.0:
                bpm_changes.insert(0, (0.0, bpm_changes[0][1]))
            self.bpm_changes = bpm_changes

    # Lifecycle ------------------------------------------------------------------------------------------------------

    def callback(self, entity: Entity, name: str) -> float | None:
        info = self.archetypes[entity.archetype_id].get(name)
        if info is None:
            return None
        self.current = entity
        self.blocks[10000] = []
        try:
            return self.run(self.nodes[info["index"]])
        finally:
            self.current = None

    def _ordered(self, entities: list[Entity], name: str) -> list[Entity]:
        def key(entity: Entity):
            info = self.archetypes[entity.archetype_id].get(name)
            return (info.get("order", 0) if info else 0, entity.index)

        return sorted((e for e in entities if name in self.archetypes[e.archetype_id]), key=key)

    def prepare(self) -> None:
        level_entities = list(self.entities)
        for entity in self._ordered(level_entities, "preprocess"):
            self.callback(entity, "preprocess")
        for entity in self._ordered(level_entities, "spawnOrder"):
            entity.spawn_order = self.callback(entity, "spawnOrder") or 0.0
        self.spawn_queue = sorted(level_entities, key=lambda e: e.spawn_order)

    def step(self, time: float, delta_time: float, touches: list[Touch]) -> None:
        self.time = time
        self.draws = []
        live = [t for t in touches if t.start <= time and not t.ended]
        self.blocks[RUNTIME_UPDATE] = [time, delta_time, time, float(len(live)), 0.0]
        array = []
        for touch in live:
            x, y = touch.position(time)
            started = not touch.started
            ended = time >= touch.end
            last = touch.last if touch.last is not None else (x, y)
            dx, dy = x - last[0], y - last[1]
            vx, vy = (dx / delta_time, dy / delta_time) if delta_time > 0 else (0.0, 0.0)
            sx, sy = touch.position(touch.start)
            array += [
                float(touch.id), float(started), float(ended), min(time, touch.end), touch.start,
                x, y, sx, sy, dx, dy, vx, vy, math.hypot(vx, vy), math.atan2(vy, vx),
            ]
            touch.started = True
            touch.ended = ended
            touch.last = (x, y)
        self.blocks[RUNTIME_TOUCH_ARRAY] = array

        spawned = []
        while self.spawn_queue:
            head = self.spawn_queue[0]
            should = self.callback(head, "shouldSpawn")
            if should is not None and should == 0.0:
                break
            self.spawn_queue.pop(0)
            spawned.append(head)
        spawned += self.function_spawns
        self.function_spawns = []
        for entity in spawned:
            entity.state = ACTIVE
        for entity in spawned:
            self.callback(entity, "initialize")

        active = [e for e in self.entities if e.state == ACTIVE]
        for entity in self._ordered(active, "updateSequential"):
            self.callback(entity, "updateSequential")
        if live:
            for entity in self._ordered(active, "touch"):
                self.callback(entity, "touch")
        for entity in active:
            if "updateParallel" in self.archetypes[entity.archetype_id]:
                self.callback(entity, "updateParallel")
        for entity in active:
            if entity.despawn[0] != 0.0:
                self.callback(entity, "terminate")
                entity.state = DESPAWNED

    # Inspection -----------------------------------------------------------------------------------------------------

    def global_values(self, block: int) -> dict[str, dict[str, float]]:
        result = {}
        for name, info in self.layout["globals"].items():
            if info["block"] != block:
                continue
            values = self.blocks.get(block, [])
            result[name] = {
                key: values[info["offset"] + offset] if info["offset"] + offset < len(values) else 0.0
                for key, offset in info["fields"].items()
            }
        return result

    def entity_fields(self, entity: Entity, storage: str) -> dict[str, float]:
        name = self.archetypes[entity.archetype_id]["name"]
        fields = self.layout["archetypes"].get(name, {}).get(storage, {})
        values = {"data": entity.data, "memory": entity.memory, "shared": entity.shared}[storage]
        return {key: values[offset] if offset < len(values) else 0.0 for key, offset in fields.items()}

    def archetype_name(self, entity: Entity) -> str:
        return self.archetypes[entity.archetype_id]["name"]
