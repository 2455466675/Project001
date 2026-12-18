using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 不需要运行时装载代码的项目使用的代码加载器：通过组合根提供的工厂创建 AOT 流程入口。
    /// </summary>
    public sealed class AotCodeLoader : FrameworkService, IFrameworkCodeLoader
    {
        private readonly Func<IGameFlowFactory> createFactory;

        /// <summary>
        /// 创建 AOT 代码加载器。createFactory 在加载入口时调用，不能为 null。
        /// </summary>
        public AotCodeLoader(Func<IGameFlowFactory> createFactory)
        {
            this.createFactory = createFactory ?? throw new ArgumentNullException(nameof(createFactory));
        }

        UniTask<T> IFrameworkCodeLoader.LoadAsync<T>(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IGameFlowFactory factory = createFactory();
            if (factory == null)
            {
                throw new InvalidOperationException("AOT code loader returned no game flow factory.");
            }
            if (!(factory is T typed))
            {
                throw new InvalidOperationException("AOT game flow factory does not implement " + typeof(T).FullName + ".");
            }
            return UniTask.FromResult(typed);
        }
    }
}
