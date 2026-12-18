using System;

namespace GameFramework.Framework
{
    /// <summary>
    /// 仅供通知使用的事件机制。业务需要返回结果时应直接调用用例接口。
    /// 订阅返回的句柄负责取消订阅，调用方在所属作用域结束时释放它。
    /// 实现需要隔离单个订阅者的异常并记录，不能让它阻断发布者和其他订阅者。
    /// </summary>
    public interface IFrameworkEventBus
    {
        IDisposable Subscribe<TEvent>(Action<TEvent> handler);

        void Publish<TEvent>(TEvent message);
    }
}
