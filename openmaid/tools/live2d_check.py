"""Check the port's Live2D evaluation against native AGE 4.60B on the frames a running game draws.

Usage:
  py -3.11 -X utf8 tools/live2d_check.py --model TITLE.MOC [--motion TITLE.MTN] [--frames 3] [--pid PID]
         [--context ADDRESS] [--game amayui] [--keep DIR]

It attaches to a running native AGE late (never at its start, which trips the game's protection; start it with
`drive.py --game amayui native start`), and reads, for each model draw of the next frames:
- the model's parameter values as `live2d_ModelContext_draw@0x4c4320` starts;
- each mesh `live2d_DrawParam_D3D_drawTexture_buffered@0x4c1ea0` draws inside it: its texture number, opacity, blend
  and points;
- the elapsed time of the motion that last updated before it (`live2d_Live2DMotion_updateParamExe@0x4bdb40`).

Then `Ome.Cli live2d-pose` evaluates the model at native's parameters, and the points and opacities must equal native's
as float32 bit for bit. With `--motion`, it also plays the motion as the game's op 0x34e sites load it (looping, no
fade-in) to native's elapsed time, blending over the parameters of the same model's previous draw as native does, and
the parameters and points must equal native's; a model's first draw captured has no previous one, so its motion is not
checked. The motion's time is the last queue entry's, so the check holds while one motion plays, as at amayui's op
0x34e sites; two entries fading over each other are not checked.

A screen may draw several models, each through its own model context. A draw is the model's when it has at least the
model's parameters and the port, at its parameters, draws as many meshes; another model's draws are listed and
skipped. `--context ADDRESS` (as the listing prints it) keeps one context's draws alone, for two slots of one model.
Exit 0 when every draw of the model compared equal, 1 when one did not or none was the model's, 2 on a usage or attach
error. The addresses are 4.60B's (/amayui/4.60B in Ghidra); the live2d design's §5 says what the
check is for.
"""
from __future__ import annotations

import argparse
import json
import struct
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import paths
from frida_runtime import frida

AGENT = r"""
const base = Process.getModuleByName('AGE.EXE').base.sub(0x400000);
let left = %FRAMES%, frame = null, motion = null;
Interceptor.attach(base.add(0x4bdb40), {      // live2d_Live2DMotion_updateParamExe(model, int64 now, float w, ent)
  onEnter() {
    const sp = this.context.esp;
    const now = sp.add(8).readS64(), entry = sp.add(0x14).readPointer();
    motion = { elapsed: now.sub(entry.add(0x10).readS64()).toNumber(), weight: sp.add(0x10).readFloat() };
  }
});
Interceptor.attach(base.add(0x4c4320), {      // live2d_ModelContext_draw (this = the model context)
  onEnter() {
    if (left <= 0 || frame !== null) return;
    const values = this.context.ecx.add(0x14).readPointer();
    const data = values.add(4).readPointer(), count = values.add(8).readU32();
    const parameters = [];
    for (let i = 0; i < count; i++) parameters.push(data.add(4 * i).readFloat());
    frame = { context: this.context.ecx.toString(), parameters, meshes: [], motion };
    motion = null;
    this.capturing = true;
  },
  onLeave() {
    if (!this.capturing) return;
    send(frame);
    frame = null;
    left--;
  }
});
Interceptor.attach(base.add(0x4c1ea0), {      // live2d_DrawParam_D3D_drawTexture_buffered
  onEnter() {
    if (frame === null) return;
    const sp = this.context.esp;
    const count = sp.add(0xc).readU32(), points = sp.add(0x14).readPointer();
    const xy = [];
    for (let i = 0; i < count; i++) xy.push(points.add(20 * i).readFloat(), points.add(20 * i + 4).readFloat());
    frame.meshes.push({ texture: sp.add(4).readU32(), opacity: sp.add(0x1c).readFloat(), blend: sp.add(0x28).readU32(),
                        points: xy });
  }
});
"""


def f32(value: float) -> float:
    return struct.unpack("f", struct.pack("f", value))[0]


def capture(pid: int, frames: int) -> list[dict]:
    session = frida.attach(pid)
    received: list[dict] = []
    script = session.create_script(AGENT.replace("%FRAMES%", str(frames)))
    script.on("message", lambda message, data: received.append(message["payload"]) if message["type"] == "send"
              else print(f"live2d_check: {message}", file=sys.stderr))
    script.load()
    deadline = time.time() + 20
    while len(received) < frames and time.time() < deadline:
        time.sleep(0.05)
    script.unload()
    session.detach()
    return received


def pose(game: str, model: str, out: Path, extra: list[str]) -> dict:
    command = ["dotnet", "run", "--project", "engine/Ome.Cli/Ome.Cli.csproj", "--no-build", "-c", "Release", "--",
               "live2d-pose", "--game", game, "--model", model, "--json", str(out), *extra]
    result = subprocess.run(command, cwd=paths.REPO, capture_output=True, text=True, encoding="utf-8")
    if result.returncode != 0:
        raise RuntimeError(f"live2d-pose failed: {result.stdout.strip()} {result.stderr.strip()}")
    return json.loads(out.read_text(encoding="utf-8"))


def compare_points(native: dict, port: dict) -> tuple[int, int, int]:
    """(coordinates equal, coordinates, meshes whose opacity, texture or point count differs)"""
    equal = total = meshes = 0
    if len(native["meshes"]) != len(port["meshes"]):
        return 0, 0, abs(len(native["meshes"]) - len(port["meshes"]))
    for n, p in zip(native["meshes"], port["meshes"]):
        if (len(n["points"]) != len(p["points"]) or f32(n["opacity"]) != f32(p["opacity"])
                or n["texture"] != p["texture"]):
            meshes += 1
        for a, b in zip(n["points"], p["points"]):
            total += 1
            equal += f32(a) == f32(b)
    return equal, total, meshes


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--model", required=True, help="the .MOC native draws")
    parser.add_argument("--motion", help="the .MTN its op 0x34e loaded, to check the motion too")
    parser.add_argument("--frames", type=int, default=3, help="model draws to capture (default 3)")
    parser.add_argument("--pid", type=int, help="AGE.EXE's process (default: the only one running)")
    parser.add_argument("--context", help="keep only the draws of this model context (an address the run lists)")
    parser.add_argument("--game", default="amayui", help="the game id Ome.Cli reads the model from (default amayui)")
    parser.add_argument("--keep", type=Path, help="a folder to keep native's and the port's JSON in")
    args = parser.parse_args()

    pid = args.pid
    if pid is None:
        running = [p.pid for p in frida.get_local_device().enumerate_processes() if p.name.upper() == "AGE.EXE"]
        if len(running) != 1:
            print(f"live2d_check: {len(running)} AGE.EXE processes run; give --pid", file=sys.stderr)
            return 2
        pid = running[0]
    try:
        draws = capture(pid, args.frames)
    except frida.ProcessNotFoundError as error:
        print(f"live2d_check: {error}", file=sys.stderr)
        return 2
    if not draws:
        print("live2d_check: native drew no Live2D model within 20 seconds", file=sys.stderr)
        return 1

    folder = args.keep or Path(tempfile.mkdtemp(prefix="live2d-check-"))
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "native.json").write_text(json.dumps(draws, indent=1), encoding="utf-8")
    ids = [parameter["id"] for parameter in pose(args.game, args.model, folder / "ids.json", [])["parameters"]]
    failed = False
    checked = 0
    previous: dict[str, dict] = {}
    for index, draw in enumerate(draws):
        before = previous.get(draw["context"])
        previous[draw["context"]] = draw
        if args.context and int(draw["context"], 16) != int(args.context, 16):
            continue
        if len(draw["parameters"]) < len(ids):
            print(f"skip draw {index}: context {draw['context']} has {len(draw['parameters'])} parameters, the model "
                  f"{len(ids)}: another model")
            continue
        params: list[str] = []
        for number, value in enumerate(draw["parameters"][:len(ids)]):
            params += ["--param", f"{ids[number]}={value!r}"]
        at_native = pose(args.game, args.model, folder / f"port-{index}.json", params)
        if not args.context and len(at_native["meshes"]) != len(draw["meshes"]):
            print(f"skip draw {index}: context {draw['context']} draws {len(draw['meshes'])} meshes, the model at its "
                  f"parameters {len(at_native['meshes'])}: another model")
            continue
        checked += 1
        equal, total, meshes = compare_points(draw, at_native)
        ok = total > 0 and equal == total and meshes == 0
        line = (f"draw {index}: at native's {len(draw['parameters'])} parameters, {len(draw['meshes'])} meshes, "
                f"coordinates equal {equal}/{total}, meshes differing {meshes}")
        if args.motion:
            motion = draw.get("motion")
            if motion is None:
                line += "; no motion updated before it"
                ok = False
            elif before is None:
                line += "; the model's first draw captured: its motion is not checked"
            else:
                over: list[str] = []
                for number, value in enumerate(before["parameters"][:len(ids)]):
                    over += ["--param", f"{ids[number]}={value!r}"]
                played = pose(args.game, args.model, folder / f"port-motion-{index}.json",
                              [*over, "--motion", args.motion, "--at", str(motion["elapsed"])])
                differing = [pid_ for number, pid_ in enumerate(ids)
                             if number < len(draw["parameters"])
                             and f32(draw["parameters"][number]) != f32(played["parameters"][number]["value"])]
                m_equal, m_total, m_meshes = compare_points(draw, played)
                ok = ok and not differing and m_total > 0 and m_equal == m_total and m_meshes == 0
                line += (f"; the motion at {motion['elapsed']} ms: parameters differing {len(differing)}"
                         f"{' ' + ', '.join(differing[:4]) if differing else ''}, coordinates equal "
                         f"{m_equal}/{m_total}")
        print(("ok   " if ok else "FAIL ") + f"context {draw['context']} " + line)
        failed |= not ok
    if checked == 0:
        print(f"live2d_check: none of the {len(draws)} draws captured was {args.model}'s", file=sys.stderr)
        failed = True
    if args.keep:
        print(f"live2d_check: JSON in {folder}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
