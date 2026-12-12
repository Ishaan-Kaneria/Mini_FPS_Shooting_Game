"""Validate the design catalogue using only Python's standard library."""
import json
from pathlib import Path
import re
import sys

root = Path(__file__).resolve().parents[1] / "Docs/rules/catalog"
seen = set()
errors = []
for path in sorted(root.glob("*.json")):
    try:
        rows = json.loads(path.read_text())
        if not isinstance(rows, list):
            raise ValueError("expected a list of rules")
        for index, row in enumerate(rows, 1):
            if not isinstance(row, dict):
                raise ValueError(f"row {index} must be an object")
            key = row.get("id", "")
            if not isinstance(key, str) or not re.fullmatch(r"[A-Z]+-[0-9]{3,}", key) or key in seen:
                raise ValueError(f"invalid or duplicate rule ID at row {index}: {key}")
            seen.add(key)
            for field in ("when", "rule", "example"):
                if not isinstance(row.get(field), str) or not row[field].strip():
                    raise ValueError(f"{key} requires {field}")
            if (type(row.get("revision")) is not int or row["revision"] < 1
                    or row.get("status") not in ("proposed", "confirmed", "retired")
                    or row.get("delivery") not in ("unverified", "implemented", "tested")
                    or not isinstance(row.get("parameters"), dict)):
                raise ValueError(f"{key} has invalid metadata")
    except (ValueError, OSError) as error:
        errors.append(f"{path.name}: {error}")
if errors or not seen:
    sys.exit("\n".join(errors) or "Empty rule catalogue")
print(f"{len(seen)} unique rules validated")
