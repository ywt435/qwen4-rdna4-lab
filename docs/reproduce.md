# 在另一台机器上复测

## 先用已有服务

Python 3.10+，只依赖标准库。从仓库根目录执行 README 的两个命令。probe.py 只向 127.0.0.1 发送单条用户消息，要求 OpenAI Chat Completions 流式响应和 usage。可选 --answer 只写正文，文件必须是新文件。默认只打印一行 JSON 指标。--high 同时发送 reasoning_effort 和模板参数；检查 reasoning_seen 并核对引擎是否接受。--timeout 是套接字等待秒数。

- first_s 从发送到首段思考或正文；visible_s 到首段正文。seconds 到流结束，不含服务启动。
- decode_tps 为输出 token 总量除以从首段到结束的秒数。含思考，对极短回答有偏差。HTTP 等待与引擎内部 prefill 吞吐不同。
- cached_tokens 缺失记为 null。completed 要求正常 stop 且正文非空；正确性需另验。--marker 只查前 60 个字符。截断、空正文或标记失败退出 2，请求失败退出 1。
- [整数题](../examples/reason.txt) 的最优数量为 (4,1,1)，重量 22，价值 225。核对是否给出可运行的穷举过程。该提示词的 UTF-8 SHA-256 与历史输入一致。

## 设计本机对照

1. 先固定权重、驱动、模板、量化、上下文容量、温度、思考、投机深度、输出上限和输入文本。预热用不同问题。冷读组重新启动服务并确认前缀命中为 0。用同一文本文件保持换行一致。
2. 每次只改一个因素，先 A→B 再 B→A，建议至少三对，报告每次耗时、答案和中止原因。多轮编辑保留进程，依次跑原稿、只改提问、改原文 82% 位置、另从原稿改 69% 位置、还原。五次合计算一个样本。
3. 先测一个短任务，再测正常工作量、接近满窗和长输出。给生成预留窗口。历史 238K 是实际输入约 238000 token；容量为 262144。历史代码与手册上限 12288，检索与推理上限 6144，编辑上限 4096。
4. 每 0.5 秒采集可用 RAM 和进程树工作集，另记引擎自报锁页、显存、KV、异常退出。可用量下降包括背景进程。历史保护线是系统可用低于 2 GiB 或降幅超过 20 GiB 即停。probe.py 只发请求，不负责服务内存保护。
5. 低显存先找能稳定加载的配置，逐级增加读入批次，观察 TTFT 与显存余量。其他机器优先复测前两项。只有专家分层且主机有持续权重流量时，再测试热度与显存分配。稠密模型跳过专家实验。不同模型、不同量化都要重测。

## 历史任务与可复现边界

[Strata](https://github.com/Niko1221/Strata) 的 generate.cpp 本机修改版从字符偏移 20000 起取 355000 或 830000 字符，中间插入 NILE-316 与 OLIVE-795 的对应关系，要求首行返回标记，随后中文解释代码与内存开销。日志题读取六次实际服务日志写 Python 流式解析器。手册题读取 Brilliance 的 GUIDE-BRILLIANCE、ARCHITECTURES、OPS、KV-STREAMING、QSA、MOE-W4、GUIDE 七份 Markdown 文档并写中文排障指南。

本地日志和修改过的输入源码未收录。CSV 支持核算历史结果，除公开整数题外，复测时请使用自己的等价文本。输入摘要可用于判断同一轮不同配置是否用了同一输入。模型输出摘要只覆盖可见正文。

## 引擎参数

[示例 YAML](../examples/radiance.yaml) 来源于普通版实测。替换本地模型路径。引擎为 Brilliance 2026.12.25，单路、文本、MTP2、INT8 KV、49152 显存环、262144 主机镜像。普通权重见 [davetha IQ4R V4](https://huggingface.co/davetha/Qwen4-35B-A3B-Radiance-IQ4R-V4)，C 见 [OpenUncensored 量化](https://huggingface.co/davetha/Qwen4-35B-A3B-Uncensored-Radiance-IQ4R-V4)。

|实验|基线|改动|固定条件|
|---|---|---|---|
|读入|640|2048|选 audit 原题，显存 15168 MiB，主机池 8160 MiB|
|编辑|checkpoint-interval 2048|103K 用 32768，238K 用 49152|4 槽、显存 15040、主机池 8160|
|热度|默认 512|RX_PROMPT_CREDIT=64|同上预算，批次 2048，两边 RX_HEAT_TRACE=1|
|驻留|显存/主机池 15040/8160|15552/7680|热度 64、2048 批次，关闭额外热度记录|

以引擎实际准入为准，配置的主机池与进程总锁页不同。先运行内存预检，核对非零 prefill staging、KV 容量、锁页余量。历史用 BRILLIANCE_RX_COMPACT=1、BRILLIANCE_RX_FILE_CACHE=0、BRILLIANCE_SDMA=0、PAL_DISABLE_SDMA=1、BRILLIANCE_COPY_KERNELS=auto。详情见 [源码补丁](../patches/README.md)。
