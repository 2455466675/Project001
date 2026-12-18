using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    /// <summary>
    /// 框架服务的生命周期契约。服务实例由作用域拥有；作用域按依赖顺序启动，并按逆序停止、释放。
    /// 使用方通过能力契约访问服务，不直接调用这里的生命周期方法。
    /// </summary>
    public interface IFrameworkService
    {
        /// <summary>
        /// 启动服务并使其能力可用。启动失败时由服务撤销尚未完成的外部状态，作用域随后调用 DisposeAsync。
        /// </summary>
        UniTask StartAsync(CancellationToken cancellationToken);

        /// <summary>
        /// 停止服务。只对已成功启动的服务调用；实现应停止新工作并撤销外部注册，资源在 DisposeAsync 中释放。
        /// </summary>
        UniTask StopAsync(CancellationToken cancellationToken);

        /// <summary>
        /// 释放服务申请的全部资源。未启动或启动失败时也会调用，实现必须可重复调用。
        /// </summary>
        UniTask DisposeAsync();
    }
}
