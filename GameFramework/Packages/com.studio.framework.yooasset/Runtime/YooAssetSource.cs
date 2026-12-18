using System;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using YooAsset;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// YooAsset 资源后端。按地址加载资源租约，并使用同一资源包加载场景；
    /// 传入内容服务时复用其内容准备阶段创建的包，未准备时读取会抛出明确异常。
    /// </summary>
    public sealed class YooAssetSource : IAssetSource
    {
        private readonly string packageName;
        private readonly YooPackageSession session;
        private ResourcePackage package;
        private ResourcePackage Package
        {
            get
            {
                if (session != null)
                {
                    return session.Package;
                }
                if (package == null)
                {
                    package = YooAssets.GetPackage(packageName);
                }
                return package;
            }
        }

        /// <summary>
        /// 使用资源包名延迟解析。packageName 为空时抛出 ArgumentException。
        /// </summary>
        public YooAssetSource(string packageName)
        {
            if (string.IsNullOrWhiteSpace(packageName))
            {
                throw new ArgumentException("Package name must not be empty.", nameof(packageName));
            }

            this.packageName = packageName;
        }

        /// <summary>
        /// 复用内容服务持有的资源包。资源读取必须发生在内容准备完成之后。
        /// </summary>
        public YooAssetSource(YooContentService content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            session = content.Session;
        }

        async UniTask<IAssetHandle<T>> IAssetSource.AcquireAsync<T>(string address)
        {
            var op = Package.LoadAssetAsync<T>(address);
            try
            {
                await op;
                if (op.Status != EOperationStatus.Succeed)
                {
                    throw new InvalidOperationException(op.LastError);
                }
                return new AssetLease<T>(op.GetAssetObject<T>(), () => op.Release());
            }
            catch
            {
                op.Release();
                throw;
            }
        }

        ISceneHandle IAssetSource.LoadScene(string assetPath, LoadSceneMode mode)
        {
            return new YooSceneHandle(Package.LoadSceneSync(assetPath, mode));
        }

        async UniTask<ISceneHandle> IAssetSource.LoadSceneAsync(string assetPath, LoadSceneMode mode)
        {
            SceneHandle handle = Package.LoadSceneAsync(assetPath, mode);
            await handle;
            return new YooSceneHandle(handle);
        }
    }
}
