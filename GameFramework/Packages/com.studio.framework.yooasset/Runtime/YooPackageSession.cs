using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using YooAsset;

namespace GameFramework.Framework.Runtime
{
    public sealed class YooPackageSession
    {
        private static async UniTask Check(AsyncOperationBase operation, string step, CancellationToken token)
        {
            await operation.ToUniTask(cancellationToken: token);
            token.ThrowIfCancellationRequested();
            if (operation.Status != EOperationStatus.Succeed)
            {
                throw new InvalidOperationException(step + "失败，" + operation.Error);
            }
        }

        private ResourcePackage package;
        private bool ownsRuntime;
        private bool stopped;

        internal ResourcePackage Package
        {
            get
            {
                if (package == null)
                {
                    throw new InvalidOperationException("Content package has not been prepared.");
                }
                return package;
            }
        }

        public async UniTask PrepareAsync(string name, IFrameworkLogger logger, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (package != null || stopped)
            {
                throw new InvalidOperationException("YooAsset session can only be prepared once.");
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(nameof(name));
            }
            if (!YooAssets.Initialized)
            {
                YooAssets.Initialize();
                ownsRuntime = true;
            }
            if (YooAssets.ContainsPackage(name))
            {
                throw new InvalidOperationException("YooAsset package already in use: " + name);
            }
            package = YooAssets.CreatePackage(name);
#if UNITY_EDITOR
            logger.Info($"[热更服务] YooAsset 编辑器模拟包 {name}");
            var build = EditorSimulateModeHelper.SimulateBuild(name);
            var parameters = new EditorSimulateModeParameters
            {
                EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(build.PackageRootDirectory)
            };
#else
            logger.Info($"[热更服务] YooAsset 离线内置包 {name}");
            var parameters = new OfflinePlayModeParameters
            {
                BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters()
            };
#endif
            await Check(package.InitializeAsync(parameters), "初始化资源包", token);
            var version = package.RequestPackageVersionAsync();
            await Check(version, "读取资源版本", token);
            logger.Info("[热更服务] 资源包版本 " + version.PackageVersion);
            await Check(package.UpdatePackageManifestAsync(version.PackageVersion), "更新资源清单", token);
            logger.Info("[热更服务] 资源清单已就绪");
        }

        public async UniTask StopAsync(IFrameworkLogger logger = null, bool applicationStopping = false)
        {
            if (stopped)
            {
                return;
            }
            if (!YooAssets.Initialized)
            {
                package = null;
                ownsRuntime = false;
                stopped = true;
                return;
            }

            // YooAssetsDriver clears pending operations from its own quit callback.
            // DestroyAsync needs future driver updates, so use YooAssets.Destroy for
            // an exclusively owned runtime during application exit.
            if (applicationStopping)
            {
                if (ownsRuntime)
                {
                    logger?.Info("[退出] 同步销毁独占 YooAsset Runtime");
                    YooAssets.Destroy();
                }
                else
                {
                    logger?.Info("[退出] 保留宿主拥有的 YooAsset Runtime");
                }
                package = null;
                ownsRuntime = false;
                stopped = true;
                return;
            }

            if (package != null)
            {
                logger?.Info("[退出] 异步销毁 YooAsset 资源包");
                await Check(package.DestroyAsync(), "释放资源包", CancellationToken.None);
                if (!YooAssets.RemovePackage(package))
                {
                    throw new InvalidOperationException("Could not remove YooAsset package: " + package.PackageName);
                }
                logger?.Info("[退出] YooAsset 资源包已移除");
            }
            if (ownsRuntime && YooAssets.GetAllPackages().Count == 0)
            {
                logger?.Info("[退出] 销毁独占 YooAsset Runtime");
                YooAssets.Destroy();
            }
            package = null;
            ownsRuntime = false;
            stopped = true;
        }
    }
}
