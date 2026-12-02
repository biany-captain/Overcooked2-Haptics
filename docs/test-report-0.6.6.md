# 测试报告 — 0.6.6-alpha：原生客机接住确认

2026-12-02。沿用已批准的个人CatchSuccess，补齐客户端确认路径；原波形、优先级、冷却、预算及默认关闭保持原样。0.6.5订单临期和实际四星声音的实测按用户要求延期，均不宣称完成验收。

新增路径只读取ClientPlayerControlsImpl_Default.ApplyServerEvent完成后的InputEventMessage.Catch和非零物品网络ID，使用原厨师身份与Pad映射。不依据飞行/持物时序猜接住。匹配MVID时优先客户端，其他情况保留原服务端候选回退，只装一个来源；不把物品ID永久锁死。

## 验证

- 核心161/161：来源选择用例先因缺API失败，再通过；其余既有路由、波形、协调器、音乐与临期用例完整通过。
- 实际BepInEx配置21/21：既有个人配置/default-off策略沿用，配置代码未改。
- 实际程序集/消息15/15：新读取器先因缺实现失败，后运行真实InputEventMessage，验证Catch/其他事件/错误消息/零ID及完整32位身份过滤。原生IL检查服务端HandleCatch先于Catch发送、客户端Catch分支调用DoCatch。仅开发测试引用本地BepInEx自带Mono.Cecil，不引入游戏运行依赖。
- Unity2017/net35/x86编译0警告、0错误。
- 证据文件evidence/{core,config,probe,build}-tests-0.6.6.txt。静态消息语义、编译和模拟排程不等于Harmony成功加载、真实客机/房主触发或物理反馈验收。

## 交付与待测

本轮不要求用户立即测试。后续统一检查自己空手接住、队友接住静默、普通拾取静默、同一物品重新投接、房主一接一次和全局停止。自动接住仍默认关，真实测试时需要在退出游戏后明确启用Events.CatchSuccess；F6手动预览继续可用。

单次新上下文只读审查535d1d4..ae89324无Critical/Important/Minor，无需修正或二次审查。完整裁定见review-client-catch.md。

已在游戏退出时冷备份0.6.5自身DLL/cfg，只安装最终0.6.6.0 DLL；产物/安装哈希一致，个人cfg字节未变，音频与其他MOD未写入。回退目录artifacts/rollback/0.6.5-before-client-catch-eb6e25b300c445dda432e4e9db10a45f。

分发隔离检查11/11；最终运行/源码归档检查见evidence/packages-0.6.6.txt。原0.6.5完整报告存test-report-0.6.5.md。保留当前星级/音乐和四星排查，不把历史实机结果算作本版通过。PR保持草稿，不合并或正式发布。
