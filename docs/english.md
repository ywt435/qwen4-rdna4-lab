# Qwen4-35B-A3B on a 16 GB RX 9060 XT

**Recommended for long-input decode on this PC** — [profile B](profile-b.md), standard IQ4R V4, MTP2, INT8 KV, [configuration](../examples/radiance.yaml) plus compact and creditTrace patches. Decode reached 122.23, 121.55 and 94.93 tok/s at about 66K, 147K and 238K input tokens respectively. B exhausted the short reasoning budget twice. Results may vary on other systems.

Single Windows PC, i5-12600KF, 32 GB DDR4, one high-effort stream, 262144-token capacity. Brilliance 2026.12.25 based on Radiance 2.13.0. This is a small case study with one or two trials per arm.

- At 237,683 input tokens, increasing prefill batch size from 640 to 2048 reduced time to the first streamed fragment from 110.42 to 56.02 s. Both answers had an ordering error.
- With four checkpoint slots, increasing the interval from 2048 to 49152 reduced wall time for a five-request editing sequence from 307.76 to 175.50 s. Only three answers passed strict JSON parsing in either arm.
- Capping prefill heat credit at 64 improved decode by 25.2% on a retrieval task, but reduced total request time by only 3.2%. Gains were 2.4–3.8% on two longer generations.
- Moving about 0.5 GiB more expert weights into VRAM improved decode by 1.9–5.4% at the cost of desktop GPU headroom.

Run `python tools/summary.py` offline. The [probe](../tools/probe.py) measures local SSE requests with separate reasoning-inclusive first fragment, visible answer, decode and total time. Keep prompts, sampling, model, routing options, context and cache state fixed within each pair. Check outputs and report truncated responses. The [issue template](../.github/ISSUE_TEMPLATE/hardware.md) accepts other hardware results. Raw prompts, private machine logs and model weights are excluded.

Optional [local inference skill](../skills/local-llm-tuning/SKILL.md) (Chinese instructions). Keep the folder intact. Ask your assistant for a read-only diagnosis and an estimate before committing GPU time. The bundled Python tools measure one local request and compare two sets of trials offline. Ask for results in your own language.
