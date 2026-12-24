# 变更记录

## 未发布

- 启动流程改为“应用服务 → 项目服务 → 内容阶段 → 代码阶段 → 游戏逻辑”；`IFrameworkContentService` 只保留 `PrepareAsync`，`ReadBytesAsync` 移除，资源读取统一由 `IAssetService` 负责。
- AOT 组合根通过 `FrameworkBootstrapSetup.ProjectModules` 提供项目模块；新增 `IGameFlowFactory` 作为代码加载器加载的流程入口，`AotCodeLoader` 改为返回 `IGameFlowFactory`。
- `IGameFlowFactory.CreateFlow` 不再向流程传递 `ILifetimeScope`；流程自己创建的资源在 `StopAsync` 中释放，框架内部继续按作用域顺序清理服务与资源。
- `HybridCLRCodeLoader` 改为通过 `IAssetService` 读取清单和程序集；`YooAssetSource` 默认复用内容服务准备阶段创建的包。
- 输入动作资源改为在内容阶段完成后由游戏流程调用 `IFrameworkInputService.LoadAsync` 加载，服务启动阶段不再读取资源。
- Project001 使用 AOT 的 `Game.Host`（含 `GameHostRunner` 和 `SaveSlots`）和只提供流程入口的热更程序集 `Game.Hot`；热更清单改为指向 `IGameFlowFactory`。
- `FrameworkBootstrap` 不再强制登记未配置的内容服务和代码加载服务；日志、存储、资源服务未提供时创建本地默认实现，恢复无热更的最小启动路径。
- 作用域在停止服务前取消资源 Token；`AssetService.DisposeAsync` 等待在途加载结束后再返回；Player 退出时通过 `Application.wantsToQuit` 等待异步清理完成再真正退出。
- `Pack Builtin Content` 重新编译热更 DLL、生成 AOT 元数据、清理不属于当前清单的 DLL 产物并用清单校验产物；新增 `Build/Console/Build Player`。修复打包复制使用编辑器当前目标而非所选目标的问题。
- `ExtendedRunner` 更新为当前 `FrameworkBootstrapSetup` 组合接口；启动与流程测试夹具同步到 `ProjectModules` 接口。Unity EditMode 测试 76/76 通过。

## 1.0.0

- 建立 Unity 6 UPM 包结构，并拆分核心、运行时、Unity 宿主、场景、音频、输入、PC 通用功能、编辑器和可选适配器。
- 加入生命周期管理、作用域清理、分域调度、本地文件存储和版本化存档槽。
- 加入 Unity 资源抽象和本地资源实现、资源句柄共享、预制体池和启动配置。
- 将场景加载/卸载契约、资源包和本地场景实现拆为独立的 `com.studio.framework.scene` 包，场景服务由项目入口按需登记到项目作用域。
- 项目入口创建流程时新增 `IProjectServices` 视图，用于读取项目作用域服务并显式传递给流程。
- 将音频总线从 PC 功能包拆为独立的 `com.studio.framework.audio`，新增 `IFrameworkAudio`、`FrameworkAudioService` 和可选的 `FrameworkAudioModule`；示例 Runner 改用该服务。
- 将资源服务收敛为单一的 `IAssetService`：删除 `IFrameworkAssets`、`FrameworkAssetManager` 和旧的资源缓存实现，资源与场景加载统一通过 `IAssetService` 及其 `IAssetSource` 后端完成；输入和场景模块改为依赖 `IAssetService`。旧资源管理器的同步加载、按地址实例化、Sprite 加载和清理未使用资产入口已移除，预制体通过资源租约加载后交由项目或预制体池实例化。
- 加入输入动作路由、上下文栈、按键重绑定、设备变更通知、设置预览回退、本地化、配置读取和窗口栈。
- 加入 Minimal、StandardPC 和 Extended 模板及编辑器样例生成、校验和诊断菜单。
- 加入 YooAsset 与 HybridCLR 可选适配器，以及隔离项目生成脚本。
- 修正关闭顺序，确保运行时服务停止后才释放由根作用域拥有的资源和调度器。

## 尚待验证

- 干净机器上的三类模板完整复现。
- YooAsset 远程更新、HybridCLR 发布链路和目标平台 AOT 配置。
- 长时运行、异常退出、磁盘空间不足和真实损坏存档下的恢复测试。
- StandardPC 与 Extended 的完整自动化测试覆盖。
- 音频实际播放、淡入淡出以及 Player 音频输出待运行验证。
