using System;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using UnityEngine.SceneManagement;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 通用场景服务。场景目录、加载时机和切换流程由游戏侧决定。
    /// </summary>
    public sealed class FrameworkSceneService : FrameworkService, IFrameworkScenes
    {
        private readonly IAssetService assets;

        public FrameworkSceneService(IAssetService assets)
        {
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
        }

        public ISceneHandle Load(string assetPath, LoadSceneMode mode)
        {
            return assets.LoadScene(assetPath, mode);
        }

        public UniTask<ISceneHandle> LoadAsync(string assetPath, LoadSceneMode mode)
        {
            return assets.LoadSceneAsync(assetPath, mode);
        }

        public async UniTask UnloadAsync(ISceneHandle handle)
        {
            if (handle == null)
            {
                throw new ArgumentNullException(nameof(handle));
            }

            await handle.UnloadAsync();
        }
    }
}
