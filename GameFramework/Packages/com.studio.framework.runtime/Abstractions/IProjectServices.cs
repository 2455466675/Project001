namespace GameFramework.Framework
{
    /// <summary>
    /// 项目组合根在创建流程时读取项目作用域服务的受限视图。服务由项目作用域持有并负责生命周期；
    /// 这里只解析项目作用域直接注册的契约，不查询父作用域。
    /// </summary>
    public interface IProjectServices
    {
        /// <summary>
        /// 解析项目作用域注册的服务。只能在项目作用域启动后、创建流程时调用；
        /// 契约未注册或实现类型不匹配时抛出 InvalidOperationException。
        /// 不应把该视图保存到流程或普通服务中。
        /// </summary>
        T Resolve<T>() where T : class;
    }
}
