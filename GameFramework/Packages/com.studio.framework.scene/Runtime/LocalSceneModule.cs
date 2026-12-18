namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 把基于 Unity SceneManager 的本地场景服务注册到当前项目作用域。
    /// 该模块不依赖资源包管理器，适合直接使用构建场景的项目。
    /// </summary>
    public sealed class LocalSceneModule : IFrameworkModule
    {
        string IFrameworkModule.Name => "LocalScene";

        void IFrameworkModule.Register(FrameworkServiceCollection services)
        {
            services.Add<IFrameworkScenes, LocalScenes>(() => new LocalScenes());
        }
    }
}
