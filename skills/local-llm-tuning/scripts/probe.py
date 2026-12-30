"""Measure a local OpenAI-compatible streaming endpoint. Uses only Python's standard library."""
import argparse
import hashlib
import json
from pathlib import Path
from time import perf_counter
from urllib.request import Request, build_opener, ProxyHandler, HTTPRedirectHandler
from urllib.error import HTTPError


class LocalOnly(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        raise ValueError("Unexpected redirect from local server")


def digest(text):
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def measure(args, prompt):
    payload = dict(model=args.model, messages=[dict(role="user", content=prompt)],
                   temperature=0, stream=True, max_tokens=args.limit,
                   stream_options=dict(include_usage=True))
    if args.high:
        payload.update(reasoning_effort="high", chat_template_kwargs=dict(
            enable_thinking=True, reasoning_effort="high"))
    url = f"http://127.0.0.1:{args.port}/v1/chat/completions"
    request = Request(url, json.dumps(payload).encode(), {"Content-Type": "application/json"})
    client = build_opener(ProxyHandler({}), LocalOnly())
    first = visible = finish = usage = None
    text = []
    saw_reasoning = False
    start = perf_counter()
    with client.open(request, timeout=args.timeout) as response:
        for line in response:
            if not line.startswith(b"data:"):
                continue
            part = line[5:].strip()
            if part == b"[DONE]":
                break
            event = json.loads(part)
            if "error" in event:
                raise RuntimeError("Server reported a streaming error")
            usage = event.get("usage") or usage
            for choice in event.get("choices", []):
                finish = choice.get("finish_reason") or finish
                delta = choice.get("delta") or {}
                reasoning = delta.get("reasoning_content") or delta.get("reasoning")
                content = delta.get("content")
                now = perf_counter()
                if reasoning or content:
                    first = first or now
                if reasoning:
                    saw_reasoning = True
                if content:
                    visible = visible or now
                    text.append(content)
    end = perf_counter()
    if first is None or not usage or "completion_tokens" not in usage:
        raise ValueError("Need streamed text and completion token counts from the server")
    output = "".join(text)
    cache = (usage.get("prompt_tokens_details") or {}).get("cached_tokens")
    return dict(label=args.label, model=args.model, limit=args.limit, prompt_sha256=digest(prompt),
                output_sha256=digest(output), prompt_tokens=usage.get("prompt_tokens"),
                completion_tokens=usage["completion_tokens"], cached_tokens=cache,
                first_s=round(first-start, 4), visible_s=round(visible-start, 4) if visible else None,
                seconds=round(end-start, 4), decode_tps=round(usage["completion_tokens"]/(end-first), 2),
                high_requested=args.high, reasoning_seen=saw_reasoning, finish=finish,
                marker_ok=args.marker in output[:60] if args.marker else None,
                completed=bool(output.strip()) and finish == "stop"), output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, required=True)
    parser.add_argument("--label", required=True)
    parser.add_argument("--model", required=True)
    parser.add_argument("--prompt", type=Path, required=True)
    parser.add_argument("--high", action="store_true")
    parser.add_argument("--limit", type=int, default=6144)
    parser.add_argument("--timeout", type=int, default=600)
    parser.add_argument("--marker")
    parser.add_argument("--answer", type=Path, help="Optional new file for manual review")
    args = parser.parse_args()
    if not 0 < args.port < 65536 or min(args.limit, args.timeout) < 1:
        parser.error("Invalid port, token limit or timeout")
    if args.answer and args.answer.exists():
        parser.error("Choose a new answer filename")
    try:
        result, output = measure(args, args.prompt.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError, RuntimeError, HTTPError) as error:
        parser.exit(1, f"Measurement failed: {error}\n")
    if args.answer:
        with args.answer.open("x", encoding="utf-8") as file:
            file.write(output)
    print(json.dumps(result, ensure_ascii=True))
    if not result["completed"] or result["marker_ok"] is False:
        raise SystemExit(2)


if __name__ == "__main__":
    main()
