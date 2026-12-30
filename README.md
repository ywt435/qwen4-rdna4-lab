# Qwen4 on RX 9060 XT · 16 GB 显存下的长文推理实测

Windows · RX 9060 XT 16 GB · i5-12600KF · 32 GB DDR4 · Qwen4-35B-A3B

[English summary](docs/english.md) · [复测指南](docs/reproduce.md) · [质量与失败记录](docs/quality.md) · [逐次数据](data) · [实验补丁](patches)

在这台机器上，最节省时间的改动发生在**读入长文和恢复前缀**。一次 238K 源码检索中，调整专家热度后，生成速率从 73.42 提到 91.90 tok/s，但读完问题并答完只省了 2.21 秒。另一个同量级的长文核对任务，单独调大预填充批次，就让第一段响应提前了 54 秒。

## 四项可以在自己机器上验证的改动

|你的症状|单独对比的改动|本机观察|适用条件与代价|
|---|---|---|---|
|大文件打开后等很久|读入批次 640 → 2048|237,683 输入，首片 110.42 → 56.02 秒，缩短 49.3%|固定主机池与显存预算。两边都排错了两条记录的顺序|
|正文中间改几行就重算|四个检查点槽，间隔 2048 → 49152|约 238K，五次编辑请求合计 307.76 → 175.50 秒，缩短 43.0%|检查点覆盖更早的前缀，落点之间可能需要回算更多|
|读完长文后生成开头慢|把预填充对专家热度的计分上限从 512 降到 64|约 238K 检索生成 +25.2%，66K 代码 +2.4%，147K 手册 +3.8%|需源码补丁。长输出后半段收益很小，短期回迁增多|
|持续生成时频繁从主机取专家|显存预算增加 512 MiB，主机池减少 480 MiB|代码 119.09 → 123.97 tok/s，手册 +1.9%，近满窗 +5.4%|桌面显存余量减少 512 MiB。两个预算一起改，不能各自归因|

四行来自不同对照，收益不能相加。单请求、高思考、温度 0，窗口容量 262144。首片含思考，速度计入思考 token。每项每组 1–2 轮，编辑项为一轮五次请求。证据只覆盖一台机器。

## 先看完整任务

下表每格为 **生成 tok/s ｜ 请求总秒**。A 为 Strata UD-IQ4_XS MTP4，B 为自编 Brilliance 普通 IQ4R V4 MTP2，C 为相同引擎的 OpenUncensored IQ4R V4 MTP2。三种部署有不同权重、模板和思考预算。跨列只比较实际体验，判断单项优化请用上表。

|任务|A · Strata|B · Radiance 普通|C · Radiance OpenUncensored|
|---|---:|---:|---:|
|66K 真实日志写解析器|83.61 ｜ 148.90|122.23 ｜ 85.97|119.42 ｜ 52.87|
|147K 技术文档写中文手册|101.16 ｜ 133.41|121.55 ｜ 81.04|118.13 ｜ 56.46|
|238K 源码检索并解释|70.68 ｜ 133.45|94.93 ｜ 67.32|92.98 ｜ 77.80|

B 的三项生成速率最高。C 在代码题只生成了 4549 token，B 生成了 8691，C 更早完成。短整数题上，B 两次用尽 6144 token 都没交出答案。A 和 C 正常答对。实际选型请先看 [质量、内存中止和复测条件](docs/quality.md)。

## 复算与参与

Python 3.10+ 标准库即可复算，命令在仓库根目录执行。

```sh
python tools/summary.py
```

已有 OpenAI 兼容本地服务时，可以用 [同一道推理题](examples/reason.txt) 检查截断和用时。按本机实际情况填写端口、模型 ID 和思考参数。

```sh
python tools/probe.py --port 18167 --model qwen4-35b-a3b-uncensored --label my-gpu --prompt examples/reason.txt --high --answer answer.txt
```

最想补齐的证据是其他 16 GB 显卡、不同 PCIe 链路、不同内存容量下的同题前后对照。[提交复测结果](.github/ISSUE_TEMPLATE/hardware.md) 时请提供成对结果和失败任务。请保留自己的原始日志，公开时只贴脱敏摘要。

## 来源与范围

基于 [Brilliance](https://github.com/adamczhang/Brilliance) 2026.12.25（上游 Radiance 2.13.0）及 [Strata](https://github.com/Niko1221/Strata)。专家分层、KV 流式缓存、检查点和 IQR 内核来自上游。这里的工作包括本机分配实验、热度计分补丁、固定路由的锁页读取实验和负结果。

目录设计参考 [local-llm-benchmarks](https://github.com/kr4ckhe4d/local-llm-benchmarks) 的硬件与任务记录，以及 [llama-bench](https://github.com/ggml-org/llama.cpp/tree/master/tools/llama-bench) 分开测量读入与生成的方式。本项目用 HTTP 流式请求测端到端延迟，两种计时口径不同。仓库只含实验摘要、工具和补丁。上游声明见 [NOTICE](NOTICE) 和 [LICENSE](LICENSE)。
