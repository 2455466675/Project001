namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 服务作用域的生命周期状态。作用域只启动一次，关闭过程不可重入。
    /// </summary>
    public enum FrameworkScopeState
    {
        NotStarted,
        /// <summary>正在创建并启动本作用域的服务。</summary>
        Starting,
        Started,
        /// <summary>启动失败，已完成该作用域的回收。</summary>
        Faulted,
        /// <summary>正在关闭子作用域、服务和资源。</summary>
        Stopping,
        Stopped,
    }
}
