using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    // 流程入口类型只由资源包中的清单指定。
    public class HotUpdateRunner : FrameworkRunner
    {
        [SerializeField] private string packageName = "DefaultPackage";
        [SerializeField] private string manifestAddress = "HotUpdateManifest";

        protected override UniTask<FrameworkBootstrap> Compose(CancellationToken token)
        {
#if UNITY_EDITOR
            Application.runInBackground = true;
#endif
            //日志
            var logger = new UnityFrameworkLogger();
            //平台相关
            var platform = new LocalPlatform();
            //游戏内容服务，负责游戏内容完整
            var content = new YooContentService(packageName, logger, () => IsApplicationStopping);
            //游戏资源加载服务
            var asset = new AssetService(new YooAssetSource(content));
            //游戏代码加载
            var codeLoader = new HybridCLRCodeLoader(asset, manifestAddress, logger);
            //存储相关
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

        protected override async UniTask Smoke(CancellationToken token)
        {
            await ShutdownAsync();
            Debug.Log("Framework smoke passed");
            Application.Quit(0);
        }
    }
}
