# 历史记录：Project001 玩法迁移

> 本文描述的是接入通用框架前的玩法迁移快照，Party、Battle、UI 和对应程序集现已从 Client 活跃工程移除并归档。下文程序集、玩法、测试和 Player 构建数据不代表当前工程状态；旧服务入口已由 `FrameworkScope` 取代并从当前框架移除。当前空框架启动流程、接入方式与验证状态见[启动与接入说明](./framework-startup-guide.md)和[架构文档](./universal-game-framework.md#project001-接入记录)。

最终状态：框架服务、玩法/会话、表现层和 Host 已完成分离，生产入口切到 `Game.Host`。旧的静态 `Game`、`GameSystemManager`、`GameplayManager`、特性发现和优先级、消息链、旧 `GF_HotUpdate_*` 程序集及旧 UI/输入/相机/音频/存档实现已删除；对应能力已在新分层中重建。

Unity 编译通过，EditMode 测试 59/59 通过。真实 Windows Player 构建成功，并验证了 AOT 元数据、7 个热更程序集装载和新 Host 启动到登录界面。按用户要求，未继续通过游戏包验证完整玩法流程；完整流程由编辑器内的 Host 冒烟覆盖。

## 程序集与启动

| 程序集 | 状态 | 说明 |
| --- | --- | --- |
| `Framework.Abstractions` | 热更 | 框架服务接口、生命周期、资源和输入等窄契约 |
| `Framework.Runtime` | 热更 | 服务运行时、资源/场景/存储/输入/事件实现 |
| `Game.Boot` | AOT | 稳定的 `IHotGameHost` 启动接口 |
| `GameConfig` | 热更 | 生成的游戏配置 |
| `Game.Contracts` | 热更 | 流程用例、只读模型、UI/表现端口 |
| `Game.Gameplay` | 热更 | GameRuntime、会话、玩法、存档业务、输入路由 |
| `Game.Presentation` | 热更 | UI、输入栈、相机、音频、角色表现、表现编排 |
| `Game.Host` | 热更 | 唯一组合根，实现 `IHotGameHost` |

AOT 启动链现在是：

1. `GameInitiator` 启动 `HotUpdateManager` 初始化/更新 YooAsset 资源包。
2. `GameEntryManager` 读取构建生成的 `Assets/Bundles/Common/HotUpdateManifest.json`。
3. 按清单装载 AOT 补充元数据，再按依赖顺序装载热更程序集。
4. 找到清单指定的 Host 入口，要求其实现 `GameFramework.Boot.IHotGameHost`，通过接口启动。
5. `GameHostEntry` 创建 `GameHostRunner`，由后者显式装配并驱动全部对象。

热更程序集清单和加载顺序由 `HotUpdateManifestBuilder` 从 HybridCLR 设置生成，不再在运行时扫描游戏类型。

## 已完成

### 框架

- `FrameworkRuntime` 显式注册服务，按顺序启动/更新、逆序停止/释放，启动失败回滚。
- 资源服务、场景服务、输入服务、本地字节存储、日志、时钟和类型化事件总线都通过构造注入。
- 框架程序集不引用 `Game.*`、`GameConfig` 或旧 `GF_*` 程序集。

### 游戏运行时与会话

- `GameRuntime` 拥有登录/进入/读档/保存/回标题流程和当前 `GameplaySession` 生命周期。
- `GameplaySession` 拥有显式模块列表；工厂装配实体工厂、PartyModule、BattleModule 和 BattleTransitionFlow。GameplaySnapshotCodec 负责快照编解码。
- 单局的 BattleTransitionFlow 负责战斗切换。GameplayAccess 为表现层提供当前局的队伍、战斗查询和战斗命令，命令与存档、退出共用同一个互斥锁。
- 存档通过游戏侧版本化 `GameSaveDocument` 和框架原始存储读写；槽位和摘要查询通过 `IGameSaveQueries` 暴露给表现层。
- `GameInputRouter` 集中管理动作定义、Normal/Combat 模式和输入处理栈。
- Party、Actor/Motor/Member、战斗阵型、战斗单位、战斗上下文和战斗模拟全部迁入 `Game.Gameplay`，不访问旧静态入口。
- 主场景/登录场景/叠加战斗场景由 `GameSceneService` 按游戏流程加载。

### 表现层

- 独立的 `GameFramework.Presentation.UI`：`UISystem`、`UIControllerManager`、`UIEntityManager`、面板/列表实体、导航命令栈，以及显式构造的登录/存档/战斗阵型控制器。
- `PresentationOrchestrator` 订阅流程和战斗事件，显式显示/关闭界面、维护界面输入处理栈。
- `CameraController` 订阅流程与战斗状态，在 Host 的 `LateUpdate` 中驱动跟随/受控模式。
- `AudioSystem` 迁入 `GameFramework.Presentation.Audio`，由 Host 创建、更新和释放，资源访问全部通过框架服务。
- Actor、ActorNode、Puppet、UINode、CameraNode、AudioNode、UI 视图控件、转场控件、ActionView/SkillView 和 UI 扩展控件保留 GUID 迁入 Presentation。
- `GameRoot` 只作为 Host 持有的节点容器，旧的静态 `GetNode`、全局驱动和 `LegacyGameTicker` 过渡代码已删除。

### Host 与构建

- `GameHostRunner` 创建并连接 FrameworkRuntime、资源/场景/输入/存储、配置、精灵目录、存档仓库、角色工厂、会话工厂、GameRuntime、Presentation、相机、音频和 UI。
- 更新顺序固定为框架服务、输入路由、游戏运行时、表现层；退出时先停游戏运行时会话和表现层，再停框架服务。
- Host 负责热更入口失败后的清理，AOT 入口记录启动异常。
- HybridCLR 热更程序集设置为 7 个项目程序集；AOT 补充元数据清单包含 ECS、FSM、MVC、UniTask、InputSystem、YooAsset、System 等实际被热更代码调用的 AOT 程序集。
- `BuildWindow` 在构建热更 DLL 和资源包时自动生成启动清单，并修复了清除构建缓存参数未传给 YooAsset 的问题。
- `Game.Boot` 为 AOT 稳定接口，热更 Host 通过 `IHotGameHost` 被启动，AOT 侧不再进行游戏类型发现。

### 删除的旧结构

- 删除静态 `Game`、`GameSystemManager`、`GameplayManager`、`GameAssemblyManager`，以及 `GF_HotUpdate_Core/Logic/View/Utility`。
- 删除 `[GameSystem]`/`[Gameplay]`/`[GameMessage]`/输入模块等类型发现、优先级 JSON 和编辑器窗口。
- 删除旧消息分发器及处理器链路、旧 GameState/GameTransition 协调器、旧 UI/导航/输入/相机/音频/存档/云存档/保存摘要实现；动作视图、转场配置和界面资产保留并迁入 Presentation，但旧的消息/全局驱动协调链路已移除。
- 删除旧 `GameRoot`/`GameNode` 的静态节点访问和全局更新驱动。
- 删除 `LegacyGameTicker`、旧组件提供者适配和 `SampleModule` 等迁移期过渡代码。

## 验证

### 编译与测试

- Unity 0 个编译错误。
- EditMode 最终结果：Framework 18 项 + Game 41 项，共 **59/59 通过**。

### 编辑器内 Host 验证

- 从 `Init` 场景进入 Play，AOT 启动链调用 `GameFramework.Host.GameHostEntry`，加载 `BasicScene`，新 UI 显示 `LoginPanel`。
- 修复了运行时发现的 `LocalFileStorage` 根目录正斜杠问题（Unity `persistentDataPath` 在 Windows 上可能含正斜杠），并补充了回归测试。
- 编辑器内真实 Host 冒烟通过：新游戏 → 保存槽 0 → 进入战斗 → 退出战斗 → 保存槽 1 → 回标题 → 读取槽 0 → 回标题，输出 `[Smoke] PASSED`。
- 已知既有数据问题：战斗默认敌人使用 ActorId 1，但配置中没有对应角色预制体，日志会记录缺少角色预制体；旧实现同样按此逻辑加载，战斗流程仍可完成。

### Player 验证

- 已完成 Windows x64 Player 构建（`Client/Builds/Project 001_StandaloneWindows64_1.0.0`），构建大小约 1.41 GB。
- 为使 HybridCLR 构建链可用，使用了项目本地的 HybridCLR 8.6.0 安装（`Client/HybridCLRData`）。
- Player 日志验证了：
  - `LoadMetadataForAOTAssembly` 对 System、System.Core、mscorlib、UniTask、InputSystem、CoreModule、JSONSerialize、YooAsset、ECS、FSM、MVC 全部返回 OK；
  - 7 个热更程序集按 `Framework.* → Game.Contracts → GameConfig → Game.Gameplay → Game.Presentation → Game.Host` 顺序加载；
  - `Starting hot host: GameFramework.Host.GameHostEntry`；
  - 登录界面资源加载；
  - 首轮 Player 启动中暴露的 `MVC.ObservableModel.SetValue<int>` AOT 泛型缺失，已通过补齐 AOT 元数据修复，修复后重启未再出现异常。
- 首个真实 Player 在登录界面被输入事件关闭（日志显示进入正常 Host 关闭流程）。按用户“不用构建游戏包测试”的要求，未再继续运行游戏包内完整流程；新档/读档/战斗/回标题的完整链路由编辑器内 Host 冒烟验证。

## 已知差异与后续

- 旧转场管理器已删除；新流程使用 UIMask 处理场景/进入游戏过渡，`GameTransitionConfig` 和旧转场面板资产保留但未接入新的逐帧转场序列。
- 音频系统已迁入表现层并由 Host 驱动，但当前没有业务调用点播放 BGM/SFX（旧入口中的相关调用本来也处于注释/未使用状态）。
- ActionView/SkillView 与 `TestSkill1001` 资产已迁入表现层；新的 `BattleViewCommand` 尚未接入其播放消费者。
- 云存档和旧保存摘要未迁移；新槽位摘要只包含槽位、存在性和保存时间，`Level`/`Money` 暂为 0。
- 战斗默认敌人 ActorId 1 没有角色配置，属于迁移前已有的内容缺口。
- `GameRoot` 预制体仍作为 Host 持有的节点容器存在，但不再具有全局静态访问或更新职责；如果继续严格遵守“删除全局根”，可以下一步把节点改为由 Host 直接创建或拆分到各自所有者。
