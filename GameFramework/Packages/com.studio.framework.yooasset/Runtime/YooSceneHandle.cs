using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using UnityEngine.SceneManagement;
using YooAsset;

namespace GameFramework.Framework.Runtime
{
    internal sealed class YooSceneHandle : ISceneHandle
    {
        private SceneHandle handle;

        public Scene SceneObject => handle == null ? default : handle.SceneObject;
        public bool IsDone => handle != null && handle.IsDone;
        public bool IsSucceed => handle != null && handle.Status == EOperationStatus.Succeed;
        public bool IsValid => handle != null && handle.IsValid;
        public string LastError => handle == null ? string.Empty : handle.LastError;

        public YooSceneHandle(SceneHandle handle)
        {
            this.handle = handle;
        }

        public void ActivateScene()
        {
            handle?.ActivateScene();
        }

        public async UniTask UnloadAsync()
        {
            if (handle != null && handle.IsValid)
            {
                await handle.UnloadAsync();
            }
            handle = null;
        }

        public async UniTask WaitAsync()
        {
            var current = handle;
            if (current != null)
            {
                await current;
            }
        }

        public void WaitForAsyncComplete()
        {
            // YooAsset 场景句柄不支持强制同步完成，场景加载只走异步路径。
        }

        // 场景资源由 UnloadAsync 负责回收，Release 不单独处理。
        public void Release()
        {
        }
    }
}
