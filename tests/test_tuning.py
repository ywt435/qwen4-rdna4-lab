"""Offline regression tests. No inference service required."""
import importlib.util
import io
import json
from pathlib import Path
from types import SimpleNamespace
import unittest
from unittest.mock import patch


def load(name):
    path = Path(__file__).resolve().parents[1] / "skills/local-llm-tuning/scripts"
    spec = importlib.util.spec_from_file_location(name, path / (name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


compare = load("compare").compare
probe = load("probe")


class TestTuning(unittest.TestCase):
    def setUp(self):
        args = SimpleNamespace(port=1234, label="A", model="demo", limit=128,
                               high=True, timeout=5, marker=None)
        events = [
            {"choices": [{"delta": {"reasoning_content": "think"}}]},
            {"choices": [{"delta": {"content": "正文"}, "finish_reason": "stop"}]},
            {"usage": {"completion_tokens": 10, "prompt_tokens": 20,
                       "prompt_tokens_details": {"cached_tokens": 0}}}
        ]
        stream = io.BytesIO("".join("data: " + json.dumps(e) + "\n" for e in events).encode())
        with patch.object(probe, "build_opener") as opener, patch.object(
                probe, "perf_counter", side_effect=[0, 1, 2, 5]):
            opener.return_value.open.return_value = stream
            self.row, answer = probe.measure(args, "题目")
        self.assertEqual((answer, self.row["first_s"], self.row["visible_s"]), ("正文", 1, 2))
        self.a = [dict(self.row, quality=True)] * 2

    def test_medians(self):
        report = compare(self.a, [dict(self.a[0], seconds=t) for t in (3, 5)])
        self.assertEqual(report["saved_s"], 1)
        self.assertEqual(report["seconds"]["change_pct"], -20)
        self.assertFalse(report["review"])

    def test_mismatch(self):
        for k, v in dict(limit=32, prompt_sha256="other", cached_tokens=20,
                         high_requested=False, model="other", prompt_tokens=40).items():
            with self.subTest(k=k), self.assertRaises(ValueError):
                compare(self.a, [dict(self.a[0], **{k: v})] * 2)

    def test_quality(self):
        for changes in (dict(quality=False), dict(finish="length"), dict(marker_ok=False)):
            report = compare(self.a, [self.a[0], dict(self.a[0], **changes)])
            self.assertEqual(report["B"]["failed"], 1)
            self.assertNotIn("saved_s", report)

    def test_review(self):
        self.assertIn("B_quality", compare(self.a, [self.row] * 2)["review"])
        rows = [dict(self.a[0], cached_tokens=None, reasoning_seen=False)]
        self.assertCountEqual(compare(rows, rows)["review"],
                              ["single_pair", "cache_unknown", "check_reasoning"])

class TestPlan(unittest.TestCase):
    def test_reference_and_rejections(self):
        mod = load("check_plan")
        plan = dict(admitted=True, world=1, job_known=False, avail=21*2**30,
                    proc_cap=12000*2**20, pins=8749*2**20)
        log = "\n".join(f"I   --{k}  {v}" for k, v in mod.EXPECTED.items())
        log += "\nprefill staging 347.20 MiB\nvram split weights 10 GiB (experts 8 GiB)"
        self.assertTrue(mod.inspect_plan(plan, log)["reference_match"])
        for changes in (dict(admitted=False), dict(pins=plan["pins"]+1),
                        dict(avail=19*2**30), dict(world=2)):
            self.assertFalse(mod.inspect_plan(dict(plan, **changes), log)["reference_match"])
        for bad in (log.replace("347.20", "0"), log.replace("15552", "15040"), log+log):
            self.assertFalse(mod.inspect_plan(plan, bad)["reference_match"])
