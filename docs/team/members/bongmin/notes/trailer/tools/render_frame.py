"""Render a trailer start frame in the open Unity Editor.

Usage: python render_frame.py <config name>   (e.g. bc_start)
Needs the project open in Unity with the Pipeline package and the `unity` CLI on PATH.
The scene is built in a preview scene, so no project file changes.
"""
import json
import pathlib
import shutil
import subprocess
import sys

here = pathlib.Path(__file__).resolve().parent
name = sys.argv[1]
config = json.loads((here / "configs" / f"{name}.json").read_text(encoding="utf-8"))
out = here.parent / "frames" / f"{name}.png"

code = (here / "frame_template.cs").read_text(encoding="utf-8")
for key, value in config.items():
    code = code.replace(key, value)
code = code.replace("OUT", out.as_posix())

unity = shutil.which("unity")
if unity is None:
    sys.exit("unity CLI not found on PATH")
result = subprocess.run(
    [unity, "command", "eval", "--timeout", "120", "--result-only", code],
    capture_output=True, text=True, encoding="utf-8",
)
print(result.stdout[-800:], result.stderr[-400:])
print("saved:", out if out.exists() else "NOT WRITTEN")
