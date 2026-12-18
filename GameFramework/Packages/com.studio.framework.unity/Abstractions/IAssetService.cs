using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GameFramework.Framework
{
    /// <summary>
    /// 资源租约。Dispose 时归还一次资源引用；租约失效后不能继续读取 Asset。
    /// </summary>
    public interface IAssetHandle<out T> : IDisposable where T : Object
    {
        bool IsValid { get; }

        T Asset { get; }
    }

    /// <summary>
    /// 资源加载的唯一入口。资源通过带显式释放语义的租约访问，场景通过 ISceneHandle 管理；
    /// 地址由调用方提供，框架不解释资源命名规则。
    /// </summary>
    public interface IAssetService
    {
        /// <summary>
        /// 异步加载资源并返回租约。同一地址和类型的并发请求共享底层加载；
        /// token 只取消当前等待者，已启动的共享加载仍会完成并在最后一个租约释放后归还。
        /// 地址为空时抛出 ArgumentException，服务已释放时抛出 ObjectDisposedException。
        /// 加载失败、类型不匹配或共享加载被取消时抛出异常。
        /// </summary>
        UniTask<IAssetHandle<T>> LoadAsync<T>(string address, CancellationToken token = default) where T : Object;

        /// <summary>
        /// 同步加载场景。场景服务负责选择切换时机；后端不支持同步场景加载时抛出 NotSupportedException，
        /// 服务已释放时抛出 ObjectDisposedException。
        /// </summary>
        ISceneHandle LoadScene(string assetPath, LoadSceneMode mode);

        /// <summary>
        /// 异步加载场景。场景服务负责选择切换时机；后端不支持场景加载时抛出 NotSupportedException，
        /// 服务已释放时抛出 ObjectDisposedException。
        /// </summary>
        UniTask<ISceneHandle> LoadSceneAsync(string assetPath, LoadSceneMode mode);
    }

    /// <summary>
    /// 资源后端。实现负责从本地 Resources、资源包或自建系统取得资源；
    /// 请求共享、租约计数和生命周期由 IAssetService 实现管理。
    /// </summary>
    public interface IAssetSource
    {
        /// <summary>
        /// 从后端取得一次资源句柄。返回的句柄释放后，后端应归还对应资源引用。
        /// </summary>
        UniTask<IAssetHandle<T>> AcquireAsync<T>(string address) where T : Object;

        /// <summary>
        /// 同步加载场景；不支持时抛出 NotSupportedException。
        /// </summary>
        ISceneHandle LoadScene(string assetPath, LoadSceneMode mode);

        /// <summary>
        /// 异步加载场景；不支持时抛出 NotSupportedException。
        /// </summary>
        UniTask<ISceneHandle> LoadSceneAsync(string assetPath, LoadSceneMode mode);
    }
}
