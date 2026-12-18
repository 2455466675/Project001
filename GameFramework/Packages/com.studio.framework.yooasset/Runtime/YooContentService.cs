using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 使用 YooAsset 资源包承载内容。内容包在 PrepareAsync 阶段初始化并在服务释放时销毁；
    /// 初始化模式、包名和资源地址由组合根选择。
    /// </summary>
    public sealed class YooContentService : FrameworkService, IFrameworkContentService
    {
        private readonly string packageName;
        private readonly IFrameworkLogger logger;
        private readonly Func<bool> isApplicationStopping;
        private readonly YooPackageSession session = new YooPackageSession();

        internal YooPackageSession Session => session;

        /// <summary>
        /// 创建 YooAsset 内容服务。isApplicationStopping 用于在应用退出时选择同步销毁独占 Runtime。
        /// </summary>
        public YooContentService(string packageName, IFrameworkLogger logger, Func<bool> isApplicationStopping = null)
        {
            if (string.IsNullOrWhiteSpace(packageName))
            {
                throw new ArgumentException("YooAsset package name must not be empty.", nameof(packageName));
            }
            this.packageName = packageName;
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.isApplicationStopping = isApplicationStopping;
        }

        UniTask IFrameworkContentService.PrepareAsync(CancellationToken cancellationToken)
        {
            return session.PrepareAsync(packageName, logger, cancellationToken);
        }

        public override UniTask DisposeAsync()
        {
            bool applicationStopping = isApplicationStopping != null && isApplicationStopping();
            return session.StopAsync(logger, applicationStopping);
        }
    }
}
