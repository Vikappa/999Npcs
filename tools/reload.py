"""Exercise the dedicated server's own mod menu without ever opening a world."""
from pathlib import Path
import os
import re
import select
import subprocess
import time


def send(command):
    child.stdin.write((command + "\n").encode())
    child.stdin.flush()


def menu():
    # ServerModMenu prints one row per local mod. All four tmods are available.
    deadline = time.monotonic() + 180
    chunk = b""
    while time.monotonic() < deadline:
        if not select.select([child.stdout], [], [], 1)[0]:
            continue
        data = os.read(child.stdout.fileno(), 8192)
        if not data:
            break
        transcript.write(data)
        transcript.flush()
        chunk += data
        rows = re.findall(r"(\d+)\t\t(.+?) \((enabled|disabled)\)", chunk.decode(errors="replace"))
        if len(rows) == 4:
            return {name.strip(): (index, state == "enabled") for index, name, state in rows}
        if b"Exception" in chunk or b"An error occurred" in chunk:
            break
    raise RuntimeError(chunk[-1000:].decode(errors="replace"))


base = {"999Npcs"}
thor = {"Thorium Mod"}
cal = {"Calamity Mod", "Calamity Mod Music"}
sequence = [base, base | thor, base, set(), base, base | cal, base | cal | thor, base | thor, base]
run = Path.cwd()
assert run.parent.name == ".test" and run.name.startswith("reload-")
args = ["./dotnet/dotnet", "tModLoader.dll", "-server", "-nosteam",
        "-tmlsavedirectory", str(run / "save"), "-steamworkshopfolder", str(run / "empty")]
with open("menu.log", "wb") as transcript, open("steps.log", "w") as steps:
    child = subprocess.Popen(args, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    try:
        offset = 0
        send("m")
        for i, expected in enumerate(sequence):
            entries = menu()
            enabled = {k for k, v in entries.items() if v[1]}
            assert enabled == expected and set(entries) == base | cal | thor, entries
            full = Path("tModLoader-Logs/server.log").read_text()
            section = full[offset:]
            offset = len(full)
            assert "Mod Load Completed" in section, section[-600:]
            for name, group in [("tModLoader", base), ("CalamityMod", cal), ("ThoriumMod", thor)]:
                count = section.count("[NineNpcs]: " + name + ":")
                assert count == int(group <= expected), (name, count, section[-600:])
            status = f"PID {child.pid} / load {i+1} OK / " + (", ".join(sorted(enabled)) or "no mods")
            print(status, flush=True)
            print(status, file=steps, flush=True)
            if i + 1 == len(sequence):
                break
            for name in sorted(expected ^ sequence[i + 1]):
                send(entries[name][0])
                entries = menu()
            send("r")
            send("m")
    finally:
        if child.poll() is None:
            child.terminate()
            try:
                child.wait(10)
            except subprocess.TimeoutExpired:
                child.kill()
                child.wait()
