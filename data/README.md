# 数据表索引

逐次响应保留输入与可见正文 SHA-256，run 尾部替换为短标识。同一 run 的内存峰值属于整个服务生命周期，可能重复出现在多个任务行。空白 valid 表示未执行该项自动校验。finish=length 表示达到长度限制。

|表|含义|
|---|---|
|batch.csv|读入批次、混合基线、两组核对题。固定预算取 prompt=103410 或 237683|
|edit.csv|每个 run 五次请求，cache 为复用 token 数，values 为数值核对，valid 为严格格式|
|credit.csv、cross.csv|正反两轮热度。355000、830000 是源码字符数。hit_pct 和 stream_mib_per_step 是路由统计估计|
|holdout.csv|独立代码与文档，cap 为计分上限，visible 为正文首片秒|
|res.csv|成对预算。experts、pinned、peak_drop、rss 单位 GiB|
|gate.csv|Order 为发行插件，Strip 为实验插件，cap 在此表代表策略|
|host.csv|固定路由实验，hash 为算子输出 FNV，median_us 为微秒|
|abc.csv|跨部署逐次记录，含截断和复测。repeat_24 是可见正文重复窗口最高出现次数，不能诊断思考循环|
|portable.csv|同机原版 B 与分享包。original 为原版，portable 为分享包。run 是各组同题复测序号，830000 指源码字符数。预热请求不计入|

prompt 或 tokens_in 为输入 token 数，n 或 tokens_out 为输出 token 数。ttft、seconds 单位秒，tps、decode 为 tok/s。thinking 与 thinking_chars 按字符计，reason 与 thinking_tokens 按 token 计。保留摘要用于审计，敏感原始日志、代码回答与个人配置不随库分发。


[代码检查输出](parser-checks.txt) 每组以 run 与正文哈希开头。real、duplicate、broken、spacing 后两列为实际和期望记录数，lazy 检查读取首条时是否提前消耗后续迭代器。
