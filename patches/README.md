# Windows Brilliance 实验补丁

基线为 [Brilliance](https://github.com/adamczhang/Brilliance) 2026.12.25 源码包，内含 Radiance v2.13.0，提交 fdf733d9307ee462d1ac270973b7b7c18fde8609。本地源码 zip 的 SHA-256 为 016bb714629292d8264e719c98bc1b6ab7b53cb27064480c8ee6946636cc0542。补丁在该源码包的 LF 文件上逐个应用通过。各补丁独立，先在干净副本运行 git apply --check，再应用目标补丁，依上游 Windows 构建说明编译。没有打包依赖或发布二进制。

1. compact.patch 修改 core/engine_load.cpp 和 engine_bringup.cpp，新增 rx_compact.h。单卡单序列文本测试缩小输入缓冲并禁止超预算的回退分配，工作区不足时会拒绝加载。只为已核对布局的 qwen4-35b-a3b-iq4r-v4.rad 与 BRILLIANCE_RX_COMPACT=1 启用。文件名判断无法验证权重布局。C 在比对布局后用独立目录的硬链接；其他模型需独立核对并修改检查。保持原有主机余量、锁页检查。
2. creditTrace.patch 修改 core/place/heat.cpp。RX_PROMPT_CREDIT 可取 64 或 128，未设置时走原计分。RX_HEAT_TRACE 只在诊断时设置，关闭请移除变量。RX_HEAT_LIMIT 在正式对照中留空。实验只调整驻留评分，计算仍由原路由决定。
3. rxHost.patch 修改 libr4d/r4d_selftest.cpp，专供独立微基准。只用单一路由。设置 R4D_PERF_IQR_SHAPE=qwen4、R4D_PERF_IQR_B=4、R4D_PERF_IQR_COLD=1、R4D_PERF_IQR_PINS=0。运行 r4d_selftest.exe libr4d.dll --perfmoeiqr 3 48 256 8 0 1。RX_HOST 取 0/1/2/3/5/23，RX_START 取 0/11/22，每个位置 240 次，取 HIP 事件中位数。1 token 对照首个参数改 1，RX_HOST 取 0/1/2/8，RX_START 取 0/4/7。
4. rxStripe.patch 修改 libr4d/r4d_moe_iqr.hip。RX_STRIPE=0 是自编基线，4 为四块轮转，2 为 Gate Up 集中读取。仅为 Qwen4 指定形状验证过。负结果见质量记录。

本机最终测量使用 compact 和 creditTrace，发行版 libr4d.dll，另有关闭状态的文件缓存实验代码。重新构建的文件哈希可能不同。还原时切回原程序及原配置。沿用上游 Apache-2.0 声明，修改以补丁形式列出。
