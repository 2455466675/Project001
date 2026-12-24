using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    public sealed class UnityJson : ISerializer
    {
        public string Encode<T>(T value) => JsonUtility.ToJson(value);

        public T Decode<T>(string json) => JsonUtility.FromJson<T>(json);
    }

    public sealed class LocalPlatform : IPlatformService
    {
        public string Name => Application.platform.ToString();
        public string DataDirectory => Application.persistentDataPath;
        public bool Online => false;
    }

    public sealed class FrameworkBootstrap : IGameContext
    {
        private sealed class ApplicationModule : IFrameworkModule
        {
            private readonly FrameworkBootstrap host;

            string IFrameworkModule.Name => "Application";

            public ApplicationModule(FrameworkBootstrap host)
            {
                this.host = host ?? throw new ArgumentNullException(nameof(host));
            }

            void IFrameworkModule.Register(FrameworkServiceCollection services)
            {
                services.AddInstance<IFrameworkLogger>(host.Logger);
                services.AddInstance<IFrameworkStorage>(host.Storage);
                if (host.content != null)
                {
                    services.AddInstance<IFrameworkContentService>(host.content, typeof(IFrameworkLogger));
                }
                services.AddInstance<IAssetService>(host.Assets, ResourceDependencies());
                if (host.codeLoader != null)
                {
                    services.AddInstance<IFrameworkCodeLoader>(host.codeLoader, LoaderDependencies());
                }
            }

            private Type[] ResourceDependencies()
            {
                List<Type> dependencies = new List<Type>();
                if (host.content != null)
                {
                    dependencies.Add(typeof(IFrameworkContentService));
                }
                return dependencies.ToArray();
            }

            private Type[] LoaderDependencies()
            {
                return new[] { typeof(IFrameworkLogger), typeof(IAssetService) };
            }
        }

        private static T ResolveOptionalLifecycle<T>(T service, string role) where T : class
        {
            if (service != null && service is not IFrameworkService)
            {
                throw new ArgumentException(role + " must also implement IFrameworkService.");
            }
            return service;
        }

        IFrameworkLogger IGameContext.Logger => Logger;
        IFrameworkEventBus IGameContext.Events => Events;
        IFrameworkStorage IGameContext.Storage => Storage;
        IAssetService IGameContext.Assets => Assets;

        public readonly UnityJson Json = new UnityJson();
        public readonly Scheduler Game, UI, Real, Fixed;
        public readonly FrameworkOptions Options;
        public readonly FrameworkEventBus Events;
        public readonly IAssetService Assets;
        public readonly IFrameworkStorage Storage;
        public readonly IFrameworkLogger Logger;
        public readonly IPlatformService Platform;
        private readonly IFrameworkContentService content;
        private readonly IFrameworkCodeLoader codeLoader;
        private IEnumerable<IFrameworkModule> projectModules;
        private UniTaskCompletionSource stopped;
        private IGameFlow flow;
        private FrameworkScope projectScope;
        private FrameworkScope scope;
        private bool contentPrepared;

        /// <summary>
        /// 应用作用域，拥有宿主服务、子作用域和共享资源。
        /// </summary>
        public FrameworkScope Scope => scope;

        /// <summary>
        /// 默认启动流程使用的代码加载服务。未配置代码加载时为空。
        /// </summary>
        public IFrameworkCodeLoader CodeLoader => codeLoader;

        /// <summary>
        /// 创建应用宿主。setup 提供平台、日志、存储、资源服务、可选的内容和代码加载服务以及项目模块；
        /// 未提供的日志、存储和资源服务使用本地默认实现，未配置的内容与代码加载阶段直接跳过。
        /// 宿主构造完成后由调用方依次启动应用服务、项目服务、内容阶段和游戏流程。
        /// 内容、代码加载和日志实现必须同时实现 IFrameworkService。
        /// </summary>
        public FrameworkBootstrap(FrameworkOptions options, FrameworkBootstrapSetup setup = null)
        {
            if (!options)
            {
                throw new ArgumentNullException(nameof(options));
            }

            setup ??= new FrameworkBootstrapSetup();

            IPlatformService platform = setup.Platform ?? new LocalPlatform();
            IFrameworkStorage storage = ResolveOptionalLifecycle(setup.Storage, "Storage") ??
                new LocalFileStorage(Path.Combine(platform.DataDirectory, options.dataFolder));
            IFrameworkLogger logger = ResolveOptionalLifecycle(setup.Logger, "Logger") ?? new UnityFrameworkLogger();
            IFrameworkContentService content = ResolveOptionalLifecycle(setup.Content, "Content service");
            IFrameworkCodeLoader codeLoader = ResolveOptionalLifecycle(setup.CodeLoader, "Code loader");
            IAssetService asset = ResolveOptionalLifecycle(setup.AssetService, "Asset service") ??
                new AssetService(new LocalAssetProvider());

            Options = options;
            Platform = platform;
            Storage = storage;
            Logger = logger;
            Assets = asset;
            Events = new FrameworkEventBus(Logger);
            Game = new Scheduler(logger);
            UI = new Scheduler(logger);
            Real = new Scheduler(logger);
            Fixed = new Scheduler(logger);
            this.content = content;
            this.codeLoader = codeLoader;
            projectModules = setup.ProjectModules;
            scope = CreateScope();
        }

        public bool Tick(float deltaTime, float unscaledDeltaTime)
        {
            if (!Scope.IsStarted)
            {
                return false;
            }

            Real.Tick(unscaledDeltaTime);
            UI.Tick(unscaledDeltaTime);
            if (Game.Clock.Paused || Game.Clock.Rate == 0)
            {
                return false;
            }

            Game.Tick(deltaTime);
            Scope.Update(Game.Clock.Delta);
            projectScope?.Update(Game.Clock.Delta);
            return Scope.IsStarted;
        }

        public bool TickFixed(float fixedDeltaTime)
        {
            if (!Scope.IsStarted || Game.Clock.Paused || Game.Clock.Rate == 0 ||
                Fixed.Clock.Paused || Fixed.Clock.Rate == 0)
            {
                return false;
            }

            Fixed.Tick(fixedDeltaTime);
            Scope.FixedUpdate(Fixed.Clock.Delta);
            projectScope?.FixedUpdate(Fixed.Clock.Delta);
            return Scope.IsStarted;
        }

        /// <summary>
        /// 以游戏时钟当前增量驱动应用作用域和项目作用域的晚更新。游戏暂停或作用域停止时跳过。
        /// </summary>
        public void TickLate()
        {
            if (!Scope.IsStarted || Game.Clock.Paused || Game.Clock.Rate == 0)
            {
                return;
            }

            Scope.LateUpdate(Game.Clock.Delta);
            projectScope?.LateUpdate(Game.Clock.Delta);
        }

        public UniTask StartAsync(CancellationToken token)
        {
            return Scope.StartAsync(token);
        }

        /// <summary>
        /// 根据 AOT 项目入口创建并启动项目作用域。入口未配置时创建空项目作用域；
        /// 项目作用域必须先于内容准备和流程启动，作用域是应用作用域的子作用域。只能调用一次。
        /// </summary>
        public async UniTask StartProjectAsync(CancellationToken token)
        {
            if (!Scope.IsStarted || stopped != null || projectScope != null || flow != null)
            {
                throw new InvalidOperationException("Project requires a running framework and can only start once.");
            }

            token.ThrowIfCancellationRequested();

            FrameworkScope scope = await CreateProjectScopeAsync(token);
            projectScope = scope;

            token.ThrowIfCancellationRequested();
        }

        /// <summary>
        /// 执行内容准备阶段。必须在应用服务和项目服务均启动后调用一次；
        /// 未配置内容服务时直接完成，配置时阻塞等待内容服务准备就绪。
        /// </summary>
        public async UniTask PrepareContentAsync(CancellationToken token)
        {
            if (!Scope.IsStarted || projectScope == null || !projectScope.IsStarted || stopped != null || contentPrepared)
            {
                throw new InvalidOperationException("Content can only be prepared after project services start and only once.");
            }

            token.ThrowIfCancellationRequested();
            if (content != null)
            {
                await content.PrepareAsync(token);
                token.ThrowIfCancellationRequested();
            }
            contentPrepared = true;
        }

        /// <summary>
        /// 在服务启动和内容准备完成后创建并启动游戏流程。工厂只解析项目作用域服务，
        /// 流程启动失败时保留已创建的流程以供关闭链停止，随后释放项目和应用作用域。
        /// </summary>
        public async UniTask StartFlowAsync(IGameFlowFactory factory, CancellationToken token)
        {
            if (!Scope.IsStarted || projectScope == null || !projectScope.IsStarted || !contentPrepared ||
                stopped != null || flow != null)
            {
                throw new InvalidOperationException("Flow requires running services and prepared content, and can only start once.");
            }
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            token.ThrowIfCancellationRequested();
            IGameFlow gameFlow = factory.CreateFlow(this, projectScope) ??
                throw new InvalidOperationException("Game flow factory returned no game flow.");
            flow = gameFlow;
            Logger.Info("[游戏流程] 启动 " + flow.GetType().FullName);
            await flow.StartAsync(this, token);
            token.ThrowIfCancellationRequested();
        }

        public UniTask StopAsync()
        {
            if (stopped == null)
            {
                stopped = new UniTaskCompletionSource();
                StopCore().Forget();
            }

            return stopped.Task;
        }

        private FrameworkScope CreateScope()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.Require<IFrameworkLogger>();
            builder.Require<IFrameworkStorage>();
            builder.Require<IAssetService>();
            if (content != null)
            {
                builder.Require<IFrameworkContentService>();
            }
            if (codeLoader != null)
            {
                builder.Require<IFrameworkCodeLoader>();
            }
            builder.AddModule(new ApplicationModule(this));
 
            FrameworkScope scope = new FrameworkScope("Application", builder.Build());
            scope.Track(Game);
            scope.Track(UI);
            scope.Track(Real);
            scope.Track(Fixed);
            return scope;
        }

        private async UniTask<FrameworkScope> CreateProjectScopeAsync(CancellationToken token)
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            IEnumerable<IFrameworkModule> modules = projectModules ?? Array.Empty<IFrameworkModule>();  
            foreach (IFrameworkModule module in modules)
            {
                builder.AddModule(module);
            }

            FrameworkScope scope = new FrameworkScope("Project", builder.Build(Scope), Scope);
            await scope.StartAsync(token);
            return scope;
        }

        private async UniTask StopCore()
        {
            var errors = new List<Exception>();
            if (flow != null)
            {
                try { await flow.StopAsync(); } catch (Exception e) { errors.Add(e); }
                flow = null;
            }

            if (Scope.IsStarted)
            {
                Logger.Info("[退出] 释放框架作用域");
            }

            try { await Scope.DisposeAsync(); } catch (Exception e) { errors.Add(e); }
            if (errors.Count == 0)
            {
                stopped.TrySetResult();
            }
            else
            {
                stopped.TrySetException(new AggregateException(errors));
            }
        }
    }
}
