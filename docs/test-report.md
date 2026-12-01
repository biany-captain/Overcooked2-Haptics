# 测试报告 — 0.6.4-alpha：持续BGM识别与四星音频采证

2026-12-01状态补充：用户将本报告的四星实机对比延后，仍为待测。本轮独立修正分发过滤，隔离实际ZIP回归最终11/11，见[分发策略](distribution-policy.md)及evidence/distribution-tests-2026-12-01.txt；没有重编译或替换游戏DLL，也未重复旧核心/配置/接口检查。

2026-11-29。用户确认实际四星无声、F6四星试音有声；三星似乎有声，其他现象未观察。已定位并修正独立PersistentMusic的BGM漏识别；真实四星无声的最终原因和修正后的听感仍待新日志，不能宣称已解决。

## 证据与修改

保存的0.6.3日志有8次可信四星/音频调用接受，全部BGM匹配count=0。素材预载正常，四星开头100ms有非零波形；没有自身音频故障日志。实际程序集证明CampaignAudioManager实例化独立PersistentMusic，旧共享层级查询遗漏它。细节见investigation-four-star-audio.md和evidence/runtime-four-star-audio-0.6.3.txt。

0.6.4读取原生s_allmusic注册表与纯GetAudioSource getter，把这些已确认BGM音源与原共享Music组候选交给同一临时mute所有权管理；保留SFX、原静音状态、离开/销毁/失焦恢复和失败重试，不做全场景搜索或新增Hook。原单参数Core Apply入口保留。

新增只读开始/约100ms音源状态、AudioListener状态/音量、SFX dB和停止请求时序。播放调用接受或isPlaying不等于独立测量的扬声器声音；停止日志区分停止请求与当时是否仍在播放。

所有素材、增益、波形、暂停/危险抢占、个人动作/本队关键提醒、F6/F10和功能开关不变。本轮修正既定的BGM功能并采证，没有猜测性改动音量或取消抢占。

## 软件验证

- 新增核心持续BGM案例先因缺少明确候选入口RED，后GREEN：独立候选、重复来源、SFX不变、移出注册表及失焦恢复。核心145/145，见evidence/core-tests-0.6.4.txt。
- 实际配置20/20，见evidence/config-tests-0.6.4.txt；无配置结构或个人值迁移。
- 实际游戏API/数据12/12，见evidence/probe-tests-0.6.4.txt；新增PersistentMusic注册表/当前音乐对象字段/纯getter的实际元数据检查，不执行Unity。
- Unity2017/net35/x86目标编译零警告、零错误，程序集0.6.4.0，见evidence/build-0.6.4.txt。
- 单次新范围只读审查无Critical/Important/Minor，见review-persistent-bgm.md；没有修复后二次审查。自动音频听感、原无声因果及物理时序均保留待验证，旧范围不重复验收。

## 实机边界与交付

0.6.4尚未实机运行或验收。下一次先比较F6四星音乐的BGM临时静音/恢复，再正常关卡遇到三星或四星时观察有无声音，退出后用新状态日志区分混音、暂停、播放和中断。不要求固定动作顺序或重新测试整套事件。

此前0.6.2个人交付/队友普通上菜静默的用户验收仍保留；0.6.3共享事件只有运行日志证据，四星声音有未解决报告，历史报告保存在test-report-0.6.3.md。房主/本地多手柄/其他模式设备和完整舒适度性能仍后置。

审查通过后已在游戏退出状态冷备份0.6.3自身DLL/配置，仅安装最终验证的0.6.4.0 DLL，安装文件与产物一致；配置字节未变，素材及其他MOD未写入。回退目录artifacts/rollback/0.6.3-before-persistent-bgm-1174850a87d8418c90fa0eb4766c2b3c。安装不代表实机验收，主无声问题仍待新日志。PR保持草稿、不合并主分支、不发布正式版本。
