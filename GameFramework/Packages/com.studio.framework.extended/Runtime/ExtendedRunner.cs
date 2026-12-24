using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    // 扩展模板的启动示例：YooAsset 负责内容与资源，HybridCLR 负责读取热更流程入口。
    public sealed class ExtendedRunner : FrameworkRunner
    {
        [SerializeField]
        private string packageName = "DefaultPackage";
        [SerializeField]
        private string manifestAddress = "HotUpdateManifest";

        protected override UniTask<FrameworkBootstrap> Compose(CancellationToken token)
        {
#if UNITY_EDITOR
            Application.runInBackground = true;
#endif
            var logger = new UnityFrameworkLogger();
            var platform = new LocalPlatform();
            var content = new YooContentService(packageName, logger, () => IsApplicationStopping);
            var asset = new AssetService(new YooAssetSource(content));
            var codeLoader = new HybridCLRCodeLoader(asset, manifestAddress, logger);
            var storage = new LocalFileStorage(System.IO.Path.Combine(platform.DataDirectory, options.dataFolder));
            var setup = new FrameworkBootstrapSetup
            {
                Logger = logger,
                Platform = platform,
                AssetService = asset,
                Content = content,
                CodeLoader = codeLoader,
                Storage = storage
            };
            return UniTask.FromResult(new FrameworkBootstrap(options, setup));
        }
    }
}
