# 通用游戏框架启动与接入说明

本文定义一个不依赖具体玩法、UI、美术资源或网络后端的 Unity PC 游戏框架宿主。`Client` 当前是此框架的空项目示例，用来观察启动、服务装配、热更新入口交接和关闭过程。

## 目标和边界

框架要承担项目间重复使用的基础设施和生命周期，包括日志、平台信息、存储、事件、时钟与调度、资源和场景接口、内容包管理、代码加载、输入、配置、本地化、设置、音频，以及可选的 UI 窗口管理。项目决定采用哪些可选能力，并在自己的组合根注册。框架只提供原始存储；存档槽、存档格式和版本迁移由项目级服务实现。

框架不定义角色、Party、Battle、关卡目标、任务、战斗规则、项目数据、项目面板或 UI 美术。通用 UI 管理能力可以作为可选框架包存在，但空宿主不会创建面板、Canvas 或项目 UI。AOT 项目入口 `Game.Host` 只登记服务模块，热更流程入口 `Game.Hot` 仅输出开始和停止日志。

核心原则如下。

- Core 保持纯 C#，不依赖 Unity、具体游戏程序集或第三方内容插件。
- 服务由组合根显式创建和排列，通过窄接口传递依赖，不靠程序集扫描或全局服务定位器。
- 资源、场景、存储、内容包和代码加载供应商是可替换适配器。无热更项目可以不启用内容服务，并用 AotCodeLoader 提供编译期流程入口。
- 每个异步启动步骤支持取消。启动失败、应用退出和重复关闭都走可追踪的释放路径。
- 项目代码实现框架定义的入口和流程契约，再由框架宿主调用。项目不能反向成为框架包的编译依赖。

## 分层

| 层 | 职责 | 项目是否必须依赖 |
| --- | --- | --- |
| Core | 基础契约、事件、时钟、随机数、状态机、对象池 | 是 |
| Runtime | 服务组合和生命周期、作用域、调度、存储 | 是 |
| Unity Adapter | Unity 宿主、项目入口、日志、平台和资源适配 | Unity 项目需要 |
| Scene Capability | 场景加载/卸载契约、资源包和本地场景实现、项目场景模块 | 需要场景能力时 |
| Audio Capability | 音频播放契约、双轨音乐与音效实现、项目音频模块 | 需要音频能力时 |
| Optional Features | 输入、PC 设置、本地化、配置、窗口栈 | 按需 |
| Content Adapter | YooAsset 内容包服务与资源供应商 | 采用 YooAsset 时 |
| Hot Update Adapter | HybridCLR 的清单读取、AOT 元数据和程序集加载服务 | 采用 HybridCLR 时 |
| Startup Host | 通用 Runner、启动组合、项目作用域和流程入口交接 | 按启动方式选择 |
| Project | 项目自己的服务、配置、AOT 项目入口和热更流程入口 | 是，内容由项目定义 |

Unity UPM 包位于 `GameFramework/Packages`。独立运行的最小框架入口在 `com.studio.framework.unity` 的 `FrameworkRunner`。采用 YooAsset 和 HybridCLR 的入口在 `com.studio.framework.startup` 的 `HotUpdateRunner`。

## 启动流程

```text
Unity 加载 Init 场景
  → 创建 FrameworkRunner 宿主和 FrameworkOptions
  → 按 FrameworkBootstrapSetup 组合宿主设施、核心服务、内容和代码加载服务、AOT 项目入口及应用级模块
  → 按依赖顺序启动应用服务
  → 创建并启动项目作用域（AOT 项目入口返回的模块）
  → 内容阶段：IFrameworkContentService.PrepareAsync（可包含资源初始化、热更下载、校验；未配置时跳过）
  → 代码阶段：IFrameworkCodeLoader 通过 IAssetService 读取清单和程序集，返回 IGameFlowFactory
  → 游戏逻辑：IGameFlowFactory.CreateFlow 创建并启动 IGameFlow
  → Ready 后由 Unity 帧回调驱动框架更新
```

未配置代码加载服务时，FrameworkRunner 保留本地空流程行为；AotCodeLoader 用于无热更项目，返回编译期的 `IGameFlowFactory`。

### 阶段说明

1. **Unity 场景入口**。Player 从构建设置中的 `Init` 场景进入。场景只需一个挂有 AOT 项目 Runner 的宿主对象，可引用 `FrameworkOptions`。Runner 在启动后跨场景存活。没有配置对象时会创建默认选项。
2. **组合框架上下文**。`FrameworkBootstrap` 根据 `FrameworkBootstrapSetup` 创建平台信息、事件总线、时钟、调度器、存储等宿主设施，并把日志、存储、资源服务以及可选的内容和代码加载服务注册进 `FrameworkScope`。应用级模块由 `FrameworkBootstrapSetup.ApplicationModules` 追加；项目业务服务由 AOT 项目入口 `IProjectEntry` 返回的项目模块注册到项目作用域。
3. **启动服务**。`FrameworkScope` 按服务依赖执行 `StartAsync`。当前 Project001 应用作用域注册日志、存储、YooAsset 内容服务、基于 YooAsset 来源的 `IAssetService` 和 HybridCLR 代码加载服务；项目作用域注册输入和场景服务。内容服务在服务启动阶段只建立服务实例，YooAsset 资源包在内容阶段初始化：Editor 使用模拟包，Player 使用 StreamingAssets 离线包，并读取版本和资源清单。输入动作资源不在服务启动阶段加载，而是在内容阶段完成后由游戏流程调用 `IFrameworkInputService.LoadAsync`。
4. **内容阶段**。启动流程在应用和项目服务启动完成后调用 `IFrameworkContentService.PrepareAsync`，阻塞直到内容就绪。实现自行决定是否执行热更下载、校验等步骤，启动流程不判断是否存在热更；未配置内容服务时直接跳过。内容准备成功后，资源服务才可以读取内容资源。
5. **加载代码入口**。内容阶段成功后，`FrameworkRunner` 通过 `IFrameworkCodeLoader.LoadAsync<IGameFlowFactory>` 加载流程入口。`HybridCLRCodeLoader` 通过 `IAssetService` 读取 `HotUpdateManifest` 和程序集字节，装载 AOT 元数据和热更程序集；Editor 解析已编译程序集。`AotCodeLoader` 返回编译期 `IGameFlowFactory`。
6. **游戏逻辑启动**。`FrameworkBootstrap.StartFlowAsync` 调用 `IGameFlowFactory.CreateFlow` 创建 `IGameFlow`，传入只解析项目作用域服务的 `IProjectServices`，再调用 `IGameFlow.StartAsync(IGameContext, CancellationToken)`。项目流程读取项目服务并把依赖显式传给流程；该视图不查询应用作用域，也不应保存到流程中。流程自己创建的资源由流程在 `StopAsync` 中释放，框架不再向流程传递资源作用域。当前 Project001 的空项目不加载 UI、场景或玩法内容；未配置代码加载服务时，Runner 记录本地空流程已启动。
7. **开始帧驱动**。初始化完成后 `Ready` 置为真。Unity 的 Update、FixedUpdate 和 LateUpdate 分别驱动应用作用域和项目作用域的对应更新。

典型 Console 日志前缀包括 `[Framework]`、`[基础服务]`、`[热更服务]`、`[热更清单]`、`[热更代码]`、`[游戏流程]` 和 `[退出]`。日志会标记阶段和程序集名称，便于定位启动停在哪一步。

## 失败回滚与关闭流程

| 触发点 | 处理方式 |
| --- | --- |
| 任一应用服务启动失败 | `FrameworkScope` 停止已启动服务并释放全部已创建服务和作用域资源，Runner 记录失败阶段 |
| 项目入口模块无效或项目作用域启动失败 | 项目作用域清理已创建的项目服务；等待关闭链释放应用作用域，Runner 记录失败阶段 |
| 内容准备失败或取消 | `IFrameworkContentService.PrepareAsync` 抛出异常；Runner 记录“内容准备”阶段，释放项目作用域和应用作用域 |
| 热更清单或程序集加载失败 | 代码加载服务抛出带清单或程序集上下文的异常，不创建游戏流程，Runner 记录“加载代码入口”阶段 |
| 游戏流程创建或启动失败 | Bootstrap 保留已创建的流程以调用停止方法，然后释放项目作用域和应用作用域 |
| 取消或应用退出 | 取消生命周期令牌，等待启动链收敛，停止游戏流程，释放项目作用域的服务与资源，再释放应用作用域的服务与资源（内容服务释放 YooAsset 包和独占 Runtime） |

关闭顺序是项目流程、项目作用域内服务逆序停止和释放、项目作用域资源释放、应用作用域内服务逆序停止和释放、应用作用域资源释放。资源服务依赖内容服务，因此应用资源先停止和释放，随后内容服务销毁 YooAsset 包；应用退出时，内容服务根据应用退出回调同步销毁其独占的 YooAsset Runtime，由宿主共享的 Runtime 会保留给宿主清理。Console 会标出作用域和热更服务的释放阶段。每项清理即使遇到异常也会继续尝试其余清理，并在结束时汇总异常。重复调用 Runner 的关闭方法共享同一个关闭任务。

## 独立运行方式

### 最小框架，不带热更新插件

1. 新 Unity 项目安装 `com.studio.framework.core`、`runtime`、`unity`、`editor`，并安装 UniTask；需要场景能力时再安装 `com.studio.framework.scene`。
2. 在 Unity 菜单运行 `Framework/Create/Minimal`，生成 `FrameworkStart`、`FrameworkSample` 和默认选项。
3. 将 `FrameworkStart` 作为构建场景并进入 Play。`FrameworkRunner` 启动基础框架；未配置代码加载服务时输出本地空流程日志。需要启动 AOT 流程时，在组合根通过 `FrameworkBootstrapSetup` 传入 `AotCodeLoader`，由它返回一个 `IGameFlowFactory`。此路径无需 YooAsset、HybridCLR、项目 UI 或玩法 DLL。

### 验证热更新交接

1. 安装 startup、YooAsset 和 HybridCLR 适配包及对应插件。
2. AOT 项目入口实现 `IProjectEntry`，`CreateModules` 返回项目服务模块；热更程序集只实现 `IGameFlowFactory`，入口类型需要无参数构造函数，`CreateFlow` 返回实现 `IGameFlow` 的空流程并写入启动与停止日志。热更程序集不能实现 `IFrameworkModule` 或 `IFrameworkService`。
3. 运行 `Framework/Create/Headless Hot Update Host` 或在 Project001 打开 `Init` 场景。
4. 生成 HybridCLR DLL、AOT 元数据和热更新清单，再运行 `Build/Console/Pack Builtin Content` 构建最小离线包。
5. Editor Play 可确认框架服务、内容阶段、模拟包和入口交接。实际 DLL bytes 装载、AOT 元数据和 StreamingAssets 内置包需要通过 Player 运行确认。

热更流程入口类型实现 `IGameFlowFactory`；热更程序集至少需要引用 `Framework.Runtime.Abstractions`、`Framework.Unity.Abstractions` 和 Core，并按实际使用引用 UniTask 等程序集。Player 验证时还需要确认这些 AOT 程序集可被热更程序集解析。

## 接入已有项目

1. 选择最小所需包，优先从 Core、Runtime 和 Unity Adapter 开始。只在项目确实采用时加入 Scene、Audio、输入、YooAsset、HybridCLR、窗口或其他可选包。
2. 用 UPM 安装本框架的本地包路径。若通过仓库相对路径引用，应让 `GameFramework` 与项目保持文档约定的相对位置，或改写 `Packages/manifest.json` 路径。
3. 保留项目现有启动场景和构建设置。先添加独立的 FrameworkStart 验证场景，再确定好启动日志和退出行为后切换正式入口。
4. 创建项目自己的组合根，用 `FrameworkBootstrapSetup` 选择资源、平台、日志、可选内容、代码加载实现和 AOT 项目入口，并追加应用级模块；依赖通过构造参数或框架接口传递。
5. 项目业务放到自身程序集。无热更项目可以使用 `AotCodeLoader` 提供 `IGameFlowFactory`，或从 `FrameworkRunner` 派生并覆盖流程入口。采用热更时，AOT 项目入口实现 `IProjectEntry` 提供项目模块，热更程序集只实现 `IGameFlowFactory`，在清单中指向唯一流程入口。
6. 将资源地址、程序集名称、AOT 元数据清单、平台构建选项和包版本放在项目构建配置中。不得把项目类型加入框架包。
7. 按编辑器模拟、Player 内置包、关闭清理三个阶段验收。接入多项目后再将重复出现的功能沉淀为稳定框架 API。

需要设备输入时，将 `FrameworkInputModule(actionAssetAddress)` 加入项目入口返回的项目模块。模块声明依赖 `IAssetService`，由组合器注入资源服务；输入动作资源在内容阶段完成后由游戏流程调用 `IFrameworkInputService.LoadAsync` 加载，服务启动阶段不读取资源。需要场景能力时，将 `FrameworkSceneModule` 或 `LocalSceneModule` 加入项目模块；前者依赖 `IAssetService` 并使用资源包场景，要求资源来源实现场景加载，后者直接使用本地构建场景。需要音频能力时，将 `FrameworkAudioModule(effectVoices)` 加入项目模块；音频片段由游戏侧加载后通过 `IFrameworkAudio` 传入，场景需提供 AudioListener。

## Project001 当前实现

- `Client/Assets/Init.unity` 是唯一启用的构建场景，只包含 AOT 项目 Runner `GameHostRunner`。
- 活跃项目代码位于 AOT 的 `Game.Host`：项目入口 `GameHostEntry`、项目 Runner `GameHostRunner` 和项目级存档服务 `SaveSlots`。`GameHostEntry` 实现 `IProjectEntry`，项目模块登记 `FrameworkInputModule` 和 `FrameworkSceneModule`，不创建游戏流程；框架不创建或注册存档服务。Party、Battle、具体 UI 和旧资源已移入 `Output/Framework/Project001/RetiredGameplay/Assets` 归档，不参与 Unity 工程导入和资源收集。
- 热更程序集为 `Game.Hot`：`GameHotEntry` 实现 `IGameFlowFactory`，只创建记录启停日志的空流程 `GameHotFlow`，不实现服务模块。`Game.Host` 标记为 AOT，`Game.Hot` 是唯一热更程序集。
- 当前应用作用域包含日志、文件存储、YooAsset 内容服务、基于 YooAsset 来源的单一资源服务 `IAssetService` 和 HybridCLR 代码加载服务。内容服务在内容阶段管理 YooAsset 包生命周期，资源服务统一提供资源租约与场景加载，代码加载服务通过资源服务读取清单并装载程序集。项目启动后创建子项目作用域并登记输入和场景服务；项目资源归项目作用域所有。通用设置、本地化和窗口能力在 PC 功能包中，音频能力在独立 Audio 包中；Client 包清单已引用 Audio 包并开放 Editor 测试，但 `GameHostEntry` 未登记 `FrameworkAudioModule`，当前宿主不会创建音频服务，也没有面板或玩法。
- 输入服务的动作资源地址为 `InputPlaceholder`，对应 `Assets/Bundles/Common/InputPlaceholder.inputactions`，当前是空占位。输入动作资源不在服务启动阶段加载，需要在内容阶段完成后由游戏流程或项目逻辑调用 `IFrameworkInputService.LoadAsync`。Editor 模拟模式按收集器重新生成资源清单；Player 离线内置包需要重新执行 `Build/Console/Pack Builtin Content` 才会包含该资源和新的 `Game.Hot` 程序集。
- 当前 Player 资源模式是 YooAsset StreamingAssets 离线内置包，尚未连接 CDN、下载器或远程差分更新服务。内容阶段预留给后续热更下载和校验，当前只完成资源包初始化、版本和清单更新；远程补丁下载与资源校验尚未实现。
- `Build/Console/Pack Builtin Content` 清除旧 YooAsset 构建输出并生成本项目的清单与 DLL 包；输入占位资源位于 `Assets/Bundles/Common`，由同一收集器收集。当前收集器关闭 Shader 自动收集，SBP 不生成 Shader bundle。通用打包窗口仍保留 YooAsset 的管线选项。
- 当前 Player 离线包尚未重新打包，仍包含旧的热更文件；`Game.Hot` 的 DLL bytes、AOT 元数据和 Player 启动尚未验证。Editor Play 已验证 `GameHostRunner`、项目服务、内容阶段和 `Game.Hot` 空流程的交接，不能替代 Player 热更验证。

## 验收记录

- 此前版本的 EditMode 测试结果为 37/37 通过。
- Unity Editor Play 曾验证空项目框架服务启动、YooAsset 编辑器模拟包初始化、热更清单解析以及当时由 `Game.Host` 提供的流程启动和完整关闭日志。
- YooAsset ScriptableBuildPipeline 在生成内置 Shader bundle 时因 SBP 构建上下文缺少 `IBundleExplictObjectLayout` 而失败。此空项目没有 Shader 资源，关闭收集器 Shader 自动收集后，SBP 构建成功。
- 当前 Package Manager 锁定的 SBP 为 2.1.4，而 YooAsset 2.3.16 声明依赖 1.21.25。未来项目若需要构建 Shader bundle，应先确认该 SBP 组合兼容，再开启 Shader 自动收集。
- 已生成版本 `1.0.0` 内置包，并核对其内容只有 `HotUpdateManifest`、`Game.Host.dll`、`mscorlib.dll` 和 `UniTask.dll`。`Assets/StreamingAssets/yoo/DefaultPackage` 中只含对应的 manifest、catalog 和两个 bundle，没有旧玩法资源。
- 按本次任务范围未构建大型 Player。未复核 Player 启动和真实 HybridCLR DLL 装载。
- 内容包、代码加载服务、项目作用域和项目入口加入后，相关工程已通过编译；未重新运行 EditMode/PlayMode 测试。
- `Game.Host` 已登记 `FrameworkInputModule("InputPlaceholder")`，空占位 `InputPlaceholder.inputactions` 已加入 YooAsset 收集目录；本轮通过编译验证，未运行输入测试、未重建内置包，也未运行 PlayMode。
- 项目入口创建流程时新增 `IProjectServices` 视图，项目作用域只向入口解析本级服务；本轮通过编译验证，未运行 EditMode/PlayMode 测试。
- 场景能力已拆为 `com.studio.framework.scene`，应用作用域不再注册或暴露 `IFrameworkScenes`；Project001 通过项目模块登记 `FrameworkSceneModule`。基础 `FrameworkRunner` 的冒烟启动不再要求场景服务。本轮通过编译验证，未运行 EditMode/PlayMode 测试。
- 示例 `StandardRunner` 仍按自定义 Runner 路径组合自身服务，直接使用 `LocalScenes` 并在应用作用域登记释放；它整体迁入 `IProjectEntry` 的工作另行处理。
- 音频总线已拆为 `com.studio.framework.audio`，提供 `IFrameworkAudio`、`FrameworkAudioService` 和可选的 `FrameworkAudioModule`。`StandardRunner` 改用 `FrameworkAudioService`，仍直接创建并在应用作用域登记释放。本轮通过临时 MSBuild 工程编译验证，未运行 EditMode/PlayMode 测试，也未验证实际音频播放和淡入淡出。
- 资源服务已收敛为单一 `IAssetService`：删除 `IFrameworkAssets`、`FrameworkAssetManager`、`AssetEntry` 和 `IAssetProvider` 旧链路。`IAssetSource` 现在统一提供资源和场景后端，`AssetService` 负责请求共享、租约和场景转发；输入与场景模块改为依赖 `IAssetService`，YooAsset 适配器通过 `YooAssetSource` 提供资源和场景加载。旧资源管理器的同步加载、按地址实例化、Sprite 加载和清理未使用资产入口已移除。本轮通过临时 MSBuild 工程编译验证，未运行 EditMode/PlayMode 测试。
- 启动流程调整为本轮定稿的“应用服务 → 项目服务 → 内容阶段 → 代码阶段 → 游戏逻辑”后，Unity 编译 0 错误 0 警告，EditMode 测试 71/71 通过；Editor Play 日志确认 `GameHostRunner` → 项目服务 → 内容阶段 → `Game.Hot` 空流程启动与关闭。按要求未重新打包 YooAsset 资源包或 Player，因此 Player 的 `Game.Hot` 装载和旧 bundle 更新未验证。

更完整的框架模块和演进步骤见[通用框架架构](./universal-game-framework.md)。此前玩法迁移记录已单独标记为历史，见[迁移历史](./migration-progress.md)。
