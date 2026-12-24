# Studio Framework

可复用于独立 PC 游戏项目的 Unity 6 基础框架。框架提供生命周期、时间调度、存储、存档、资源抽象、场景能力、音频播放、输入路由、设置、配置、本地化、窗口栈和编辑器工具。游戏玩法、角色、战斗、任务、关卡规则和具体内容应留在项目自身。

## 目录

- Packages/com.studio.framework.core 提供纯 C# 基础类型、事件、时钟、随机数、状态机和对象池。
- Packages/com.studio.framework.runtime 提供服务生命周期、作用域、异步清理、调度、本地存储和带校验及迁移入口的存档槽。
- Packages/com.studio.framework.unity 提供 Unity 宿主、唯一资源服务接口、本地 Resources 来源、启动配置及日志。
- Packages/com.studio.framework.scene 提供场景加载/卸载契约、资源包与本地场景实现，以及按项目登记的场景模块。
- Packages/com.studio.framework.audio 提供音频播放契约、双轨音乐淡入淡出和音效实现，以及按项目登记、可配置音效通道数的 `FrameworkAudioModule`。
- Packages/com.studio.framework.input 提供输入动作分发、上下文栈、设备变更和按键重绑定，并通过 `FrameworkInputModule` 按项目地址接入输入服务。
- Packages/com.studio.framework.features 提供 PC 设置、配置读取、本地化、进度聚合和窗口栈。
- Packages/com.studio.framework.editor 提供示例项目生成、校验、运行诊断和 Windows 构建菜单。
- Packages/com.studio.framework.yooasset 与 Packages/com.studio.framework.hybridclr 为可选适配器。
- Packages/com.studio.framework.startup 提供无 UI 的 AOT 宿主、YooAsset 与 HybridCLR 启动顺序，以及新项目启动场景生成器。
- Packages/com.studio.framework.extended 是组合两个可选适配器的示例扩展。
- Templates/Minimal、Templates/StandardPC 和 Templates/Extended 展示不同依赖组合。

## 选择模板

Minimal 适合只需要基础生命周期、存储和资源接口的项目；场景、音频、输入和其他能力按需加入。StandardPC 加入场景、音频、输入、设置、本地化和窗口示例。Extended 再启用 YooAsset 与 HybridCLR 示例，需自行配置对应插件和资源构建流程。

模板以 Unity 6 为目标。模板的 Packages/manifest.json 使用相对本地包路径，实际使用时应将 GameFramework 目录保持在项目约定的位置，或调整 manifest 中的路径。Unity Package Manager 也可通过 Add package from disk 指向各 package.json。
需要 YooAsset 和 HybridCLR 的项目可单独安装 startup 包，并使用 `Framework/Create/Headless Hot Update Host` 生成 Console 启动场景。Editor 使用 YooAsset 模拟模式，Player 使用 StreamingAssets 离线包。

## 开始使用

1. 将需要的 Packages 子目录作为本地 UPM 包加入新 Unity 项目。
2. 确认项目安装 UniTask。输入、音频和 UI 功能由相应包提供，只有需要时才加入。
3. 基础框架场景使用 `Framework/Create/Minimal`。需要热更新的项目安装 startup 包，再使用 `Framework/Create/Headless Hot Update Host`。
4. 检查 Assets/FrameworkOptions.asset 中的数据目录和示例场景配置。
5. 将项目服务作为 FrameworkBootstrap 的显式依赖进行组合；AOT 组合根通过 `FrameworkBootstrapSetup.ProjectModules` 提供项目服务模块。项目玩法代码放入项目自己的程序集，并从宿主或项目组合根调用。
6. 使用 Framework/Validate sample 检查示例场景，或运行 Framework/Runtime diagnostics 查看运行状态。

## Project001 接入

[Client 的包清单](../Client/Packages/manifest.json) 通过相对路径引用 core、runtime、unity、scene、audio、input、yooasset、hybridclr 和 startup。`Client/Assets/Init.unity` 只挂载 AOT 项目 Runner `GameHostRunner`；`Game.Host` 为 AOT 项目程序集，`Game.Hot` 只提供热更流程入口。Console 会记录服务、内容阶段、YooAsset 资源包、程序集装载和最小入口的启动日志。详细启动次序、失败回滚、无热更新独立启动方法和接入步骤见[启动与接入说明](../docs/architecture/framework-startup-guide.md)。

修改共享包后，可在 Client 中直接运行 EditMode 测试。`Build/Console/Pack Builtin Content` 会重新编译热更 DLL、生成 AOT 元数据并打包内置内容，`Build/Console/Build Player` 构建 Windows Player；`Build/BuildWindow` 继续提供交互式入口。程序集顺序及存档兼容约定见[架构文档](../docs/architecture/universal-game-framework.md#project001-接入记录)。

## 隔离验证

仓库内的 verify.cjs 会基于模板生成 Output/Framework 下的隔离 Unity 项目。传入 Minimal、StandardPC 或 Extended 选择模板。

    node GameFramework/verify.cjs Minimal
    node GameFramework/verify.cjs StandardPC
    node GameFramework/verify.cjs Extended

Output 目录是生成物，不属于框架源码。不要将生成项目中的设置文件直接覆盖正在开发的游戏项目。

## 边界与限制

此版本面向 Unity 6 的 PC 游戏底层复用，依赖 Unity。它不承诺跨引擎，也没有实现网络联机、反作弊、成就、云存档、输入设备无障碍策略、崩溃报告、崩溃恢复日志或完整的构建发布管线。YooAsset 和 HybridCLR 适配器仅覆盖基础接入路径，具体远程更新、平台发布、AOT 元数据及热更新安全策略仍需项目验证。

详见 [架构设计与实施步骤](../docs/architecture/universal-game-framework.md) 和 [变更记录](CHANGELOG.md)。
