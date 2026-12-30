"""Read a Brilliance rank0 report and plan log offline. No server actions."""
import argparse
import json
import re
from pathlib import Path

EXPECTED = dict(item.split("=") for item in """
tp=1 max-num-seqs=1 max-model-len=262144 max-num-batched-tokens=2048
gpu-memory-mib=15552 host-pool-mib=7680 placement=expert_tiered
kv-cache-dtype=i8 kv-streaming=49152 kv-host-tokens=262144
num-speculative-tokens=2 checkpoint-slots=4 draft-window=fixed
draft-hybrid=off prefix-cache-mib=0
""".split())


def inspect_plan(plan, log):
    if not isinstance(plan, dict) or any(type(plan.get(k)) is not int or plan[k] < 0
                                        for k in ("proc_cap", "pins", "avail")):
        raise ValueError("Need proc_cap, pins and avail in bytes")
    issues = []
    if plan.get("admitted") is not True:
        issues.append("admission_failed_or_unknown")
    if plan.get("world") != 1 or plan.get("job_known") is not False:
        issues.append("check_device_count_or_job_limits")
    free = plan["avail"] / 2**30
    headroom = (plan["proc_cap"] - plan["pins"]) / 2**20
    if free < 20.5:
        issues.append("below_reference_available_ram")
    if headroom < 3251:
        issues.append("below_reference_pin_margin")
    diff = {}
    for key, expected in EXPECTED.items():
        values = re.findall(r"(?m)^I[ \t]+--" + re.escape(key) + r"[ \t]+(\S+)", log)
        if values != [expected]:
            diff[key] = {"expected": expected, "seen": values}
    staging = re.findall(r"prefill staging\s+([0-9.]+) MiB", log)
    if not staging or any(float(x) <= 0 for x in staging):
        issues.append("missing_or_zero_staging")
    if not re.search(r"vram split\s+weights .*?experts [0-9.]+ GiB", log):
        issues.append("missing_expert_split")
    return {"reference_match": not (issues or diff), "review": issues, "differences": diff,
            "available_gib": round(free, 3), "pin_margin_mib": round(headroom, 2),
            "scope": "Profile B plan only. Does not verify build, model, thinking or runtime safety."}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path)
    parser.add_argument("log", type=Path)
    args = parser.parse_args()
    try:
        result = inspect_plan(json.loads(args.report.read_text(encoding="utf-8-sig")),
                              args.log.read_text(encoding="utf-8-sig", errors="replace"))
    except (OSError, ValueError) as exc:
        parser.error(str(exc))
    print(json.dumps(result, indent=2))
    raise SystemExit(0 if result["reference_match"] else 2)
