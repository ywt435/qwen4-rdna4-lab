"""Summarize two JSONL files for one fixed task. Never changes a server."""
import argparse
import json
import math
from pathlib import Path
from statistics import median

METRICS = ("first_s", "visible_s", "decode_tps", "seconds", "completion_tokens")
MATCH = ("model", "prompt_sha256", "prompt_tokens", "high_requested", "limit")


def read(path):
    return [json.loads(line) for line in path.read_text(encoding="utf-8-sig").splitlines()
            if line.strip()]


def compare(a, b):
    if not a or len(a) != len(b):
        raise ValueError("Need equal, nonzero trial counts")
    rows = a + b
    if not all(isinstance(r, dict) for r in rows):
        raise ValueError("Expected JSON objects")
    for key in MATCH:
        if any(r.get(key) is None or r[key] != a[0].get(key) for r in rows):
            raise ValueError("Missing or inconsistent " + key)
    flags = []
    cache = [r.get("cached_tokens") for r in rows]
    if len(set(cache)) > 1:
        raise ValueError("Different cache hits: inspect separately")
    if cache[0] is None:
        flags.append("cache_unknown")
    if a[0]["high_requested"] and any(r.get("reasoning_seen") is not True for r in rows):
        flags.append("check_reasoning")
    if len(a) < 2:
        flags.append("single_pair")
    result = {"trials_per_arm": len(a), "review": flags}
    for label, group in (("A", a), ("B", b)):
        failed = sum(r.get("completed") is not True or r.get("finish") != "stop"
                     or r.get("marker_ok") is False or r.get("quality") is False for r in group)
        pending = sum(r.get("quality") is not True and r.get("quality") is not False
                      for r in group)
        result[label] = {"failed": failed, "unreviewed": pending}
        if failed or pending:
            flags.append(label + "_quality")
    if any(result[k]["failed"] for k in ("A", "B")):
        return result
    for key in METRICS:
        vals = [r.get(key) for r in rows]
        if any(type(v) not in (int, float) or not math.isfinite(v) or v <= 0 for v in vals):
            raise ValueError("Invalid " + key)
        x, y = (median(r[key] for r in group) for group in (a, b))
        result[key] = {"A": x, "B": y, "change_pct": round(100 * (y / x - 1), 2)}
        if key == "seconds":
            result["saved_s"] = round(x - y, 4)
            result["ranges_s"] = [[min(g), max(g)] for g in (vals[:len(a)], vals[len(a):])]
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    args = parser.parse_args()
    try:
        report = compare(read(args.baseline), read(args.candidate))
    except (OSError, TypeError, ValueError) as exc:
        parser.error(str(exc))
    print(json.dumps(report, indent=2))
    raise SystemExit(2 if report["review"] else 0)
