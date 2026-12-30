# 复现 B · Windows 单卡长文配置

直接使用请看 [Windows 免编译版](../portable/使用说明.txt)。下文供希望自编 Brilliance 的用户复现。只想参考参数时看 [YAML](../examples/radiance.yaml) 即可。源码仓库不含模型、引擎或驱动。

## 1 · 先准备匹配的构建

- 在 [Brilliance](https://github.com/adamczhang/Brilliance) 2026.12.25 干净源码副本中，按 [版本与补丁说明](../patches/README.md) 核对提交和文件。分别运行 `git apply --check <补丁路径>` 并用 `git apply <补丁路径>` 应用 compact.patch 和 creditTrace.patch，按上游 Windows 步骤构建。使用配套发行版 libr4d.dll。下文把自编程序称为 radiance-credit.exe，这是本机命名。无需 rxHost 或 rxStripe。
- 核对 [普通版 IQ4R V4](https://huggingface.co/davetha/Qwen4-35B-A3B-Radiance-IQ4R-V4) 的来源、布局和文件名。把示例 YAML 复制到独立目录，将 model 改为本地绝对路径，Windows 建议使用正斜杠。不要给其他权重改名来触发 compact。
- 确认设备 0 确实是目标独显、18167 未占用，避免与日用服务争用。先留出桌面和系统余量。历史预检要求启动前可用 RAM 至少 20.5 GiB。显存预算 15552 MiB 在 16 GiB 卡上只留下名义 832 MiB，实际可用量还受驱动和桌面影响。

## 2 · 先估算，暂不启动服务

在新开的 PowerShell 窗口进入仓库根目录，按实际位置改前两行。每次新建独立记录目录。

```powershell
$exe = 'D:/lab/bin/radiance-credit.exe'
$cfg = 'D:/lab/radiance.yaml'
$run = New-Item -ItemType Directory -Path ("private/" + [guid]::NewGuid().ToString())
$env:HIP_VISIBLE_DEVICES = '0'
$env:BRILLIANCE_RX_COMPACT = '1'
$env:BRILLIANCE_RX_FILE_CACHE = '0'
$env:BRILLIANCE_SDMA = '0'
$env:PAL_DISABLE_SDMA = '1'
$env:BRILLIANCE_COPY_KERNELS = 'auto'
$env:RX_PROMPT_CREDIT = '64'
$env:RX_HEAT_TRACE = $null
$env:RX_HEAT_LIMIT = $null
$env:BRILLIANCE_PLAN_FIGURES = Join-Path $run.FullName 'estimate'
& $exe --estimate-gpu-memory 3 --config $cfg 2>&1 | Out-File "$run/estimate.plan.log" -Encoding utf8
if ($LASTEXITCODE -ne 0) { throw 'Estimate failed' }
python skills/local-llm-tuning/scripts/check_plan.py "$run/estimate.rank0.json" "$run/estimate.plan.log"
if ($LASTEXITCODE -ne 0) { throw 'Review the plan before continuing' }
```

历史预检使用 compact 构建，正式请求用 credit 构建。上例统一用已合入两项改动的构建，需核对本地估算输出。检查器比对 15 个字段及内存条件。[判断依据与退路](../skills/local-llm-tuning/references/brilliance.md)。即使匹配，也要确认当前空闲量、补丁和模型。

## 3 · 确认后单独启动

在同一窗口，检查通过且资源仍充足时执行。关闭该实验服务和窗口即可撤销本次环境变量。

```powershell
$env:BRILLIANCE_PLAN_FIGURES = $null
& $exe --config $cfg
```

服务就绪后另开窗口，从仓库根目录发一条短题。先确认客户端连接的是本地测试端口。

```sh
python tools/probe.py --port 18167 --model qwen4-35b-a3b --label B --prompt examples/reason.txt --high --limit 6144 --answer answer-B.txt
```

短题最优值 225，B 曾两次截断，保留失败记录。检查正文、实际思考和 finish。先验证普通工作量，再逐步增加真实输入，参考 [复测说明](reproduce.md)。按历史保护线，系统可用低于 2 GiB 或降幅超过 20 GiB 即停。上述命令没有自动监控，须另行观察资源。

默认保留四个检查点槽。49152 在本配置指 KV 显存环，编辑实验中同值的 checkpoint-interval 是另一项独立设置。
