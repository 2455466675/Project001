using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 应用宿主的组合参数。内容由组合根显式选择，未设置时内容阶段直接跳过；
    /// 项目模块由 AOT 的 IProjectEntry 提供，这里只登记应用级模块。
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
