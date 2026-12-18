namespace GameFramework.Framework
{
    /// <summary>
    /// 由代码加载器加载的流程入口。入口在内容准备完成、应用和项目服务启动后创建游戏流程；
    /// 实现可以位于热更程序集，但只能提供流程和玩法逻辑，不能登记服务模块。
    /// </summary>
    public interface IGameFlowFactory
    {
        /// <summary>
        /// 创建游戏流程。services 用于读取项目作用域服务并把所需依赖显式传给流程，不应保存到流程中。
        /// 流程自己创建的资源由流程在 StopAsync 中释放；框架先停止流程再释放项目作用域。
        /// 返回 null 时启动失败并回滚项目作用域。
        /// </summary>
        IGameFlow CreateFlow(IGameContext context, IProjectServices services);
    }
}
