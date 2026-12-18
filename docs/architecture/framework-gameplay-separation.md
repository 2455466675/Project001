# 框架服务与玩法分离设计

> 状态：设计已批准，迁移进行中；进度见 [migration-progress.md](./migration-progress.md)。  
> 范围：把框架级服务、游戏玩法、游戏表现层和启动装配分开，移除 `Game` 静态总入口。  
> 约束：不要求兼容现有存档格式、资源路径和框架 API；旧实现可以被替换或删除。现有玩法能力仍要实现并验证。

## 1. 结论

当前问题不是入口叫 `Game`，而是同一个静态对象同时拥有三件不该混在一起的事：

- 通用能力的生命周期和访问；
- 游戏阶段、开档和战斗流程；
- 玩法模块的创建与更新。

目标结构把三者分开：

- **FrameworkScope**：只拥有与具体游戏无关的服务，如资源、场景、原始存档存储、日志、时钟、设备输入和事件分发。
- **GameRuntime / GameplaySession**：拥有游戏规则和游戏流程。进入游戏才创建 GameplaySession，回到标题或退出游戏就释放它。
- **Presentation**：拥有界面、导航、镜头、音频提示及界面内的输入交互。它只调用游戏侧公开的用例，不持有玩法模块。
- **Host**：负责启动、装配和驱动上述对象。它是唯一知道所有具体实现的地方，但不拥有一条包含服务和玩法的“大更新表”。

不再有 `Game`、`GameSystemManager` 和 `GameplayManager` 这三个全局所有者。也不把 `Game` 换名成一个新的静态门面或服务定位器。

## 2. 现状和问题

### 2.1 当前启动与驱动链

```text
AOT GameInitiator
  -> HotUpdateManager（YooAsset 初始化/更新）
  -> GameEntryManager（反射查找热更入口）
  -> Game.Start
       -> 手工创建 Assets、Config、Message、Assembly、System、Gameplay
       -> 依次初始化
       -> 从资源包加载 GameRoot 预制体
  -> GameRoot.Update / FixedUpdate / LateUpdate
       -> Game.Update
            -> GameSystemManager.Update + GameplayManager.Update
```

关键位置：

- [`Game.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Basic/Game.cs#L5) 同时暴露 `Assets`、`Config`、`Message`、`GetSystem`、`GetModule`、`GameplayExit`，并用 `Start` 创建整个运行时。
- [`GameSystemManager.cs`](../../Client/Assets/Scripts/HotUpdate/Core/System/GameSystemManager.cs#L26) 和 [`GameplayManager.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Gameplay/GameplayManager.cs#L21) 都通过反射发现类型、用无参构造实例化、按 JSON 优先级排序。当前有 12 个 `[GameSystem]` 和 3 个 `[Gameplay]`，包括演示用的 `SampleModule`。
- [`GameAssemblyManager.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Basic/GameAssemblyManager.cs#L122) 扫描热更程序集中的特性，并从资源包读取 `GameSystemAttribute.json`、`GameplayAttribute.json` 里的优先级；缺失时优先级默认为 0，顺序依赖外部文件。
- [`GameplayManager.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Gameplay/GameplayManager.cs#L136) 在初始化玩法时直接找到框架的 `GameSaveSystem` 并注册可存档玩法。
- [`GameStateSystem.cs`](../../Client/Assets/Scripts/HotUpdate/Core/System/GameState/GameStateSystem.cs#L29) 把“登录—进入游戏”的流程放在 `Core/System` 中；它直接操作存档、场景、输入和转场。
- [`GameMessageDispatcher.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Basic/GameMessage/GameMessageDispatcher.cs#L54) 用类型扫描创建消息处理器；当前有 9 个 `[GameMessage]` 处理器类跨 Core、Logic、View 三层注册。
- [`UIControllerManager.cs`](../../Client/Assets/Scripts/HotUpdate/View/System/UI/UIControllerManager.cs#L22) 通过 `Game.GetTypes` 创建面板和导航控制器；控制器再通过 `Game` 访问存档、游戏阶段和玩法。
- [`NormalInputModule.cs`](../../Client/Assets/Scripts/HotUpdate/View/System/GameInput/NormalInputModule.cs#L11) 同时调用 `PartyModule`、`BattleModule` 和 `UISystem`；输入、玩法和界面没有被分开。

这导致四类问题：

1. **框架依赖游戏。** 通用服务层直接引用了游戏配置模型、存档内容、游戏阶段和玩法模块。
2. **玩法依赖框架的生命周期。** 玩法与框架服务共用同一个静态入口和更新链，存档系统还承担了玩法注册中心。
3. **表现层依赖具体玩法。** UI 和输入模块拿得到任意 `Game.GetModule`，可以直接改游戏状态。
4. **依赖关系靠约定和启动顺序。** 模块构造、初始化顺序和消息处理器顺序由特性和 JSON 决定；无法从构造函数看出依赖，也难单独测试。

## 3. 目标职责

### 3.1 FrameworkScope

只包含“换成另一个游戏仍然成立”的机制：

- 资源加载、引用与释放；
- 通用场景加载、卸载和场景句柄；
- 原始持久化读写（字节/文件），不是存档内容或存档流程；
- 日志、时间、取消和异步任务辅助；
- 输入设备接入及通用输入事件分发；
- 类型化事件的投递机制；
- 运行时宿主使用的通用调度、启动和停止机制。

FrameworkScope 不引用任何玩法、表现层或游戏数据程序集，也不引用生成的游戏配置类型。框架服务可以被游戏和表现层使用，但框架不知道谁在使用它。

### 3.2 GameRuntime 与 GameplaySession

**GameRuntime** 是游戏自己的运行时，存在于登录和游玩阶段，负责游戏流程和用例：

- 登录后的初始界面、开始新游戏、读档、回到标题、退出；
- 切换登录和游戏场景；
- 创建和销毁 GameplaySession；
- 保存和读取游戏内容（包括槽位、摘要和云端同步的业务规则）；
- 把外部意图转成游戏用例，再通知表现层切换界面。

**GameplaySession** 是一次具体游戏过程的拥有者：

- 队伍、角色、实体、战斗、战斗模拟、编队等游戏规则和状态；
- 本局创建的资源、事件订阅、输入订阅和对象；
- 会话内模块的初始化、更新、存档协调和逆序释放。

每局由 `GameplaySessionFactory` 创建 `GameplayContext`。其中的 `BattleTransitionFlow` 负责战斗场景切换、输入模式、状态通知和失败回滚。`GameRuntime` 在会话启动成功后绑定 `GameplayAccess`，停止前解绑。表现层可跨局持有它提供的只读接口和战斗命令接口。战斗命令与保存、返回标题共用互斥锁，排队后重新核对会话。

`GameRuntime` 不是另一个 `GameSystemManager`。它不扫描类型、不维护全局服务表；只编排有限且明确由它负责的游戏流程。玩法会话可以由它直接创建，也可以由它提供的工厂创建，但只能以明确的框架抽象作为依赖。

### 3.3 Presentation

表现层拥有：

- 面板、导航、控件、绑定、屏幕生命周期；
- 镜头表现、音频播放和游戏音频提示；
- 界面内的输入处理、动画和转场表现。

表现层从 `Game.Contracts` 取得“开始游戏、保存、进入战斗”等用例接口，并从契约取得只读结果或事件；它不取得 `BattleModule`、`PartyModule` 这类实现，也不修改游戏阶段。表现层可以调用用例来响应界面操作，但 Normal/Combat 这类全局输入模式以及把游戏动作路由到哪个流程，属于游戏运行时。游戏若要改变画面，通过 `Game.Contracts` 中由表现层实现的界面端口发出请求，或由游戏流程返回结果让表现层决定如何展示。玩法代码不引用任何控制器、窗口或 UI 枚举。

### 3.4 Host

Host 是装配根，不是业务层：

- AOT 启动、热更资源/程序集加载、启动失败提示；
- 创建 FrameworkScope、GameRuntime、Presentation 和它们的依赖；
- 按明确顺序调用各运行时的启动、更新、停止接口；
- 在退出时先停止游戏和表现层，再停止框架。

Host 可以引用全部实现程序集。除 Host 和仅负责装载热更入口的 AOT 引导边界外，不允许任何对象通过反射或全局容器解析依赖。

## 4. 服务、玩法、表现的判定规则

分类以“谁拥有它、它知道哪些概念”为准，不以当前文件夹或 `[GameSystem]` 特性为准。

- 一个机制如果不需要当前游戏会话、不知道玩家/战斗/存档槽位，也不依赖生成的游戏配置，归 Framework。
- 只要它持有本局游戏状态、游戏规则、游戏数据、玩法模块，或决定何时开档/进战斗，归 Game。
- 只负责显示、界面内交互、镜头和声音的，归 Presentation；决定全局输入模式和游戏动作路由的，归 Game。
- 生成配置、存档内容格式、UI 定义和游戏输入动作定义都属于游戏侧数据，不属于框架。
- 纯函数工具可以独立成无状态工具库；不得成为持有服务实例的全局入口。

据此拆分现有被标为 `[GameSystem]` 的对象，而不是整体搬走：

| 当前类型 | 目标归属 | 处理 |
| --- | --- | --- |
| `GameInputSystem` | Framework 输入服务 + Game 输入路由 | 框架只管设备/Action 接入与分发；具体 Action 定义、模式切换和输入处理器移入游戏侧 |
| `GameSceneSystem` | Framework 场景服务 + Game 场景流程 | 框架提供场景加载/卸载；加载哪个场景、何时切换由游戏流程决定 |
| `GameSaveSystem` | Framework 原始存储 + Game 存档功能 | 框架只保存/读取字节或文件；槽位、摘要、可存档对象登记和存读流程归游戏，删除 `RegisterSavableGameplay` |
| `GameStateSystem` | GameRuntime 流程 | 登录、进入游戏、读档、切场景等流程移出框架，并改为显式用例/流程对象 |
| `GameTransitionManager` | Game 的表现/流程协作 | 转场是游戏视觉流程，依赖游戏配置和界面；不再作为框架服务 |
| `CloudSaveSystem` | GameRuntime 存档功能 | 云同步、清单和冲突规则是游戏存档业务；底层原始存储和字节传输能力才属于框架 |
| `GameEntityFactory` | GameplaySession | 实体和 ECS 生命周期属于本局游戏 |
| `GameActorManager` | GameplaySession | 角色加载和释放属于本局游戏 |
| `GameSaveSummary` | GameRuntime 存档用例/查询 | 标题界面读档摘要属于游戏流程，不是框架系统 |
| `GameCameraController` | Presentation | 镜头是表现，不属于框架服务 |
| `UISystem` | Presentation 基础设施 | 界面和导航归游戏侧表现层；不再由框架服务管理器创建 |
| `AudioSystem` | Presentation | 音频播放和游戏音频提示归表现层；可以被根或会话拥有 |
| `PartyModule` | GameplaySession | 队伍状态和组件属于本局游戏 |
| `BattleModule` | GameplaySession | 战斗及战斗内资源属于本局游戏 |
| `SampleModule` | 删除 | 演示和回归材料不作为运行时玩法保留，需要的话移到测试/示例 |

说明：

- 玩家存档格式不做迁移，旧 `GameSaveSystem` 不要求原样保留；在游戏侧重新实现存档用例和内容模型，框架只留可复用的存储能力。
- 游戏配置的生成代码和类型化查询归游戏数据侧。当前 [`GameConfigManager.cs`](../../Client/Assets/Scripts/HotUpdate/Core/Basic/GameConfigManager.cs#L4) 直接使用 `Config` 类型，目标不再由框架持有它；框架只通过资源服务提供字节/文本读取。
- 输入动作定义（移动、确认、取消、GM 等）以及 Normal/Combat 输入处理器属于游戏侧。`Framework` 不引用 `BattleModule`、`PartyModule` 或 UI 定义。

### 4.1 其余支撑模块的归属

位于 `Core` 不等于属于框架。当前直接依赖 `Game` 或游戏概念的基础代码按下面归位：

| 当前模块或目录 | 目标归属 | 说明 |
| --- | --- | --- |
| `Game.cs`、`GameSystemManager`、`GameplayManager` | 删除 | 分别由 Host、FrameworkScope 的服务生命周期和 GameRuntime 的会话生命周期取代，不保留同名全局封装 |
| `Core/Basic/GameAssets` 中的资源管理器、`AssetEntry`、`IAssetProvider`、`YooAssetProvider` | Framework 资源服务 | 资源引用和释放是通用能力；`SpritePathProxy` 和 `SpritePathData` 这类游戏资源命名映射移到游戏侧 |
| `Core/Basic/GameConfigManager.cs`、`Scripts/Config/Generate` | 游戏数据/GameRuntime | 配置解析、解密、游戏配置模型和查询属于游戏；框架资源服务只负责读取字节/文本 |
| `Core/Basic/GameAssemblyManager.cs`、AOT 的 `GameInitiator`、`HotUpdateManager`、`GameEntryManager`、YooAsset 初始化节点 | Boot/Host | 保留资源更新、DLL 装载和启动失败处理；删除游戏类型扫描和优先级读取，装载清单由构建配置产生 |
| `GameMessageDispatcher` 及通用事件接口 | Framework 事件机制 | 只保留投递和订阅；删除 `Game.GetTypes<GameMessageAttribute>` 的自动发现和优先级排序 |
| `Core`、`Logic`、`View` 下的 `[GameMessage]` 处理器和消息类型 | 游戏流程/表现层的显式处理器 + `Game.Contracts` | 处理器由拥有对象显式订阅，不再作为独立类型被扫描创建；UI 指令改为用例或界面端口 |
| `Core/Basic/GameRoot`、`GameNode` 和资源包里的全局根预制体 | 删除全局根；节点按用途迁移 | `GameRoot` 的静态节点访问和驱动更新的职责交给 Host；`ActorNode` 随玩法会话，`UINode`/`CameraNode`/`AudioNode` 随表现层 |
| `GameCommandBase`、`GameInputCommand`、`NavigateCommand`、`PanelCommand` 等 | Presentation | 它们是界面导航/输入栈的实现，当前主要被 UI 导航使用，不属于框架底层 |
| `Core/System/GameInput` 的动作包装、Action 定义和模式路由；`View/System/GameInput` 的 Normal/Combat 模块 | GameRuntime（动作定义和对外契约可在 `Game.Contracts`） | 框架只接入设备和分发通用输入事件；切战斗、开存档列表等输入结果由游戏流程决定 |
| `Core/System/GameSave` 的槽位、摘要、序列化和可存档对象；`Logic/System/SaveSummary`、`CloudSave` | GameRuntime、GameplaySession | 存档业务归游戏；只有原始文件/字节存取可下沉为框架持久化适配 |
| `Core/System/CloudSave` 的清单、元数据和后端编排 | GameRuntime | 云存档策略属于游戏；框架不定义存档清单或冲突规则 |
| `View/System/UI`、`View/System/Audio`、`View/System/Action`、`Logic/System/GameCamera` | Presentation | 界面控制、导航、镜头和音频属于表现层基础设施及内容；控制器由显式工厂创建。`_Sample` 下的示例界面随示例模块删除或移到测试/示例 |
| `Utility/GameDefine` | 按类型归位到游戏契约、玩法或表现层 | 伤害/元素/属性属于玩法；面板/导航/转场定义属于表现或游戏流程；不得继续作为 Core 的共享游戏枚举 |
| `MDebug`、纯数学/颜色/文件工具 | Framework 日志/工具或独立无状态工具 | 纯函数可以保留；若封装全局服务状态则不可保留 |
| `Plugins` 中的 MVC、Navigation、ECS、FSM、Easy Save、YooAsset 等实现库 | 各自被使用的层 | MVC/Navigation 归表现层依赖，ECS/FSM 作为游戏内部实现库，持久化和资源库只作为适配器依赖；它们不决定服务如何被发现或全局访问 |
| 现有编辑器工具、优先级 JSON、特性注册表 | 删除或随游戏迁移 | `GameSystemAttribute.json`、`GameplayAttribute.json`、`ClassPriorityData` 及优先级编辑窗口随运行时发现机制删除；保留的编辑器工具不得参与运行时装配 |

## 5. 对象所有权和访问方式

### 5.1 对象图

```text
Boot / Host
├─ FrameworkScope
│   └─ 资源、场景、原始存储、日志、时钟、输入设备、事件分发等框架服务
├─ GameRuntime
│   ├─ 游戏流程与用例
│   └─ GameplaySession（仅游玩期间存在）
│       ├─ 玩法规则和模块
│       └─ 会话资源、订阅、本局对象
└─ Presentation
    ├─ 界面与导航
    ├─ 镜头
    └─ 音频/转场等表现
```

- FrameworkScope 不拥有 GameRuntime 或 Presentation，也不能列举或更新它们。
- GameRuntime 拥有当前 GameplaySession；Presentation 不拥有游戏会话。
- Host 分别持有三者的接口并调用其生命周期/更新接口。更新顺序在 Host 中显式定义，不经过共享的服务表。
- 启动/装载失败时，Host 按初始化逆序清理已启动部分，并把失败交给宿主级错误界面；不允许留下半初始化的全局对象。

### 5.2 依赖如何到达使用者

不使用服务定位器，也不在业务代码中使用通用 DI 容器解析服务；目标结构采用构造注入和显式工厂。这样依赖可以从构造函数读出来，测试时可以直接替换。

- 普通对象通过构造函数接收具体的接口依赖。
- Unity 预制体上的控制器、视图和组件由各自层的工厂创建，在激活前调用显式初始化方法传入依赖；不在 `Awake` 中查全局对象。
- UI 控制器不再靠特性扫描创建。表现层维护显式的控制器表/工厂，把用例接口和表现能力传入。
- 事件处理器不再由消息分发器扫描特性创建。需要接收事件的对象自行向注入的事件机制订阅，并在所属作用域释放时取消订阅。
- 纯静态、无状态、无服务依赖的工具函数可以保留；任何持有运行时对象能力的静态入口都不允许存在。

### 5.3 事件与流程

事件用于通知“已经发生的变化”，例如“战斗结束”“存档摘要更新”；它不能作为取得服务的途径，也不能代替需要返回结果的流程调用。需要结果的操作用用例接口或明确的游戏流程对象完成。跨层契约放在 `Game.Contracts`，具体事件订阅由拥有生命周期的对象管理。

## 6. 程序集和依赖方向

目标程序集和职责如下（名称是设计目标，旧程序集在迁移完成时删除或替换）：

| 程序集 | 职责 | 允许依赖 |
| --- | --- | --- |
| `Framework.Abstractions` | 框架服务的接口、句柄、生命周期/取消/时钟等通用契约 | 仅引擎和基础库 |
| `Framework.Runtime` | 框架服务实现、服务运行时和通用机制；不含游戏概念 | `Framework.Abstractions`、引擎和基础库 |
| `Game.Contracts` | 表现层可调用的游戏用例、表现层端口、只读模型和事件 | 不依赖任何实现程序集 |
| `Game.Gameplay` | GameRuntime、游戏流程/用例实现、GameplaySession、玩法、游戏存档业务和游戏输入路由 | `Framework.Abstractions`、`Game.Contracts`、游戏数据 |
| `Game.Presentation` | 界面/导航、相机、音频、显示和界面输入 | `Framework.Abstractions`、`Game.Contracts`、MVC/UI 库 |
| `Game.Host` | 组合根、热更入口、以上对象的创建和驱动 | 上述全部 |

规则：

- `Framework.Runtime`、`Framework.Abstractions` 不得引用任何 `Game.*` 或生成的游戏配置程序集。
- `Game.Gameplay` 与 `Game.Presentation` 互不引用；两者都只通过 `Game.Contracts` 交换能力。表现层实现契约中定义的界面端口，游戏侧不反向引用控制器或视图。
- `Game.Contracts` 暴露给表现层的是用例和只读模型，不暴露玩法模块、领域实体内部结构或 ECS 组件。
- 不新增名为 Application 的全局服务容器。游戏流程和用例属于游戏侧，由 GameRuntime 持有；只把它们的对外**接口**放进契约。
- 只允许 `Game.Host` 直接创建具体实现并完成接线。AOT 启动边界通过一个稳定的启动接口获得 Host 对象，不再让 AOT 在未知类型上做类型发现。
- 生成的游戏配置放在游戏数据程序集中，供游戏侧使用；如果表现层需要显示配置内容，只能通过契约中的只读模型，不直接依赖配置容器。

## 7. 生命周期、更新和典型流程

### 7.1 启动、会话与退出

1. AOT 侧完成资源更新和热更程序集加载，通过稳定接口创建 Hot Host。
2. Host 创建 FrameworkScope，完成框架服务的启动。
3. Host 创建 Presentation，完成界面壳启动。
4. Host 创建 GameRuntime，开始登录/标题流程。
5. 玩家开始新游戏或读档时，GameRuntime 创建 GameplaySession；会话获取启动所需的框架抽象，并自行初始化玩法和资源。
6. 回到标题或退出当前游戏时，GameRuntime 释放 GameplaySession。框架服务、Presentation 和游戏流程仍然存在，可以开始另一局。
7. 退出应用时按“会话 → 游戏流程 → 表现层 → 框架服务”的顺序停止和释放。

FrameworkScope 的更新只覆盖它拥有的服务；GameplaySession 的更新由游戏运行时调用；表现层的更新由 Host 显式调用。`Update`、`FixedUpdate`、`LateUpdate` 不经过一个混合所有对象的全局列表。

### 7.2 三个边界示例

**存档**

- 表现层调用 `Game.Contracts` 中的保存用例，并只展示其结果/摘要。
- GameRuntime 从当前 GameplaySession 取得要保存的数据，组合存档版本、槽位等内容；存档内容模型和序列化格式属于游戏。
- 需要写入磁盘时调用 Framework 的原始存储接口。框架不知道槽位、存档摘要或玩法模块。
- 读档由 GameRuntime 建立 GameplaySession，再恢复数据；不存在框架自动注册可存档玩法的步骤。

**配置**

- 资源服务负责读取加密或未加密的字节/文件；游戏数据层负责解析、解密、校验和类型化查询。
- 游戏配置的生成容器和字段不进入 `Framework.*`。
- 游戏侧通过注入的配置查询获得所需数据，表现层只能得到契约规定的只读模型。

**进入战斗**

- 表现层把输入/界面点击转换为 `Game.Contracts` 中的“进入战斗”用例调用，不直接访问 `BattleModule`。
- GameRuntime 安排表现层转场，在 GameplaySession 内启动战斗；战斗代码只依赖框架抽象和游戏内部契约。
- 战斗结束由事件和用例结果通知表现层，表现层自行更新界面；玩法代码不引用窗口或导航系统。

## 8. 迁移步骤

迁移以最终删除旧结构为目标。允许尚未迁移的旧代码与迁移后的代码暂时同处一个分支，但新代码不能调用旧 `Game`，也不新增依赖 `Game.GetSystem/GetModule` 的代码。最终不保留旧入口的兼容层。

1. **划出框架抽象和运行时。** 建立 `Framework.Abstractions`/`Framework.Runtime`，把资源、日志、时钟、通用场景、原始存储、设备输入、事件机制等变为实例服务。框架内部去掉对 `Game.Assets/Config/Message` 的访问，改为构造注入；去掉生成配置、存档业务、游戏阶段和玩法类型。此时用假实现测试框架服务的启动、更新和释放。
2. **建立游戏运行时和会话。** 建立 `Game.Contracts`、`Game.Gameplay`。把游戏阶段/转场流程和全局输入路由（包括 Normal/Combat 模式和动作定义）搬入 GameRuntime；把队伍、战斗、角色、实体等搬入 GameplaySession；存档和配置业务在游戏侧重建。会话自管初始化和释放，玩法只从构造函数拿到框架抽象。
3. **替换表现层的入口。** 控制器由显式工厂创建并注入用例，删除基于特性的控制器扫描；界面内的输入只调用用例处理界面交互，不再直接操作玩法模块或切换全局输入模式；界面通过只读模型/事件观察。表现层不再引用 Logic 程序集。
4. **接入新 Host 并切断旧驱动。** 新 Host 创建并启动 Framework、Presentation、Game；AOT 只保留更新和热更装载，通过稳定接口驱动 Host。移除资源包预制体驱动的全局更新和静态节点访问。
5. **删除旧结构。** 删除 `Game`、`GameSystemManager`、`GameplayManager`、`GameRoot`/`GameNode` 的框架职责、服务/玩法发现特性、游戏输入模块发现特性、消息处理器扫描和优先级 JSON/编辑器；删除 `SampleModule` 和不再有拥有者的消息处理器。AOT 的资源更新和程序集装载保留，但热更程序集清单由构建约定/配置产生，不再顺带扫描游戏类型。
6. **完成验收。** 编译并跑架构测试，检查框架程序集不依赖 Game、表现层不依赖 Gameplay 实现、源码中不再通过旧静态入口获取服务；用真实 Player 构建验证 HybridCLR 下的程序集装载和启动路径。

中间阶段不要求游戏功能已经可发布。每个阶段以依赖方向正确、相关测试通过和没有新增旧入口访问为门槛；在切换 Host 和删除旧入口之前，旧代码只作为尚未迁移部分的来源。

## 9. 验证与风险

### 验证要点

- 框架程序集单独编译通过，且引用列表中没有 `Game.*` 和生成的游戏配置；用假服务测试启动/停止/失败清理。
- 游戏流程用假的框架接口和假会话测试开档、退出、读档、存读失败。
- 架构测试检查程序集依赖方向，并检查目标范围内不存在 `Game.GetSystem/GetModule`、全局类型发现和优先级查找。
- 表现层通过契约测试不依赖具体玩法；控制器工厂能完整注册全部真实界面。
- 进行一次真实 Player 构建，覆盖启动、登录、新档/读档、进入和退出战斗、回标题和退出；不能只依赖编辑器编译。
- 即使不兼容旧存档和旧资源，也先记录现有主要行为的验收清单，逐项确认迁移后保留或有意改变。

### 主要风险

- **分层变成新的全局框架。** 防止方式：FrameworkScope 不引用 Game，Host 是唯一装配处，业务不获得全局解析器。
- **旧静态入口在迁移中重新扩散。** 防止方式：新代码禁止依赖 `Game.GetSystem/GetModule`，完成时把旧入口和发现机制列入明示删除清单，并用源码检查收尾。
- **UI 仍直接拿玩法。** 防止方式：表现层程序集不引用玩法实现，只通过 `Game.Contracts`；`BattleModule` 一类类型不进入表现层接口。
- **框架再次知道游戏数据。** 防止方式：生成配置、存档格式、输入动作和游戏枚举不进入 Framework；框架只提供与这些内容无关的机制。
- **HybridCLR/IL2CPP 的装载差异。** 防止方式：减少运行时类型发现但保留稳定的 AOT/热更边界，使用 Player 构建验证；程序集数量和加载顺序调整纳入构建配置检查。
- **为了隔离引入过多抽象。** 防止方式：只对跨框架/游戏/表现的边界建立接口，游戏内部仍可直接使用具体类型；不引入全局容器，不把每个函数都抽象成服务。

设计阶段的交付只有这份设计，不修改源代码、资源和构建配置；实施进展单独记录在 [migration-progress.md](./migration-progress.md)。
