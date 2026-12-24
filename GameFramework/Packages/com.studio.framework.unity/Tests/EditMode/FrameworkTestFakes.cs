using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;

namespace Framework.Tests
{
    internal interface IAlpha
    {
    }

    internal interface IBeta
    {
    }

    internal interface IGamma
    {
    }

    internal sealed class ProbeService : FrameworkService, IAlpha, IBeta, IGamma, IFrameworkUpdatable,
        IFrameworkFixedUpdatable, IFrameworkLateUpdatable
    {
        private readonly string name;
        private readonly List<string> calls;

        public Exception StartException { get; set; }
        public Exception StopException { get; set; }
        public Exception DisposeException { get; set; }
        public CancellationToken ResourceToken { get; set; }
        public bool ResourceTokenCanceledOnStop { get; private set; }

        public ProbeService(List<string> calls, string name)
        {
            this.calls = calls ?? throw new ArgumentNullException(nameof(calls));
            this.name = name ?? throw new ArgumentNullException(nameof(name));
            calls.Add(name + ".Create");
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
            if (StartException != null)
            {
                throw StartException;
            }

            return UniTask.CompletedTask;
        }

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            calls.Add(name + ".Stop");
            ResourceTokenCanceledOnStop = ResourceToken.IsCancellationRequested;
            if (StopException != null)
            {
                throw StopException;
            }

            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            calls.Add(name + ".Dispose");
            if (DisposeException != null)
            {
                throw DisposeException;
            }

            return UniTask.CompletedTask;
        }
    }

    internal sealed class TestModule : IFrameworkModule
    {
        private readonly string name;
        private readonly Action<FrameworkServiceCollection> register;

        string IFrameworkModule.Name => name;

        public TestModule(string name, Action<FrameworkServiceCollection> register)
        {
            this.name = name ?? throw new ArgumentNullException(nameof(name));
            this.register = register ?? throw new ArgumentNullException(nameof(register));
        }

        void IFrameworkModule.Register(FrameworkServiceCollection services)
        {
            register(services);
        }
    }
}
