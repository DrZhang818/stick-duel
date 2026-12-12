"""Check the Unity asset tree as it appears in a clean checkout."""

import json
from pathlib import Path
import re
import sys

guids = {}
errors = []
for path in sorted(Path("Assets").rglob("*")):
    if any(part.startswith(".") for part in path.parts):
        continue
    if path.suffix == ".meta":
        if not path.with_suffix("").exists():
            errors.append(f"{path}: missing asset")
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        if not match:
            errors.append(f"{path}: invalid or missing GUID")
        elif match[1] in guids:
            errors.append(f"{path}: duplicate GUID with {guids[match[1]]}")
        else:
            guids[match[1]] = path
    elif not Path(f"{path}.meta").is_file():
        errors.append(f"{path}: missing .meta")

    if path.suffix in {".asmdef", ".json"}:
        try:
            json.loads(path.read_text(encoding="utf-8-sig"))
        except ValueError as exc:
            errors.append(f"{path}: {exc}")

if errors:
    sys.exit("\n".join(errors))
print(f"Checked {len(guids)} Unity asset GUIDs.")
