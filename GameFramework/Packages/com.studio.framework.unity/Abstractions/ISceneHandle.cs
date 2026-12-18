using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace GameFramework.Framework
{
    public interface IOperationHandle
    {
        bool IsDone { get; }

        bool IsSucceed { get; }

        bool IsValid { get; }

        string LastError { get; }

        UniTask WaitAsync();

        void WaitForAsyncComplete();

        void Release();
    }

    public interface ISceneHandle : IOperationHandle
    {
        Scene SceneObject { get; }

        void ActivateScene();

        UniTask UnloadAsync();
    }
}
