# 通用独立 PC 游戏框架设计与实施记录

## 目标

建立一套在多个独立游戏项目间复用的 Unity 6 底层框架。它负责跨项目稳定、重复出现的技术能力，并让项目玩法以独立程序集和组合根接入。游戏玩法、角色系统、关卡、战斗、经济、剧情及项目专属 UI 不属于框架。

当前实现采用模块化 UPM 包，保持可选依赖隔离。Minimal 项目不需要安装场景、音频、输入、YooAsset 或 HybridCLR。Unity 对象生命周期和引擎 API 留在 Unity 适配层，纯 C# 的核心能力不依赖具体游戏项目。

## 设计原则

1. 依赖方向清晰。底层抽象不引用游戏程序集，核心包不依赖 Unity 或第三方内容加载实现。
2. 组合显式。服务在组合根创建并按顺序注册，不用全局静态服务定位器或运行时程序集扫描。
3. 生命周期可追踪。对象、事件订阅、定时任务和异步工作归属于明确作用域，并在关闭时按逆序清理。
4. 默认采用本地能力。资源、场景和存储接口具有本地默认实现，项目可替换成自己的包体、云端或平台实现。
5. 可选能力独立安装。场景、音频、输入、PC 通用功能、YooAsset 和 HybridCLR 分包交付。
6. 以小型可运行样例验证组合方式，样例不内置任何游戏玩法。

## 分层结构

    项目层
      游戏模式、关卡和玩法服务、项目 UI、项目资源、项目配置
      依赖框架接口，并在项目组合根注册实现

    通用功能层
      输入路由、设置、配置、本地化、窗口栈
      依赖运行时和 Unity 抽象

    Unity 宿主层
      Bootstrap、Runner、Unity 时钟和日志、资源适配器
      实现 Unity 对象边界上的抽象

    运行时层
      服务生命周期、作用域、异步调度、本地文件存储
      依赖核心契约和 UniTask

    核心层
      事件总线、时钟、日志接口、状态机、确定性随机流、对象池和通用原语
      不依赖 Unity 或游戏程序集

第三方适配层与可选包并列，依赖其目标 SDK 和框架抽象，不反向侵入核心层。可选能力包括独立的 Scene 和 Audio 包，第三方适配器包括 YooAsset 与 HybridCLR。

## 包职责与依赖

| 包 | 主要职责 | 依赖方向 |
| --- | --- | --- |
| com.studio.framework.core | 通用原语、事件、时钟、状态机、对象池和随机流 | 无框架包依赖 |
| com.studio.framework.runtime | 服务生命周期、作用域、调度、存储、内容与代码加载契约 | core、UniTask |
| com.studio.framework.unity | Unity 启动宿主、项目入口、资源接口与本地资源实现、日志、平台数据目录和 AOT 代码加载器 | core、runtime |
| com.studio.framework.scene | 场景加载/卸载契约、资源包与本地场景实现、项目场景模块 | unity |
| com.studio.framework.audio | 音频播放契约、双轨音乐与音效实现、项目音频模块 | runtime、Unity Audio |
| com.studio.framework.input | Input System 动作路由、上下文和重绑定 | core 及 Unity Input System |
| com.studio.framework.features | 设置、内容配置、本地化和窗口 | unity、scene、audio、input、UGUI |
| com.studio.framework.editor | 示例生成、项目检查、诊断和 Windows 构建菜单 | Unity Editor、unity |
| com.studio.framework.yooasset | YooAsset 内容包与资源提供实现 | unity、YooAsset |
| com.studio.framework.hybridclr | 热更代码清单与 HybridCLR 代码加载服务 | HybridCLR |
| com.studio.framework.extended | 组合 PC 样例、YooAsset 与 HybridCLR | features、yooasset、hybridclr |

依赖图只允许从较高层指向它依赖的较低层或第三方适配包。core、runtime 抽象和运行时不应引用游戏玩法程序集。项目层可依赖框架包，框架包不能依赖项目层。

## 通用能力清单

### 核心与服务运行时

- 强类型事件订阅和显式取消。
- 实时时钟、游戏时钟、UI 时钟和固定步进时钟，支持暂停与时间倍率。
- 服务启动、停止和释放流程，启动失败时按逆序回收。
- 作用域和子作用域，支持同步资源跟踪、异步清理和取消令牌。
- 延迟、下一帧和重复任务，提供取消句柄和异常记录。
- 状态机、对象池、环形缓冲区、范围函数和可复现随机流。

### 平台与文件存储

- 相对根目录的字节存储，不允许路径跳出数据目录；提供按键读写、删除、存在性检查和目录文件枚举。
- 临时文件写入后原子替换，避免进程中断留下半写文件。
- 框架不提供存档槽、存档格式、版本校验、备份恢复或迁移；这些属于项目级存档服务。
- 序列化接口由项目或宿主提供，避免把特定序列化策略塞入核心。

### Unity 资源与场景

- `IAssetService` 是唯一资源服务契约：资源通过 `IAssetHandle<T>` 租约加载和释放，场景通过 `ISceneHandle` 加载和卸载。
- `IAssetSource` 是实现资源后端的窄契约；Resources 本地来源和 YooAsset 来源各自实现资源与场景的后端加载，请求共享、租约计数和生命周期由 `AssetService` 统一管理。
- 同地址和类型的并发请求共享底层加载任务，加载端取消仅退出当前等待者。
- 场景能力独立在 Scene 包，提供 `FrameworkSceneService`、`LocalScenes`、`FrameworkSceneModule` 和 `LocalSceneModule`；`FrameworkSceneModule` 依赖 `IAssetService` 且要求资源来源实现场景加载，`LocalSceneModule` 不依赖资源服务。本地 Resources 来源不提供场景加载。
- 资源只通过租约释放；旧的同步加载、按地址实例化、Sprite 加载和清理未使用资产入口已移除，预制体通过 `IAssetHandle<GameObject>` 加载后由项目或预制体池实例化。
- 预制体池、运行时启动配置、Runner、统一日志及时钟接入。
- 资源来源接口允许项目替换为 Addressables、YooAsset 或自建系统。

### 音频

- `IFrameworkAudio` 提供主音量、一次性音效和循环音乐切换；调用方加载并持有 AudioClip，服务不解释资源地址。
- `FrameworkAudioService` 创建并拥有音频根节点和固定数量的音源；音效通道占满时返回 false，不排队等待；双音乐源使用未缩放帧时间淡入淡出。
- `FrameworkAudioModule` 不依赖其他框架服务，可按项目登记到组合作用域并配置音效通道数；场景需要提供 AudioListener。

### 内容与代码加载

- 内容服务契约提供独立的内容准备阶段 `IFrameworkContentService.PrepareAsync`，阻塞等待资源初始化、热更下载和校验；是否存在热更由实现决定。资源读取统一由 `IAssetService` 负责。
- AOT 项目入口 `IProjectEntry` 只提供项目作用域模块；`AotCodeLoader` 为无热更项目提供编译期 `IGameFlowFactory`；`HybridCLRCodeLoader` 通过 `IAssetService` 读取热更清单、装载程序集并创建流程入口。
- 组合根在 FrameworkBootstrapSetup 中选择内容、代码加载实现和 AOT 项目入口。内容服务在服务启动阶段只建立实例，内容准备在应用和项目服务启动完成后执行；资源服务晚于内容服务释放。
- 未提供内容服务时跳过内容阶段；未提供代码加载服务时，FrameworkRunner 保持本地空流程行为。

### PC 通用功能

- Input System 动作路由、上下文栈、最后输入设备变化和绑定冲突检测；`FrameworkInputModule` 将输入服务按项目地址登记进组合作用域。
- 显示、音量、语言和暂停键设置，显示设置预览在限定时间内未确认则回退。
- 配置读取与校验、本地化文本目录和字体选择入口。
- 多层窗口栈、焦点恢复、模态交互和窗口作用域清理。
- 编辑器中生成启动场景和样例场景，验证配置并输出运行诊断。

## 生命周期和所有权

1. Runner 创建 FrameworkBootstrap，并传入启动选项和 FrameworkBootstrapSetup；后者提供资源源、平台、日志、可选内容和代码加载服务、AOT 项目入口以及应用级模块。
2. Bootstrap 创建宿主设施，并通过模块把日志、存储、内容（可选）、资源服务和代码加载（可选）注册进应用作用域。应用级模块继续追加服务和依赖。
3. FrameworkScope 按依赖顺序启动应用服务：日志和存储先于内容，内容先于资源服务，资源服务先于代码加载。内容服务在服务启动阶段只建立实例，不初始化资源包。
4. 应用服务启动完成后，Bootstrap 根据 AOT 项目入口 `IProjectEntry.CreateModules` 创建并启动项目作用域；项目入口未配置时项目作用域为空。
5. 启动流程调用 `IFrameworkContentService.PrepareAsync` 等待内容就绪；该阶段可以包含资源包初始化、热更下载和校验，框架不判断是否存在热更。
6. 内容阶段成功后，代码加载服务通过 `IAssetService` 读取热更清单和程序集并返回 `IGameFlowFactory`。Bootstrap 调用 `IGameFlowFactory.CreateFlow`，传入只解析项目作用域服务的 `IProjectServices`，然后调用 `IGameFlow.StartAsync`。
7. 游戏帧由 Runner 驱动时钟，并依次驱动应用作用域和项目作用域服务。游戏暂停时，真实时间和 UI 时间仍可继续。
8. 关闭时先停止项目流程，再释放项目作用域的服务和资源，最后释放应用作用域的服务和资源。
9. 每个项目应自行定义玩法服务和场景/模式迁移规则，框架不推断游戏流程。

该关闭顺序很重要。服务的 StopAsync 可能需要访问时钟、资产或作用域资源，因此共享资源应在服务关闭完成后释放。项目作用域是应用作用域的子作用域，项目服务可以依赖应用服务，项目模块不能覆盖应用契约；项目资源随项目作用域销毁，早于应用资源。

### 项目作用域和入口

- AOT 项目入口 `IProjectEntry.CreateModules` 返回项目作用域模块；它必须位于 AOT 程序集，不能由热更代码提供。
- 项目作用域启动并完成内容阶段后，代码加载服务返回 `IGameFlowFactory`；Bootstrap 调用 `CreateFlow`，通过 `IProjectServices` 读取项目作用域服务并创建 `IGameFlow`。
- 项目作用域继承应用作用域的服务解析能力，拥有项目服务、项目资源和自己的更新顺序。
- 宿主驱动项目作用域 Update、FixedUpdate 和 LateUpdate。关闭时先停止流程，再释放项目作用域，最后释放应用作用域。
- 需要把项目服务交给流程时，热更流程入口在 `CreateFlow` 中通过 `IProjectServices` 读取项目作用域服务，再显式传递给流程；该视图不查询父作用域，也不应保存到流程中。

## 项目接入约定

- 项目玩法代码放在项目自身的程序集和目录中，按需实现 IFrameworkService、IFrameworkUpdatable 等契约；服务模块和服务实现留在 AOT。
- 项目通过 AOT 入口返回的模块登记项目作用域服务；应用级扩展服务通过 FrameworkBootstrapSetup.ApplicationModules 登记。服务依赖由声明决定启动和停止顺序，并以构造参数或接口传递依赖。
- 内容、代码加载和项目入口由组合根通过 FrameworkBootstrapSetup 选择；无热更项目可以使用 AotCodeLoader，热更项目使用 HybridCLRCodeLoader 加载 `IGameFlowFactory`。
- 不把玩法类型、玩法事件、关卡 ID、存档槽或存档格式放入通用包。
- 项目存档服务自行定义槽位、内容、校验、备份和版本迁移，只通过框架原始存储读写字节。
- 对资源句柄、输入上下文、事件订阅、任务和窗口作用域都明确指定所有者。
- 只有项目确实需要时才安装可选内容系统或热更新包。

## 实施步骤及验收条件

### 步骤一：建立包骨架与边界

完成核心、运行时、Unity 适配、功能、编辑器和可选适配器的包目录、程序集定义及依赖关系。完成 Minimal、StandardPC 和 Extended 三个模板。

验收时，新建的 Minimal 模板可以由 Package Manager 解析，核心程序集不引用游戏程序集、Unity API 或可选资产插件。

### 步骤二：实现核心契约与运行时生命周期

实现事件、时钟、日志契约、服务生命周期、作用域、调度器、状态机、随机流和池化原语。验证启动顺序、失败回收、重复关闭及逆序释放。

验收时，生命周期由自动化测试确定性验证，重复 Dispose 不重复释放，回调异常不会阻止其余清理。

### 步骤三：实现存储与设置基础

实现本地文件存储、路径约束和原子写入。设置服务具备预览、确认和取消。

验收时，覆盖路径穿越、写入替换和显示设置超时回退。

### 步骤四：接入 Unity 宿主、资源和场景能力包

实现 Bootstrap、Runner、Unity 时钟和日志、类型化资源句柄、本地 Resources 源、请求共享、预制体池，以及独立的场景能力包和项目场景模块。

验收时，取消单个等待者不会误取消共享请求，全部句柄释放后底层资源被释放，场景切换和关闭均能清理。

### 步骤五：加入输入与 PC 通用能力

加入输入上下文优先级、设备变化、按键重绑定、配置读取、本地化、窗口栈、设置流程和独立的音频能力包与音频模块。

验收时，输入优先级和冲突检测可测试，窗口可恢复焦点，设置可预览、确认、取消并持久化。

### 步骤六：提供编辑器工具与模板样例

提供示例场景、项目配置、验证菜单、运行诊断和 Windows 构建入口。示例展示使用方式，不承载项目玩法。

验收时，样例生成不会覆盖现有场景，配置校验能拒绝不完整入口，Windows 构建失败可以定位到 BuildReport。

### 步骤七：验证可选适配器

分别接入 YooAsset 和 HybridCLR 的基础路径，不让可选 SDK 泄漏到 Minimal 或 StandardPC 包。

验收时，Extended 项目可解析和编译，目标平台构建验证包初始化、资源加载、热程序集清单、AOT 元数据以及失败回退。

### 步骤八：持续集成与跨项目试用

在干净 Unity 安装上自动生成三类模板，运行 EditMode 与 PlayMode 测试，构建 Windows Player。选取至少两个无关玩法的试验项目验证接入边界，再根据重复出现的需求调整 API。

验收时，构建产物、测试报告和依赖版本可重复获取，新增公共功能经过第二个项目验证后才进入稳定包。

## 当前实现状态

已完成包骨架、三类模板、核心和运行时服务、本地存储实现、Unity 本地资源实现、独立的 Scene 和 Audio 能力包、输入与 PC 通用功能、编辑器工具，以及 YooAsset/HybridCLR 适配器。`com.studio.framework.startup` 提供无 UI 的热更宿主和场景生成器。独立框架入口仍可使用 `FrameworkRunner` 跳过外部热更插件并启动本地空流程。

此前模板验证结果属于历史基线。Project001 的空框架启动、服务顺序、接入方式和当前限制见[启动与接入说明](./framework-startup-guide.md)。本轮 Unity 验证状态单独记录于下文。

## Project001 接入记录

[Client 的包清单](../../Client/Packages/manifest.json) 引用仓库内 core、runtime、unity、scene、audio、input、yooasset、hybridclr 和 startup。本轮已将 Party、Battle、UI、旧配置、测试、专用 Editor 工具和游戏资源连同 `.meta` 移到 `Output/Framework/Project001/RetiredGameplay/Assets`，保留原文件供回查。Client 保留单一 `Init` 场景、通用框架服务和一个最小热更入口。

启动和退出次序如下。

1. Unity 加载 `Init` 中唯一的 AOT 项目 Runner `GameHostRunner`，创建默认 `FrameworkOptions` 和 `UnityFrameworkLogger`。
2. `GameHostRunner` 继承 `HotUpdateRunner`，通过 `FrameworkBootstrapSetup` 提供 YooAsset 内容、基于 `YooAssetSource(content)` 的 `IAssetService`、Unity 日志、HybridCLR 代码加载服务和 AOT 项目入口 `GameHostEntry`。
3. `FrameworkScope` 按依赖顺序启动应用服务。YooAsset 内容服务在服务启动阶段只建立实例，资源包在后续内容阶段初始化：Editor 使用模拟包，Player 使用 StreamingAssets 离线包，并读取资源版本和资源清单。项目作用域启动后登记 `FrameworkInputModule("InputPlaceholder")` 和 `FrameworkSceneModule`；输入动作资源此时不加载。
4. `FrameworkBootstrap.PrepareContentAsync` 调用 `IFrameworkContentService.PrepareAsync`，阻塞等待内容准备完成。
5. HybridCLR 代码加载服务通过 `IAssetService` 读取热更清单和程序集，验证入口程序集及程序集名称。Player 按清单装入 AOT 补充元数据，再按清单顺序加载热更 DLL；Editor 只解析现有编辑器程序集并记录模拟路径。
6. 代码加载服务返回实现 `IGameFlowFactory` 的 `GameHotEntry`。`FrameworkBootstrap` 调用 `CreateFlow` 创建空流程 `GameHotFlow`，传入只解析项目作用域的 `IProjectServices`，然后启动流程。本工程仅输出空流程启动日志，不加载场景、玩法或 UI。
7. 退出时先取消启动和项目流程，再释放项目作用域的服务与资源，随后释放应用作用域的服务与资源（内容服务在此释放 YooAsset 包）；项目作用域先于应用作用域释放。
8. 启动阶段失败会记录阶段、异常并执行同一清理链。取消启动会写明取消阶段。Player 失败时返回错误码。

### 热更新和验证

[HybridCLR 设置](../../Client/ProjectSettings/HybridCLRSettings.asset) 目前只把 `Game.Hot` 列为热更程序集，`Game.Host` 为 AOT 项目程序集。按 HybridCLR 设置生成 [热更清单](../../Client/Assets/Bundles/Common/HotUpdateManifest.json)，Builder 会验证热更入口实现 `IGameFlowFactory`。构建菜单 `Build/Console/Pack Builtin Content` 将热更 DLL、AOT 补充元数据和清单打入 YooAsset 包；当前 Player 离线内置包尚未重新打包，仍包含旧的热更文件。Player 构建前需生成配套 HybridCLR 桥接与 AOT 文件。

上一轮已核对启动包及 Host 在 Unity 中编译。HotUpdateRunner 编辑器 Play 流程和 37 项 EditMode 测试已通过。应用退出时 YooAsset 会清空待处理操作，Runner 已增加同步释放独占 Runtime 的路径，并在 Console 记录作用域、热更服务和框架退出完成。YooAsset ScriptableBuildPipeline 首次因 SBP Shader 任务缺少 `IBundleExplictObjectLayout` context object 失败。当前空项目没有 Shader，关闭收集器 Shader 自动收集后，YooAsset 版本 `1.0.0` 内置包构建成功。包清单只列出热更 manifest、`Game.Host.dll`、`mscorlib.dll` 和 `UniTask.dll`，StreamingAssets 旧玩法包已被清除。当前 SBP 锁定版本为 2.1.4，而 YooAsset 声明依赖 1.21.25，项目启用 Shader bundle 前需验证兼容性。Player 实际装载仍待复核。历史 Party/Battle 和 71 项测试的成功记录属于移除内容前的状态。

内容包与代码加载服务、项目作用域与项目入口加入后，相关工程已通过编译；本轮未重新运行 EditMode/PlayMode 测试。

输入模块已登记到 `GameHostEntry`，`InputPlaceholder.inputactions` 作为空占位加入 YooAsset 收集目录；本轮通过编译验证，未重建 YooAsset 内置包，也未运行输入测试或 PlayMode。

项目入口创建流程时新增 `IProjectServices` 视图，仅解析项目作用域注册的服务；本轮通过编译验证，未运行 EditMode/PlayMode 测试。

场景能力已拆为 `com.studio.framework.scene`，应用作用域不再注册或暴露 `IFrameworkScenes`；Project001 通过项目模块登记资源包场景服务。示例 `StandardRunner` 仍使用自定义 Runner 组合，直接持有 `LocalScenes`，尚未整体迁入项目入口。

音频能力已拆为 `com.studio.framework.audio`，提供 `IFrameworkAudio`、`FrameworkAudioService` 和可选的 `FrameworkAudioModule`。示例 `StandardRunner` 改用该服务，直接创建后登记到应用作用域释放；项目作用域通过模块按需登记音频能力。本轮通过临时 MSBuild 工程编译验证，未运行 EditMode/PlayMode 测试。

资源服务已收敛为单一的 `IAssetService`：删除 `IFrameworkAssets`、`FrameworkAssetManager`、`AssetEntry` 和 `IAssetProvider` 旧链路。为兼容资源包场景，`IAssetSource` 增加场景加载方法，`AssetService` 转发场景加载并保留资源租约语义；输入模块改为持有 `IAssetHandle<InputActionAsset>` 并在释放时归还租约，场景模块改为依赖 `IAssetService`。YooAsset 适配器的 `YooAssetSource` 直接提供资源与场景加载。本轮通过临时 MSBuild 工程编译验证，未运行 EditMode/PlayMode 测试。

启动阶段已调整为“应用服务 → 项目服务 → 内容阶段 → 代码阶段 → 游戏逻辑”。Unity 编译 0 错误 0 警告，EditMode 测试 71/71 通过；Editor Play 日志确认 `GameHostRunner`、项目服务、内容阶段和 `Game.Hot` 空流程的启动与关闭。按要求未重新打包 YooAsset 资源包或 Player，因此 Player 的 `Game.Hot` 装载尚未验证。
