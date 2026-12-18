using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 把基于资源包的场景服务注册到当前项目作用域。模块依赖 IAssetService，
    /// 并要求其来源实现场景加载；本地 Resources 来源不支持场景，项目应改用 LocalSceneModule。
    /// 场景地址由项目解析；不需要场景能力的项目不要登记本模块。
    /// </summary>
    public sealed class FrameworkSceneModule : IFrameworkModule
    {
        string IFrameworkModule.Name => "Scene";

        void IFrameworkModule.Register(FrameworkServiceCollection services)
        {
            services.Add<IFrameworkScenes, FrameworkSceneService, IAssetService>(
                assets => new FrameworkSceneService(assets));
        }
    }
}
