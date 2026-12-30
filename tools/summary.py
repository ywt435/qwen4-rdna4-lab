"""Recompute tuning and portable build comparisons from sanitized measurements."""
import csv
from pathlib import Path
from statistics import mean, median

DATA = Path(__file__).resolve().parents[1] / "data"


def read(name):
    with (DATA / (name + ".csv")).open(encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def compare(title, left, right, metric, total=False):
    def collect(rows):
        return sorted((r["input_hash"], r["finish"]) for r in rows)

    if not left or collect(left) != collect(right):
        raise ValueError(f"Unmatched inputs or stop conditions in {title}")
    if any(r["finish"] != "stop" for r in left + right):
        raise ValueError(f"Incomplete generation in {title}")
    reduce_values = sum if total else mean
    before, after = [reduce_values(float(r[metric]) for r in rows) for rows in (left, right)]
    def all_outputs(rows):
        return sorted((r["input_hash"], r["hash"]) for r in rows)

    identical = all_outputs(left) == all_outputs(right)
    print(f"{title:25} {metric:8} {before:7.2f} -> {after:7.2f} "
          f"{(after/before-1)*100:+6.1f}%   n={len(left)} per arm   same text={identical}")


def main():
    portable = read("portable")
    for stage in ("parser", "docs", "830000"):
        arms = [[r for r in portable if r["stage"] == stage and r["build"] == build and r["run"] == "1"]
                for build in ("original", "portable")]
        if any(r["cached_tokens"] != "0" or int(r["thinking_chars"]) <= 0
               for group in arms for r in group):
            raise ValueError(f"Check cache and reasoning for {stage}")
        for metric in ("decode", "ttft", "seconds"):
            compare("Portable " + stage, *arms, metric)
        repeat = [r for r in portable if r["stage"] == stage and r["build"] == "portable"
                  and r["run"] == "2"]
        if repeat:
            compare("Repeat vs first " + stage, arms[1], repeat, "decode")
    for n in ("103410", "237683"):
        rows = [r for r in read("batch") if r["prompt"] == n]
        compare("Prefill " + n, *[[r for r in rows if r["batch"] == b]
                                   for b in ("640", "2048")], "ttft")
    for prefix, interval in (("103", "32768"), ("237", "49152")):
        rows = [r for r in read("edit") if r["prompt"].startswith(prefix)]
        groups = [[r for r in rows if r["run"].startswith("reuse" + label)]
                  for label in ("base", interval)]
        compare("Editing " + prefix + "k", *groups, "seconds", total=True)
    rows = read("credit") + read("cross")
    for stage in ("355000", "830000"):
        groups = [[r for r in rows if r["stage"] == stage and cap in r["run"].split("_")[0]]
                  for cap in ("512", "64")]
        compare("Heat " + stage + " chars", *groups, "tps")
        compare("Heat " + stage + " chars", *groups, "seconds")
    for stage in ("parser", "docs"):
        groups = [[r for r in read("holdout") if r["stage"] == stage and r["cap"] == cap]
                  for cap in ("512", "64")]
        compare("Heat " + stage, *groups, "tps")
    for stage in ("parser", "docs", "830000"):
        groups = [[r for r in read("res") if r["stage"] == stage and budget in r["run"]]
                  for budget in ("15040", "15552")]
        compare("Residency " + stage, *groups, "tps")
        compare("Residency " + stage, *groups, "seconds")
    for count in (0, 1, 2, 3, 5, 23):
        rows = [r for r in read("host") if r["live"] == "23" and int(r["host"]) == count]
        print(f"{count:2} of 23 host, Gate Up / Down us",
              *[median(float(r["median_us"]) for r in rows if r["op"] == op)
                for op in ("gate_up", "down")])


if __name__ == "__main__":
    main()
