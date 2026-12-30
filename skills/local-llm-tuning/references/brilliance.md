# 复核 Brilliance 2026.12.25 的单卡计划

仅适用 Windows RX 9060 XT 16 GB、32 GB DDR4、普通 Qwen4-35B-A3B IQ4R V4 的 B 方案参考。其他硬件只比较差异，勿强制匹配。无对应文件就回到通用诊断。

在技能目录运行 `python scripts/check_plan.py estimate.rank0.json estimate.plan.log`，传入同一次 --estimate-gpu-memory 3 生成的报告与文本日志。工具只读，不启动服务。返回 2 时看 review 和 differences。返回 0 只表示已检查的字段匹配。

- admission 失败先读 refusal。多卡或受进程组限额约束时另查设备和 job 余量。发现缺字段、重复字段先排除版本或日志混合。
- proc_cap 减 pins 是估算后锁页余量，字节转 MiB。此版本还另行准入 KV 镜像，本机预留 2838 MiB 镜像、285 MiB 其他锁页、128 MiB 缓冲，共 3251 MiB。启动前可用 RAM 20.5 GiB 是本机筛选值。两项独立检查，新版本须核对镜像是否已计入。
- 若显存紧张，先退出本次实验，评估较小批次。可另测历史显存/主机池 15040/8160 MiB 组合，它会增加主机压力，须重新估算。锁页不足时不可直接增大主机池。staging 为零或缺失时先核对构建和工作区，不能直接跑满窗。
- 正式请求另验普通权重、compact、creditTrace、RX_PROMPT_CREDIT=64、高思考、模板和首轮资源。启动日志默认 credit cap 512 不能证明预填充分支是否覆盖，补丁仅在 prefill 分支读取指定上限。配置窗口和真实输入分别记录。
