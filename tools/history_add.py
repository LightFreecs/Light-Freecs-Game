"""Append a dated status note to docs/HISTORY.md without reading the log into Claude's context.

Usage: python tools/history_add.py "Heading" "bullet one" "bullet two" ...
Writes "### <today> — Heading" plus the bullets at the bottom of the file.
"""
import datetime, pathlib, sys

path = pathlib.Path(__file__).resolve().parent.parent / "docs" / "HISTORY.md"
heading, bullets = sys.argv[1], sys.argv[2:]
entry = f"\n### {datetime.date.today():%Y-%m-%d} — {heading}\n" + "".join(f"- {b}\n" for b in bullets)
with path.open("a", encoding="utf-8", newline="\n") as f:
    f.write(entry)
print("added:", heading)
