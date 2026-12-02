# 订单临期提醒设计（已确认，待实测）

2026-12-01。用户已选订单临期提醒，并确认下列参数；本文件不代表实机验收。

## 本轮确认

- 频率：仅剩余5秒时提醒一次，不增加10秒档。
- 开关：并入既有“危险预警震动”，改名“危险／订单预警震动”，沿用Hazards.HapticsEnabled的当前值。

本队共享，只输出到明确绑定设备；高频通道0.35×80ms、静默80ms、0.35×80ms，共240ms，乘当前总强度。多订单预警间隔至少2秒，不排队补播、不加音效、不打断星级音乐。震动仍为候选，真实Hook及体感须另验。

## 静态可行性

当前游戏ClientOrderControllerBase.Update根据IClientRoundTimer.IsSuppressed、EnableOrderExpiration和TimeManager.GetDeltaTime控制RecipeFlowGUI.UpdateTimers。后者按原生widget剩余比例及m_timeLimit更新，所以可读取与HUD一致的剩余秒数，不另做一套计时器。

ClientTeamMonitor.Initialise提供明确TeamID及订单控制器；RecipeFlowGUI.m_widgets只含活动订单，RemoveElement将取消/完成项目移出，m_dyingWidgets单独存放。RecipeWidgetData.m_order为GUI本地递增身份，不用8位网络订单ID假定永不复用。

## 实施约束

- 只读原生更新/移除路径，限频采样；不修改倒计时、分数、网络或存档，不做全场景扫描。
- 每订单只提醒一次；同次采样多单跨阈值只选剩余最少者，其他消费而不补播。中途加入/暂停/菜单/禁用期间不补播旧提醒。
- 订单完成/取消/超时、关卡改变后取消对应待播/在播预警；未知映射、缺字段、不可靠时间静默，不按输入意图推断。
- 只增加本次选定的临期事件/试震，沿用现有总强度/总控/既定音乐规则，不借机添加拾取、切菜或多手柄功能。
- 先做核心跨阈值/去重/多单限频/移除/暂停测试，再做实际元数据/目标编译；新Hook和触感仍须另列实测。

## 0.6.5实现说明

追加OrderWarning事件，不改变既有枚举值。Neutral类别优先级25/冷却2000ms，沿用普通预算；不借用Negative/Emergency，故不会停止音乐，星级或危险占用马达时丢弃。手动预览绕过功能组但服从总控和协调器。

注册ClientTeamMonitor.Initialise提供的GUI/订单控制器/TeamID；RecipeFlowGUI.UpdateTimers后最多每200ms读取一次原生活动widget。RemoveElement前只读GetData取原数据，后确认数据已移出活动列表再撤销。三条Hook只针对已检查MVID，安装失败清理自身Hook。字段读取/回调异常仅停订单预警，保留其他输出。

订单身份采用GUI来源＋本地递增m_order，tracker再分配仅插件内部实体标识。Suspend使已排队标识失效，仍保留已消费状态；真正round/GUI替换重建基线，初次score epoch不抹掉有效注册。首遇已低于5秒不补播，timer回升不重置已提醒状态。

单次审查后收紧：只有显式注册的当前每队GUI可被tracker采样。新GUI取代该队仍存活的旧GUI时，旧注册及排队身份立即失效，另一队不受影响；无效团队/控制器替换也撤销已知同GUI旧绑定。进入禁止/计时抑制/无效时间时撤销旧身份；恢复后的第一条有效读数建立基线，再次在允许状态下真实跨5秒才可能提醒。这样不依赖每条暂停路径都额外调用全局Stop。
