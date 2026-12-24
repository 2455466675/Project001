using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 应用宿主的组合参数。内容与代码加载由组合根显式选择，未设置时对应阶段跳过；
    /// 日志、存储和资源服务未设置时使用本地默认实现；项目模块由 AOT 组合根通过 ProjectModules 直接提供。
    /// </summary>
    public sealed class FrameworkBootstrapSetup
    {
        public IAssetService AssetService { get; set; }
        /// <summary>
        /// 平台信息和数据目录。
        /// </summary>
        public IPlatformService Platform { get; set; }

        /// <summary>
        /// 日志服务。设置时必须同时实现 IFrameworkService。
        /// </summary>
        public IFrameworkLogger Logger { get; set; }

        /// <summary>
        /// 内容服务。设置时必须同时实现 IFrameworkService，资源服务释放后才释放；
        /// 内容准备由启动流程在应用和项目服务启动后显式调用 PrepareAsync。
        /// </summary>
        public IFrameworkContentService Content { get; set; }

        /// <summary>
        /// 代码加载服务。设置时必须同时实现 IFrameworkService，默认启动流程在内容阶段完成后通过它获取 IGameFlowFactory。
        /// </summary>
        public IFrameworkCodeLoader CodeLoader { get; set; }

        public IFrameworkStorage Storage { get; set; }

        /// <summary>
        /// 项目服务组；
        /// </summary>
        public IEnumerable<IFrameworkModule> ProjectModules { get; set; }
    }
}
