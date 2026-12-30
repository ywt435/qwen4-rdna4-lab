# RX 9060 XT 16 GB + 32 GB DDR4 跑 Qwen4-35B-A3B

**主推 B · 普通版 IQ4R V4，256K 窗口，高思考，单路文本。** 在这台 Windows、i5-12600KF、RX 9060 XT 16 GB、32 GB DDR4 电脑上，B 在三项长文任务中的生成速度都排第一。适合经常读代码、处理日志、查长文档的用户。

**仅一台机器的实测。** 其他显卡、CPU、内存、驱动和桌面占用都可能改变速度，甚至影响能否加载。同配置也建议先做内存预检。256K 是配置容量，最长实测约 238K，未验证满窗连续稳定运行。

[复现主推方案](docs/profile-b.md) · [配置 YAML](examples/radiance.yaml) · [质量与失败](docs/quality.md) · [逐次数据](data/abc.csv) · [可选 AI 调优](skills/local-llm-tuning/SKILL.md) · [English](docs/english.md)

## Windows 免编译启动

使用独立发布包 **Qwen4-Lab-B-win-x64.zip**。解压后打开 `Qwen4-Lab.exe`，选择普通版 `qwen4-35b-a3b-iq4r-v4.rad`，点击「启动模型」。首次需确认下载约 521 MiB 的上游运行库，也可导入原版 ZIP。权重另备。GitHub 源码压缩包不含 EXE。

![首次启动界面](portable/preview.png)

[使用说明与离线准备](portable/使用说明.txt) · [启动器源码](portable/Launcher.cs) · [维护者构建说明](portable/README.md)

这是预览版。本机已核验模型、运行库、内核选择、历史计划和内存不足保护。当前环境未通过引擎内存准入，尚未用这个新启动器完成端到端生成。下方速度来自同一引擎此前的实测。

## 本机推荐配置

|项目|实测设置|
|---|---|
|引擎|Brilliance 2026.12.25（Radiance 2.13.0），自编 compact + creditTrace，搭配发行版 libr4d.dll|
|模型|[Qwen4-35B-A3B IQ4R V4 普通版](https://huggingface.co/davetha/Qwen4-35B-A3B-Radiance-IQ4R-V4)，MTP 2，固定草稿窗口|
|内存分配|显存预算 15552 MiB，主机池 7680 MiB，expert_tiered，预填充热度计分上限 64|
|长文|预填充批次 2048，INT8 KV，显存环 49152 token，主机镜像 262144 token，4 个检查点槽|
|请求|单路，温度 0，请求开启 high 思考。仅加载 YAML 不会开启高思考或应用源码补丁|

**实际要等多久？** 下表是 B 的选定复测，每项一次。首片含思考，生成速度也含思考 token，总时间从发送请求算到流结束。

|任务|首片等待|生成 tok/s|总耗时|
|---|---:|---:|---:|
|66K 日志写解析器|14.86 秒|122.23|85.97 秒|
|147K 文档写手册|33.61 秒|121.55|81.04 秒|
|238K 源码检索|57.19 秒|94.93|67.32 秒|

主机池只占一部分内存。以上复测的系统可用 RAM 最大降幅为 16.52–16.59 GiB。早期连续测试曾因余量不足中止，后台下载期间手册仅 95.78 tok/s。短整数题两次触及 6144 token 上限都没给出答案。重视短题完成率或交付时间的用户请同时看 C。

## 和另外两套部署对照

下表每格为 **生成 tok/s ｜ 请求总秒**。A 为 Strata UD-IQ4_XS MTP4，B 为自编 Brilliance 普通 IQ4R V4 MTP2，C 为相同引擎的 OpenUncensored IQ4R V4 MTP2。三种部署有不同权重、模板和思考预算。跨列只比较实际体验，单项优化见下方四项实验。

|任务|A · Strata|B · Radiance 普通|C · Radiance OpenUncensored|
|---|---:|---:|---:|
|66K 真实日志写解析器|83.61 ｜ 148.90|122.23 ｜ 85.97|119.42 ｜ 52.87|
|147K 技术文档写中文手册|101.16 ｜ 133.41|121.55 ｜ 81.04|118.13 ｜ 56.46|
|238K 源码检索并解释|70.68 ｜ 133.45|94.93 ｜ 67.32|92.98 ｜ 77.80|

B 的三项生成速率最高。C 在代码题只生成了 4549 token，B 生成了 8691，C 更早完成。短整数题上，B 两次用尽 6144 token 都没交出答案。A 和 C 正常答对。实际选型请先看 [质量、内存中止和复测条件](docs/quality.md)。

## 四项可以在自己机器上验证的改动

|你的症状|单独对比的改动|本机观察|适用条件与代价|
|---|---|---|---|
|大文件打开后等很久|读入批次 640 → 2048|237,683 输入，首片 110.42 → 56.02 秒，缩短 49.3%|固定主机池与显存预算。两边都排错了两条记录的顺序|
|正文中间改几行就重算|四个检查点槽，间隔 2048 → 49152|约 238K，五次编辑请求合计 307.76 → 175.50 秒，缩短 43.0%|检查点覆盖更早的前缀，落点之间可能需要回算更多|
|读完长文后生成开头慢|把预填充对专家热度的计分上限从 512 降到 64|约 238K 检索生成 +25.2%，66K 代码 +2.4%，147K 手册 +3.8%|需源码补丁。长输出后半段收益很小，短期回迁增多|
|持续生成时频繁从主机取专家|显存预算增加 512 MiB，主机池减少 480 MiB|代码 119.09 → 123.97 tok/s，手册 +1.9%，近满窗 +5.4%|桌面显存余量减少 512 MiB。两个预算一起改，不能各自归因|

四行来自不同对照，收益不能相加。单请求、高思考、温度 0，窗口容量 262144。首片含思考，速度计入思考 token。每项每组 1–2 轮，编辑项为一轮五次请求。证据只覆盖一台机器。

## 可选 · 让你的 AI 帮你判断值不值得调

**可以只诊断，完全不跑分。** 长文高思考复测可能占用电脑几十分钟甚至更久。比如单次 90 秒，3 道题、两种配置、各测两遍就要 18 分钟，还没算加载和检查。没有空闲时间可以跳过。

下载解压后，把 [SKILL.md](skills/local-llm-tuning/SKILL.md) 交给能读取本地文件的 AI，保留同目录的脚本和参考资料。也可将整个 [local-llm-tuning](skills/local-llm-tuning) 目录复制到支持 Agent Skills 的客户端技能目录，Codex 用户可放在 `~/.codex/skills/` 下。无需安装推理框架即可阅读。

**第一次用可以直接发这句话**

> 请按 skills/local-llm-tuning/SKILL.md 检查我的本地模型。只读配置和日志，先告诉我慢在哪、最值得试的一项、要花多久、会占多少资源。先不跑测试，不改配置。

**愿意花时间时再发**

> 用 $local-llm-tuning 做一次 20 分钟以内的对照，只用已有模型和独立测试环境。保留原精度、上下文和思考设置。用我的中文和代码任务检查答案，时间不够就停。告诉我实际省几秒，有没有答错，别替换日用版。

换卡、换量化或换稠密模型时重新测基线。[按症状选实验](skills/local-llm-tuning/references/experiments.md) · [测速与离线对照](skills/local-llm-tuning/references/measure.md)

## 复算与参与

[复测指南](docs/reproduce.md) · [实验补丁](patches)

Python 3.10+ 标准库即可复算，命令在仓库根目录执行。

```sh
python tools/summary.py
```

已有 OpenAI 兼容本地服务时，可以用 [同一道推理题](examples/reason.txt) 检查截断和用时。按本机实际情况填写端口、模型 ID 和思考参数。

```sh
python tools/probe.py --port 18167 --model qwen4-35b-a3b --label my-gpu --prompt examples/reason.txt --high --answer answer.txt
```

最想补齐的证据是其他 16 GB 显卡、不同 PCIe 链路、不同内存容量下的同题前后对照。[提交复测结果](.github/ISSUE_TEMPLATE/hardware.md) 时请提供成对结果和失败任务。请保留自己的原始日志，公开时只贴脱敏摘要。

## 来源与范围

基于 [Brilliance](https://github.com/adamczhang/Brilliance) 2026.12.25（上游 Radiance 2.13.0）及 [Strata](https://github.com/Niko1221/Strata)。专家分层、KV 流式缓存、检查点和 IQR 内核来自上游。这里的工作包括本机分配实验、热度计分补丁、固定路由的锁页读取实验和负结果。

目录设计参考 [local-llm-benchmarks](https://github.com/kr4ckhe4d/local-llm-benchmarks) 的硬件与任务记录，以及 [llama-bench](https://github.com/ggml-org/llama.cpp/tree/master/tools/llama-bench) 分开测量读入与生成的方式。本项目用 HTTP 流式请求测端到端延迟，两种计时口径不同。仓库只含实验摘要、工具和补丁。上游声明见 [NOTICE](NOTICE) 和 [LICENSE](LICENSE)。
