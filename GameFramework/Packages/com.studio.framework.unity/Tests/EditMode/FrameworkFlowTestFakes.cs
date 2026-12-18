using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using UnityEngine;

namespace Framework.Tests
{
    internal sealed class BootstrapFixture : IDisposable
    {
        private readonly string directory = Path.Combine(Path.GetTempPath(), "Framework.Flow." + Guid.NewGuid().ToString("N"));
        private readonly FrameworkOptions options;

        public FrameworkBootstrap Bootstrap { get; }

        public BootstrapFixture(params IFrameworkModule[] modules)
            : this(new FrameworkBootstrapSetup { ProjectModules = modules })
        {
        }

        public BootstrapFixture(FrameworkBootstrapSetup setup)
        {
            setup.Platform ??= new TestPlatform(directory);
            setup.Logger ??= new SilentLogger();
            setup.Storage ??= new LocalFileStorage(Path.Combine(directory, "Storage"));
            setup.AssetService ??= new AssetService(new LocalAssetProvider());
            options = ScriptableObject.CreateInstance<FrameworkOptions>();
            options.dataFolder = "TestData";
            Bootstrap = new FrameworkBootstrap(options, setup);
        }

        public void Dispose()
        {
            Bootstrap.StopAsync().GetAwaiter().GetResult();
            UnityEngine.Object.DestroyImmediate(options);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    internal sealed class SilentLogger : FrameworkService, IFrameworkLogger
    {
        public void Info(string message) { }

        public void Warning(string message) { }

        public void Error(string message) { }

        public void Exception(Exception exception, string message = null) { }
    }

    internal sealed class RecordingFlow : IGameFlow
    {
        private readonly List<string> calls;
        private readonly Func<bool> rootIsAlive;
        private readonly Func<bool> runtimeIsStarted;
        private readonly bool failOnStart;

        public bool StartedWithRunningFramework { get; private set; }
        public bool StopSawLiveRoot { get; private set; }

        public RecordingFlow(List<string> calls, Func<bool> rootIsAlive = null,
            Func<bool> runtimeIsStarted = null, bool failOnStart = false)
        {
            this.calls = calls;
            this.rootIsAlive = rootIsAlive;
            this.runtimeIsStarted = runtimeIsStarted;
            this.failOnStart = failOnStart;
        }

        public UniTask StartAsync(IGameContext context, CancellationToken token)
        {
            calls.Add("Flow.Start");
            StartedWithRunningFramework = runtimeIsStarted != null && runtimeIsStarted();
            if (failOnStart)
            {
                throw new InvalidOperationException("partial flow start");
            }
            return UniTask.CompletedTask;
        }

        public UniTask StopAsync()
        {
            calls.Add("Flow.Stop");
            StopSawLiveRoot = rootIsAlive == null || rootIsAlive();
            return UniTask.CompletedTask;
        }
    }

    internal interface IApplicationService
    {
    }

    internal interface IProjectService
    {
    }

    internal sealed class RecordingService : FrameworkService, IApplicationService, IProjectService,
        IFrameworkUpdatable, IFrameworkFixedUpdatable, IFrameworkLateUpdatable
    {
        private readonly List<string> calls;
        private readonly string name;

        public RecordingService(List<string> calls, string name = "Service")
        {
            this.calls = calls ?? throw new ArgumentNullException(nameof(calls));
            this.name = name ?? throw new ArgumentNullException(nameof(name));
        }

        void IFrameworkUpdatable.Update(float deltaTime)
        {
            calls.Add(name + ".Update");
        }

        void IFrameworkFixedUpdatable.FixedUpdate(float fixedDeltaTime)
        {
            calls.Add(name + ".FixedUpdate");
        }

        void IFrameworkLateUpdatable.LateUpdate(float deltaTime)
        {
            calls.Add(name + ".LateUpdate");
        }

        public override UniTask StartAsync(CancellationToken cancellationToken)
        {
            calls.Add(name + ".Start");
            return UniTask.CompletedTask;
        }

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            calls.Add(name + ".Stop");
            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            calls.Add(name + ".Dispose");
            return UniTask.CompletedTask;
        }
    }

    internal sealed class RecordingFlowFactory : IGameFlowFactory
    {
        private readonly List<string> calls;
        private readonly IGameFlow flow;

        public IProjectServices Services { get; private set; }

        public RecordingFlowFactory(List<string> calls, IGameFlow flow)
        {
            this.calls = calls ?? throw new ArgumentNullException(nameof(calls));
            this.flow = flow ?? throw new ArgumentNullException(nameof(flow));
        }

        IGameFlow IGameFlowFactory.CreateFlow(IGameContext context, IProjectServices services)
        {
            calls.Add("Factory.Flow");
            Services = services;
            return flow;
        }
    }

    internal sealed class RecordingContentService : FrameworkService, IFrameworkContentService
    {
        private readonly List<string> calls;

        public Exception PrepareException { get; set; }

        public RecordingContentService(List<string> calls) => this.calls = calls ?? throw new ArgumentNullException(nameof(calls));

        UniTask IFrameworkContentService.PrepareAsync(CancellationToken cancellationToken)
        {
            calls.Add("Content.Prepare");
            if (PrepareException != null)
            {
                throw PrepareException;
            }
            return UniTask.CompletedTask;
        }

        public override UniTask StartAsync(CancellationToken cancellationToken)
        {
            calls.Add("Content.Start");
            return UniTask.CompletedTask;
        }

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            calls.Add("Content.Stop");
            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            calls.Add("Content.Dispose");
            return UniTask.CompletedTask;
        }
    }

    internal sealed class RecordingCodeLoader : FrameworkService, IFrameworkCodeLoader
    {
        private readonly List<string> calls;
        private readonly IGameFlowFactory factory;

        public RecordingCodeLoader(List<string> calls, IGameFlowFactory factory = null)
        {
            this.calls = calls ?? throw new ArgumentNullException(nameof(calls));
            this.factory = factory;
        }

        UniTask<T> IFrameworkCodeLoader.LoadAsync<T>(CancellationToken cancellationToken)
        {
            calls.Add("CodeLoader.Load");
            cancellationToken.ThrowIfCancellationRequested();
            if (factory == null || !(factory is T typed))
            {
                throw new InvalidOperationException("No flow factory configured for " + typeof(T).FullName + ".");
            }
            return UniTask.FromResult(typed);
        }

        public override UniTask StartAsync(CancellationToken cancellationToken)
        {
            calls.Add("CodeLoader.Start");
            return UniTask.CompletedTask;
        }

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            calls.Add("CodeLoader.Stop");
            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            calls.Add("CodeLoader.Dispose");
            return UniTask.CompletedTask;
        }
    }

    internal sealed class TestPlatform : IPlatformService
    {
        public string Name => "Test";
        public string DataDirectory { get; }
        public bool Online => false;

        public TestPlatform(string directory) => DataDirectory = directory;
    }
}
