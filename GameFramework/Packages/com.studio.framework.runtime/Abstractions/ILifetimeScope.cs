using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    public interface ILifetimeScope
    {
        CancellationToken Token { get; }
        bool IsDisposed { get; }
        ILifetimeScope CreateChild(string name);
        T Track<T>(T target) where T : IDisposable;
        void Register(Func<UniTask> cleanup);
        UniTask DisposeAsync();
    }

    public interface IScheduler
    {
        IDisposable Delay(double seconds, Action action);
        IDisposable Repeat(double seconds, Action action);
        IDisposable NextFrame(Action action);
    }
}
