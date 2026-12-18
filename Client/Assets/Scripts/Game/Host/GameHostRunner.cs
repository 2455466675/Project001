using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using System.Collections.Generic;

namespace GameFramework.Host
{
    // 项目 AOT 启动组合根，登记项目服务模块；热更流程入口由代码加载器在服务就绪后加载。
    public sealed class GameHostRunner : FrameworkRunner
    {
        [SerializeField]
        private string packageName = "DefaultPackage";
        [SerializeField]
        private string manifestAddress = "HotUpdateManifest";
        [SerializeField]
        private string inputActionAddress = "InputPlaceholder";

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
                Storage = storage,
                ProjectModules = CreateProjectModules(),
            };
            return UniTask.FromResult(new FrameworkBootstrap(options, setup));
        }

        protected override async UniTask Smoke(CancellationToken token)
        {
            await ShutdownAsync();
            Debug.Log("Framework smoke passed");
            Application.Quit(0);
        }

        private IEnumerable<IFrameworkModule> CreateProjectModules()
        {
            var modules = new IFrameworkModule[]
            {
                new FrameworkInputModule(inputActionAddress),
                new FrameworkSceneModule()
            };

            return modules;
        }
    }
}
