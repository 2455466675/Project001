namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 参与框架组合的模块。模块只登记服务和依赖，不创建服务实例，也不拥有运行时生命周期。
    /// </summary>
    public interface IFrameworkModule
    {
        /// <summary>
        /// 用于诊断的稳定名称。组合构建时名称不能为空。
        /// </summary>
        string Name { get; }

        /// <summary>
        /// 登记本模块提供的服务及所需契约。组合构建期间调用一次，不能在这里创建服务实例或执行启动逻辑。
        /// </summary>
        void Register(FrameworkServiceCollection services);
    }
}
