using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.InputSystem;

namespace GameFramework.Framework
{
    /// <summary>
    /// 设备输入接入。Action 的定义和业务路由属于游戏侧，框架只持有一份注入的 InputActionAsset。
    /// </summary>
    public interface IFrameworkInputService
    {
        InputActionAsset Actions { get; }

        void Enable();

        void Disable();

        /// <summary>
        /// 加载并启用输入动作资源。只能在内容准备阶段完成后由游戏流程或项目逻辑调用；
        /// 服务启动阶段不加载资源。重复调用返回同一资源；加载失败或取消时抛出异常。
        /// </summary>
        UniTask<InputActionAsset> LoadAsync(CancellationToken cancellationToken = default);
    }
}
