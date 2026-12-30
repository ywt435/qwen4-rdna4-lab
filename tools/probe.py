"""Keep the original repository CLI available."""
from pathlib import Path
import runpy

if __name__ == "__main__":
    runpy.run_path(str(Path(__file__).resolve().parents[1] /
                       "skills/local-llm-tuning/scripts/probe.py"), run_name="__main__")
