using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 服务、子作用域和普通资源的唯一所有者。服务按依赖顺序启动，关闭时先处理子作用域，再逆序停止和释放服务，最后释放资源。
    /// 作用域只能在拥有线程上使用，并且只能启动一次；启动完成前不得调用 DisposeAsync，宿主需先取消并等待启动收敛。</summary>
    public sealed class FrameworkScope : IProjectServices
    {
        private readonly FrameworkServicePlan plan;
        private readonly FrameworkScope parent;
        private readonly LifetimeScope resources;
        private readonly List<FrameworkScope> children = new List<FrameworkScope>();
        private readonly List<IFrameworkService> servicesInOrder = new List<IFrameworkService>();
        private readonly List<IFrameworkService> startedServices = new List<IFrameworkService>();
        private readonly Dictionary<Type, IFrameworkService> servicesByContract =
            new Dictionary<Type, IFrameworkService>();
        private UniTaskCompletionSource shutdown;

        /// <summary>
        /// 当前生命周期状态。作用域关闭后为 Stopped，启动失败并完成回收后为 Faulted。
        /// </summary>
        public FrameworkScopeState State { get; private set; }

        /// <summary>
        /// 本作用域是否正在运行。
        /// </summary>
        public bool IsStarted => State == FrameworkScopeState.Started;

        /// <summary>
        /// 本作用域拥有的资源生命周期视图，用于需要创建资源子作用域的组件。
        /// 该视图由本作用域统一释放，调用方不能直接释放根视图。
        /// </summary>
        public ILifetimeScope Resources => resources;

        /// <summary>
        /// 创建一个尚未启动的作用域。子作用域只能在其父作用域已启动后创建，并且不能声明父作用域已有的服务契约。
        /// 名称无效、计划为 null、父作用域未运行、缺少父作用域依赖或发生契约遮蔽时抛出异常。
        /// </summary>
        public FrameworkScope(string name, FrameworkServicePlan plan, FrameworkScope parent = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Scope name must not be empty.", nameof(name));
            }

            this.plan = plan ?? throw new ArgumentNullException(nameof(plan));
            this.parent = parent;
            resources = new LifetimeScope(name);
            if (parent != null && !parent.IsStarted)
            {
                throw new InvalidOperationException("Parent scope must be started before creating a child scope.");
            }

            ValidateComposition();
            parent?.Attach(this);
        }

        T IProjectServices.Resolve<T>()
        {
            if (State != FrameworkScopeState.Started)
            {
                throw new InvalidOperationException("Project services can only be resolved while the scope is running.");
            }
            if (!servicesByContract.TryGetValue(typeof(T), out IFrameworkService service))
            {
                throw new InvalidOperationException("Service " + typeof(T).FullName + " is not registered in this scope.");
            }
            if (!(service is T typed))
            {
                throw new InvalidOperationException("Service " + typeof(T).FullName + " does not implement the requested contract.");
            }
            return typed;
        }

        /// <summary>
        /// 按计划创建并启动服务。启动失败或取消时完成全部已取得对象的回收，并把作用域标记为 Faulted。
        /// </summary>
        public async UniTask StartAsync(CancellationToken cancellationToken)
        {
            if (State != FrameworkScopeState.NotStarted)
            {
                throw new InvalidOperationException("Scope can only be started once. Current state: " + State);
            }

            if (parent != null && !parent.IsStarted)
            {
                throw new InvalidOperationException("Parent scope must be running before starting a child scope.");
            }

            State = FrameworkScopeState.Starting;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                ConstructServices();
                await StartServicesAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                State = FrameworkScopeState.Started;
            }
            catch (Exception exception)
            {
                List<Exception> cleanupErrors = await CleanupAsync();
                State = FrameworkScopeState.Faulted;
                DetachFromParent();
                if (cleanupErrors.Count == 0)
                {
                    throw;
                }

                List<Exception> errors = new List<Exception>(cleanupErrors.Count + 1) { exception };
                errors.AddRange(cleanupErrors);
                throw new AggregateException("Scope startup failed and cleanup failed.", errors);
            }
        }

        /// <summary>
        /// 关闭子作用域、服务和资源。可重复调用；调用方等待返回的任务直至全部清理尝试完成，清理失败时任务以 AggregateException 结束。
        /// </summary>
        public UniTask DisposeAsync()
        {
            if (shutdown != null)
            {
                return shutdown.Task;
            }

            if (State == FrameworkScopeState.Starting)
            {
                throw new InvalidOperationException("Scope cannot be disposed while it is starting.");
            }

            shutdown = new UniTaskCompletionSource();
            if (State == FrameworkScopeState.Faulted)
            {
                State = FrameworkScopeState.Stopped;
                DetachFromParent();
                shutdown.TrySetResult();
                return shutdown.Task;
            }

            DisposeCore().Forget();
            return shutdown.Task;
        }

        /// <summary>
        /// 按服务启动顺序驱动本作用域内实现了 <see cref="IFrameworkUpdatable"/> 的服务。只在作用域运行时调用；子作用域由创建者决定驱动时机。
        /// </summary>
        public void Update(float deltaTime)
        {
            if (State != FrameworkScopeState.Started)
            {
                return;
            }

            for (int i = 0; i < servicesInOrder.Count; i++)
            {
                if (servicesInOrder[i] is IFrameworkUpdatable updatable)
                {
                    updatable.Update(deltaTime);
                }
            }
        }

        /// <summary>
        /// 按服务启动顺序驱动本作用域内实现了 <see cref="IFrameworkFixedUpdatable"/> 的服务。只在作用域运行时调用；子作用域由创建者决定驱动时机。
        /// </summary>
        public void FixedUpdate(float fixedDeltaTime)
        {
            if (State != FrameworkScopeState.Started)
            {
                return;
            }

            for (int i = 0; i < servicesInOrder.Count; i++)
            {
                if (servicesInOrder[i] is IFrameworkFixedUpdatable updatable)
                {
                    updatable.FixedUpdate(fixedDeltaTime);
                }
            }
        }

        /// <summary>
        /// 按服务启动顺序驱动本作用域内实现了 <see cref="IFrameworkLateUpdatable"/> 的服务。只在作用域运行时调用；子作用域由创建者决定驱动时机。
        /// </summary>
        public void LateUpdate(float deltaTime)
        {
            if (State != FrameworkScopeState.Started)
            {
                return;
            }

            for (int i = 0; i < servicesInOrder.Count; i++)
            {
                if (servicesInOrder[i] is IFrameworkLateUpdatable updatable)
                {
                    updatable.LateUpdate(deltaTime);
                }
            }
        }

        /// <summary>
        /// 登记一个随作用域关闭而执行的清理回调。回调按登记顺序的逆序执行，并在服务停止、释放之后运行。
        /// </summary>
        public void RegisterCleanup(Func<UniTask> cleanup)
        {
            resources.Register(cleanup);
        }

        /// <summary>
        /// 让作用域拥有一个可释放对象；对象会在服务和作用域资源清理阶段按逆序释放。
        /// </summary>
        public T Track<T>(T target) where T : IDisposable
        {
            return resources.Track(target);
        }

        internal bool ProvidesContract(Type contract)
        {
            if (plan.ProvidesContract(contract))
            {
                return true;
            }

            return parent != null && parent.ProvidesContract(contract);
        }

        private void Attach(FrameworkScope child)
        {
            if (State != FrameworkScopeState.Started)
            {
                throw new InvalidOperationException("Only a running scope can own a child scope.");
            }

            children.Add(child);
        }

        private void DetachFromParent()
        {
            parent?.Detach(this);
        }

        private void Detach(FrameworkScope child)
        {
            children.Remove(child);
        }

        private void ValidateComposition()
        {
            List<string> issues = new List<string>();
            ValidateParentConflicts(issues);
            ValidateRequirements(issues);
            ValidateDependencies(issues);
            if (issues.Count > 0)
            {
                throw new FrameworkCompositionException(issues);
            }
        }

        private void ValidateParentConflicts(List<string> issues)
        {
            if (parent == null)
            {
                return;
            }

            foreach (FrameworkServiceRegistration registration in plan.Registrations)
            {
                if (parent.ProvidesContract(registration.Contract))
                {
                    issues.Add("Service contract " + registration.Contract.FullName + " from module " +
                        registration.ModuleName + " is already provided by a parent scope.");
                }
            }
        }

        private void ValidateRequirements(List<string> issues)
        {
            foreach (FrameworkServiceRequirement requirement in plan.Requirements)
            {
                if (plan.ProvidesContract(requirement.Contract) || ProvidesFromParent(requirement.Contract))
                {
                    continue;
                }

                issues.Add("Required service " + requirement.Contract.FullName +
                    " is not registered (required by " + requirement.Source + ").");
            }
        }

        private void ValidateDependencies(List<string> issues)
        {
            foreach (FrameworkServiceRegistration registration in plan.Registrations)
            {
                foreach (Type dependency in registration.DependencyTypes)
                {
                    if (plan.ProvidesContract(dependency) || ProvidesFromParent(dependency))
                    {
                        continue;
                    }

                    issues.Add("Service " + registration.Contract.FullName + " registered by " +
                        registration.ModuleName + " requires " + dependency.FullName +
                        ", but no provider is registered.");
                }
            }
        }

        private bool ProvidesFromParent(Type contract)
        {
            return parent != null && parent.ProvidesContract(contract);
        }

        private void ConstructServices()
        {
            foreach (FrameworkServiceRegistration registration in plan.Registrations)
            {
                IFrameworkService service = registration.Create(ResolveDependencies(registration));
                if (service == null)
                {
                    throw new InvalidOperationException("Service factory for " + registration.Contract.FullName +
                        " returned null (module " + registration.ModuleName + ").");
                }

                servicesByContract.Add(registration.Contract, service);
                servicesInOrder.Add(service);
            }
        }

        private object[] ResolveDependencies(FrameworkServiceRegistration registration)
        {
            object[] values = new object[registration.DependencyTypes.Count];
            for (int i = 0; i < values.Length; i++)
            {
                Type dependency = registration.DependencyTypes[i];
                if (!TryResolve(dependency, out IFrameworkService service))
                {
                    throw new InvalidOperationException("Service " + registration.Contract.FullName +
                        " requires " + dependency.FullName + " before it is available (module " +
                        registration.ModuleName + ").");
                }

                values[i] = service;
            }

            return values;
        }

        private bool TryResolve(Type contract, out IFrameworkService service)
        {
            if (servicesByContract.TryGetValue(contract, out service))
            {
                return true;
            }

            if (parent != null)
            {
                return parent.TryResolve(contract, out service);
            }

            service = null;
            return false;
        }

        private async UniTask StartServicesAsync(CancellationToken cancellationToken)
        {
            foreach (IFrameworkService service in servicesInOrder)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await service.StartAsync(cancellationToken);
                startedServices.Add(service);
            }
        }

        private async UniTask<List<Exception>> CleanupAsync()
        {
            List<Exception> errors = new List<Exception>();
            CancelResources(errors);
            await StopServicesAsync(errors);
            await DisposeServicesAsync(errors);
            await DisposeResourcesAsync(errors);
            return errors;
        }

        private async UniTask DisposeCore()
        {
            State = FrameworkScopeState.Stopping;
            List<Exception> errors = new List<Exception>();
            CancelResources(errors);
            try
            {
                await DisposeChildrenAsync(errors);
                await StopServicesAsync(errors);
                await DisposeServicesAsync(errors);
                await DisposeResourcesAsync(errors);
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }

            State = FrameworkScopeState.Stopped;
            DetachFromParent();
            if (errors.Count > 0)
            {
                shutdown.TrySetException(new AggregateException("Scope shutdown failed.", errors));
                return;
            }

            shutdown.TrySetResult();
        }

        private void CancelResources(List<Exception> errors)
        {
            try
            {
                resources.CancelPending();
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        private async UniTask DisposeChildrenAsync(List<Exception> errors)
        {
            FrameworkScope[] snapshot = children.ToArray();
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                try
                {
                    await snapshot[i].DisposeAsync();
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }

            children.Clear();
        }

        private async UniTask StopServicesAsync(List<Exception> errors)
        {
            for (int i = startedServices.Count - 1; i >= 0; i--)
            {
                try
                {
                    await startedServices[i].StopAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }

            startedServices.Clear();
        }

        private async UniTask DisposeServicesAsync(List<Exception> errors)
        {
            for (int i = servicesInOrder.Count - 1; i >= 0; i--)
            {
                try
                {
                    await servicesInOrder[i].DisposeAsync();
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }

            servicesInOrder.Clear();
            servicesByContract.Clear();
        }

        private async UniTask DisposeResourcesAsync(List<Exception> errors)
        {
            try
            {
                await resources.DisposeAsync();
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }
    }
}
