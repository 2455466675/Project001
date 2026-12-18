using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 主线程使用的类型化事件总线。订阅在投递时使用快照，
    /// 因此处理器在回调中订阅或取消订阅不会影响当前这轮投递。
    /// </summary>
    public sealed class FrameworkEventBus : IFrameworkEventBus
    {
        private sealed class Channel<TEvent>
        {
            private readonly List<Action<TEvent>> handlers = new List<Action<TEvent>>();

            public IDisposable Add(Action<TEvent> handler)
            {
                handlers.Add(handler);
                return new Subscription<TEvent>(this, handler);
            }

            public void Publish(TEvent message, IFrameworkLogger logger)
            {
                if (handlers.Count == 0)
                {
                    return;
                }

                Action<TEvent>[] snapshot = handlers.ToArray();
                for (int i = 0; i < snapshot.Length; i++)
                {
                    try
                    {
                        snapshot[i](message);
                    }
                    catch (Exception exception)
                    {
                        logger.Exception(exception, "Framework event handler failed for " + typeof(TEvent).FullName);
                    }
                }
            }

            public void Remove(Action<TEvent> handler)
            {
                int index = handlers.IndexOf(handler);
                if (index >= 0)
                {
                    handlers.RemoveAt(index);
                }
            }
        }

        private sealed class Subscription<TEvent> : IDisposable
        {
            private Channel<TEvent> channel;
            private Action<TEvent> handler;

            public Subscription(Channel<TEvent> channel, Action<TEvent> handler)
            {
                this.channel = channel;
                this.handler = handler;
            }

            public void Dispose()
            {
                Channel<TEvent> currentChannel = channel;
                Action<TEvent> currentHandler = handler;
                channel = null;
                handler = null;

                if (currentChannel != null)
                {
                    currentChannel.Remove(currentHandler);
                }
            }
        }

        private readonly IFrameworkLogger logger;
        private readonly Dictionary<Type, object> channels = new Dictionary<Type, object>();

        public FrameworkEventBus(IFrameworkLogger logger)
        {
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            Type eventType = typeof(TEvent);
            if (!channels.TryGetValue(eventType, out object rawChannel))
            {
                Channel<TEvent> created = new Channel<TEvent>();
                channels.Add(eventType, created);
                rawChannel = created;
            }

            return ((Channel<TEvent>)rawChannel).Add(handler);
        }

        public void Publish<TEvent>(TEvent message)
        {
            if (channels.TryGetValue(typeof(TEvent), out object rawChannel))
            {
                ((Channel<TEvent>)rawChannel).Publish(message, logger);
            }
        }
    }
}
