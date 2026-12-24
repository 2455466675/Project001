using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class FrameworkScopeTests
    {
        private static FrameworkServicePlan Plan(Action<FrameworkServiceCollection> register)
        {
            return new FrameworkCompositionBuilder()
                .AddModule(new TestModule("test", register))
                .Build();
        }

        [Test]
        public void Start_WhenServiceFails_StopsStartedOnlyAndDisposesAllConstructedServices()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta")
                {
                    StartException = new InvalidOperationException("start failed"),
                });
                services.Add<IGamma, ProbeService>(() => new ProbeService(calls, "gamma"));
            });
            FrameworkScope scope = new FrameworkScope("root", plan);

            Assert.Throws<InvalidOperationException>(
                () => scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Faulted));
            Assert.That(calls, Is.EqualTo(new[]
            {
                "alpha.Create", "beta.Create", "gamma.Create",
                "alpha.Start", "beta.Start",
                "alpha.Stop",
                "gamma.Dispose", "beta.Dispose", "alpha.Dispose",
            }));
            scope.DisposeAsync().GetAwaiter().GetResult();
            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Stopped));
        }

        [Test]
        public void Start_WithCanceledToken_DoesNotCreateOrStartServices()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
            });
            FrameworkScope scope = new FrameworkScope("root", plan);
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            Assert.Throws<OperationCanceledException>(
                () => scope.StartAsync(source.Token).GetAwaiter().GetResult());

            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Faulted));
            Assert.That(calls, Is.Empty);
            source.Dispose();
            scope.DisposeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Dispose_ReleasesServicesBeforeResources_AndIsIdempotent()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta"));
            });
            FrameworkScope scope = new FrameworkScope("root", plan);
            scope.RegisterCleanup(() =>
            {
                calls.Add("resource");
                return UniTask.CompletedTask;
            });
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            calls.Clear();

            scope.DisposeAsync().GetAwaiter().GetResult();
            scope.DisposeAsync().GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "beta.Stop", "alpha.Stop",
                "beta.Dispose", "alpha.Dispose",
                "resource",
            }));
            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Stopped));
        }

        [Test]
        public void Dispose_CancelsResourceTokenBeforeStoppingServices()
        {
            ProbeService probe = null;
            FrameworkScope scope = null;
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() =>
                {
                    probe = new ProbeService(new List<string>(), "probe");
                    probe.ResourceToken = scope.Resources.Token;
                    return probe;
                });
            });
            scope = new FrameworkScope("root", plan);
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            scope.DisposeAsync().GetAwaiter().GetResult();

            Assert.That(probe.ResourceTokenCanceledOnStop, Is.True);
        }

        [Test]
        public void Start_WhenServiceFails_CancelsResourceTokenBeforeCleanup()
        {
            ProbeService probe = null;
            FrameworkScope scope = null;
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() =>
                {
                    probe = new ProbeService(new List<string>(), "probe");
                    probe.ResourceToken = scope.Resources.Token;
                    return probe;
                });
                services.Add<IBeta, ProbeService>(() => new ProbeService(new List<string>(), "failed")
                {
                    StartException = new InvalidOperationException("start failed"),
                });
            });
            scope = new FrameworkScope("root", plan);

            Assert.Throws<InvalidOperationException>(
                () => scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(probe.ResourceTokenCanceledOnStop, Is.True);
            Assert.That(scope.Resources.Token.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Update_DrivesServicesInStartOrder_OnlyWhileStarted()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta"));
            });
            FrameworkScope scope = new FrameworkScope("root", plan);
            scope.Update(0.5f);
            Assert.That(calls, Is.Empty);

            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            calls.Clear();
            scope.Update(0.5f);
            scope.FixedUpdate(0.25f);
            scope.LateUpdate(0.25f);

            Assert.That(calls, Is.EqualTo(new[]
            {
                "alpha.Update", "beta.Update",
                "alpha.FixedUpdate", "beta.FixedUpdate",
                "alpha.LateUpdate", "beta.LateUpdate",
            }));
            scope.DisposeAsync().GetAwaiter().GetResult();
            calls.Clear();
            scope.Update(0.5f);
            Assert.That(calls, Is.Empty);
        }

        [Test]
        public void Dispose_ClosesChildScopeBeforeParentServicesAndResources()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan rootPlan = Plan(services =>
            {
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "root"));
            });
            FrameworkScope root = new FrameworkScope("root", rootPlan);
            root.RegisterCleanup(() =>
            {
                calls.Add("root.Resource");
                return UniTask.CompletedTask;
            });
            root.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            FrameworkServicePlan childPlan = new FrameworkCompositionBuilder()
                .AddModule(new TestModule("child", services =>
                {
                    services.Add<IAlpha, ProbeService, IBeta>(_ => new ProbeService(calls, "child"));
                }))
                .Build(root);
            FrameworkScope child = new FrameworkScope("child", childPlan, root);
            child.RegisterCleanup(() =>
            {
                calls.Add("child.Resource");
                return UniTask.CompletedTask;
            });
            child.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            calls.Clear();

            root.DisposeAsync().GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "child.Stop", "child.Dispose", "child.Resource",
                "root.Stop", "root.Dispose", "root.Resource",
            }));
            Assert.That(child.State, Is.EqualTo(FrameworkScopeState.Stopped));
            Assert.That(root.State, Is.EqualTo(FrameworkScopeState.Stopped));
        }

        [Test]
        public void Dispose_WhenCleanupFails_AttemptsAllCleanupAndAggregatesErrors()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha")
                {
                    StopException = new InvalidOperationException("stop failed"),
                });
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta")
                {
                    DisposeException = new InvalidOperationException("dispose failed"),
                });
            });
            FrameworkScope scope = new FrameworkScope("root", plan);
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            calls.Clear();

            AggregateException exception = Assert.Throws<AggregateException>(
                () => scope.DisposeAsync().GetAwaiter().GetResult());

            Assert.That(exception.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(calls, Is.EqualTo(new[]
            {
                "beta.Stop", "alpha.Stop", "beta.Dispose", "alpha.Dispose",
            }));
            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Stopped));
        }

        [Test]
        public void Start_WhenFactoryFails_DisposesServicesCreatedBeforeIt()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
                services.Add<IBeta, ProbeService>(() =>
                    throw new InvalidOperationException("factory failed"));
            });
            FrameworkScope scope = new FrameworkScope("root", plan);

            Assert.Throws<InvalidOperationException>(
                () => scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(scope.State, Is.EqualTo(FrameworkScopeState.Faulted));
            Assert.That(calls, Is.EqualTo(new[] { "alpha.Create", "alpha.Dispose" }));
        }
    }
}
