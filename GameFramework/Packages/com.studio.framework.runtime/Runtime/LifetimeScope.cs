using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework.Runtime
{
    // Manage scopes on the owning thread. Concurrent awaiters share the completion source.
    public sealed class LifetimeScope : ILifetimeScope
    {
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly List<Func<UniTask>> releases = new List<Func<UniTask>>();
        private readonly List<LifetimeScope> children = new List<LifetimeScope>();
        private readonly LifetimeScope parent;
        private UniTaskCompletionSource done;

        public CancellationToken Token { get; }
        public bool IsDisposed => done != null;
        public string Name { get; }
        public int ChildCount => children.Count;

        public LifetimeScope(string name) : this(name, null) { }

        private LifetimeScope(string name, LifetimeScope parent)
        {
            Name = name;
            Token = cancellation.Token;
            this.parent = parent;
        }

        public ILifetimeScope CreateChild(string name)
        {
            CheckOpen();
            var child = new LifetimeScope(name, this);
            children.Add(child);
            return child;
        }

        public void Register(Func<UniTask> cleanup)
        {
            CheckOpen();
            releases.Add(cleanup ?? throw new ArgumentNullException(nameof(cleanup)));
        }

        public T Track<T>(T target) where T : IDisposable
        {
            if (target is null)
            {
                throw new ArgumentNullException(nameof(target));
            }
            if (IsDisposed) { target.Dispose(); throw new ObjectDisposedException(Name); }
            Register(() => { target.Dispose(); return UniTask.CompletedTask; });
            return target;
        }

        public UniTask DisposeAsync()
        {
            if (done == null)
            {
                done = new UniTaskCompletionSource();
                CleanupAsync().Forget();
            }
            return done.Task;
        }

        internal void CancelPending()
        {
            cancellation.Cancel();
        }

        private void CheckOpen()
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(Name);
            }
        }

        private async UniTask CleanupAsync()
        {
            var errors = new List<Exception>();
            var pending = children.ToArray();
            try { cancellation.Cancel(); } catch (Exception e) { errors.Add(e); }
            for (int i = pending.Length - 1; i >= 0; --i)
            {
                try { await pending[i].DisposeAsync(); } catch (Exception e) { errors.Add(e); }
            }
            for (int i = releases.Count - 1; i >= 0; --i)
            {
                try { await releases[i](); } catch (Exception e) { errors.Add(e); }
            }
            releases.Clear();
            parent?.children.Remove(this);
            cancellation.Dispose();
            if (errors.Count > 0)
            {
                done.TrySetException(new AggregateException(Name, errors));
            }
            else
            {
                done.TrySetResult();
            }
        }
    }

    public static class ScopedTasks
    {
        public static UniTask Run(this ILifetimeScope scope, Func<CancellationToken, UniTask> work, TimeSpan timeout)
        {
            if (scope.IsDisposed)
            {
                throw new ObjectDisposedException(nameof(scope));
            }
            var result = new UniTaskCompletionSource();
            scope.Register(async () =>
            {
                try { await result.Task; }
                catch (OperationCanceledException) when (scope.Token.IsCancellationRequested) { }
            });
            Execute(scope.Token, work, timeout, result).Forget();
            return result.Task;
        }

        private static async UniTask Execute(CancellationToken parent, Func<CancellationToken,UniTask> work,
            TimeSpan timeout, UniTaskCompletionSource result)
        {
            try
            {
                using var source = CancellationTokenSource.CreateLinkedTokenSource(parent);
                source.CancelAfter(timeout);
                await work(source.Token);
                source.Token.ThrowIfCancellationRequested();
                result.TrySetResult();
            }
            catch (OperationCanceledException e) { result.TrySetCanceled(e.CancellationToken); }
            catch (Exception e) { result.TrySetException(e); }
        }
    }
}
