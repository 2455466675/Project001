using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    /// <summary>
    /// 为不需要完整生命周期的框架服务提供空实现。
    /// 服务仍可重写任意阶段处理自己的资源。
    /// </summary>
    public abstract class FrameworkService : IFrameworkService
    {
        /// <inheritdoc cref="IFrameworkService.StartAsync"/>
        public virtual UniTask StartAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc cref="IFrameworkService.StopAsync"/>
        public virtual UniTask StopAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc cref="IFrameworkService.DisposeAsync"/>
        public virtual UniTask DisposeAsync()
        {
            return UniTask.CompletedTask;
        }
    }
}
