# B 版启动器维护说明

发布包的入口是 Qwen4-Lab.exe。日常使用看 [说明](使用说明.txt)。本目录只含启动器源文件。Windows x64 的 .NET Framework 4.8 自带编译器即可打包，须先备好与历史哈希匹配的 [B 版引擎](../patches/README.md)。在仓库根目录执行

```powershell
./portable/build.ps1 -Engine D:/lab/bin/radiance-credit.exe -Output D:/lab/release
```

构建脚本将指定二进制和 YAML 作为资源嵌入。重编引擎的哈希可能改变，需重新验证并同步 build.ps1 和 Launcher.cs。运行库取自 Brilliance 2026.12.25 原版 ZIP，经 SHA-256 核对后仅提取所需目录。分享时保留使用说明、LICENSE、NOTICE、第三方声明与修改说明。禁止把个人运行目录当成发布包。

## 验证范围

- 用本机原版 ZIP 完成导入，核对普通版模型完整哈希。通过上游 ZIP 地址的 HTTP 可达性检查。未走完整在线下载流程。
- `Qwen4-Lab.exe --plan "模型绝对路径" "上游ZIP绝对路径"` 只执行准备和引擎估算，不启动推理。写入 local，退出码 0 为预检通过。图形启动额外检查可用 RAM。
- 对比完整与精简运行库日志，均选中 libavx 2435、libgeneric 394、libr4d 2232 个算子区间，识别普通版 qwen4exp 和 high。当前资源不足时二者均被 host-floor 拒绝。程序识别历史通过的 B 计划，并对 loaded、loading、failed 三种模拟状态分别判断。
- 尚需在空闲机器上实测启动、首条回答、停止和重新加载。发布前确认服务仅监听回环，客户端实际使用 high。首次启动后模型校验依赖路径与修改时间，替换权重后若需强制复验可用新的解压目录。
