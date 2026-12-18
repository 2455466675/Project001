using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace GameFramework.Framework
{
    /// <summary>
    /// 场景加载与卸载。加载哪个场景以及何时切换由游戏流程决定。
    /// </summary>
    public interface IFrameworkScenes
    {
        ISceneHandle Load(string assetPath, LoadSceneMode mode);

        UniTask<ISceneHandle> LoadAsync(string assetPath, LoadSceneMode mode);

        UniTask UnloadAsync(ISceneHandle handle);
    }
}
