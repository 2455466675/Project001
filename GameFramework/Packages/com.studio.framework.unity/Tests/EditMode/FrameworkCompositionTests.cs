using System;
using System.Collections.Generic;
using System.Threading;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class FrameworkCompositionTests
    {
        private static FrameworkServicePlan Plan(Action<FrameworkServiceCollection> register)
        {
            return new FrameworkCompositionBuilder()
                .AddModule(new TestModule("test", register))
                .Build();
        }

        [Test]
        public void Build_DoesNotCreateServices_AndStartOrdersDependenciesBeforeDependents()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IAlpha, ProbeService, IBeta>(_ => new ProbeService(calls, "alpha"));
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta"));
            });

            Assert.That(calls, Is.Empty);
            FrameworkScope scope = new FrameworkScope("root", plan);
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "beta.Create", "alpha.Create",
                "beta.Start", "alpha.Start",
            }));
            scope.DisposeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Build_WithRegisteredInstances_UsesDeclaredDependenciesForLifecycleOrder()
        {
            List<string> calls = new List<string>();
            ProbeService alpha = new ProbeService(calls, "alpha");
            ProbeService beta = new ProbeService(calls, "beta");
            calls.Clear();
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.AddModule(new TestModule("instances", services =>
            {
                services.AddInstance<IAlpha>(alpha, typeof(IBeta));
                services.AddInstance<IBeta>(beta);
            }));

            FrameworkScope scope = new FrameworkScope("root", builder.Build());
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(calls, Is.EqualTo(new[] { "beta.Start", "alpha.Start" }));

            calls.Clear();
            scope.DisposeAsync().GetAwaiter().GetResult();
            Assert.That(calls, Is.EqualTo(new[]
            {
                "alpha.Stop", "beta.Stop",
                "alpha.Dispose", "beta.Dispose",
            }));
        }

        [Test]
        public void Build_WithoutDependencies_PreservesRegistrationOrder()
        {
            List<string> calls = new List<string>();
            FrameworkServicePlan plan = Plan(services =>
            {
                services.Add<IGamma, ProbeService>(() => new ProbeService(calls, "gamma"));
                services.Add<IBeta, ProbeService>(() => new ProbeService(calls, "beta"));
                services.Add<IAlpha, ProbeService>(() => new ProbeService(calls, "alpha"));
            });

            FrameworkScope scope = new FrameworkScope("root", plan);
            scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "gamma.Create", "beta.Create", "alpha.Create",
                "gamma.Start", "beta.Start", "alpha.Start",
            }));
            scope.DisposeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Build_WhenRequiredContractIsMissing_ReportsIssueBeforeCreatingServices()
        {
            List<string> calls = new List<string>();
            bool factoryCalled = false;
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder()
                .AddModule(new TestModule("missing", services =>
                {
                    services.Add<IAlpha, ProbeService>(() =>
                    {
                        factoryCalled = true;
                        return new ProbeService(calls, "alpha");
                    });
                }))
                .Require<IBeta>();

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(
                () => builder.Build());

            Assert.That(exception.Message, Does.Contain(typeof(IBeta).FullName));
            Assert.That(factoryCalled, Is.False);
        }

        [Test]
        public void Build_WhenContractIsRegisteredTwice_RejectsDuplicateProvider()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.AddModule(new TestModule("duplicate", services =>
            {
                services.Add<IAlpha, ProbeService>(() => new ProbeService(new List<string>(), "first"));
                services.Add<IAlpha, ProbeService>(() => new ProbeService(new List<string>(), "second"));
            }));

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(
                () => builder.Build());

            Assert.That(exception.Message, Does.Contain(typeof(IAlpha).FullName));
            Assert.That(exception.Issues.Count, Is.EqualTo(1));
        }

        [Test]
        public void Build_WhenDependencyIsMissing_RejectsTheComposition()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.AddModule(new TestModule("missing-dependency", services =>
            {
                services.Add<IAlpha, ProbeService, IBeta>(_ => new ProbeService(new List<string>(), "alpha"));
            }));

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(
                () => builder.Build());

            Assert.That(exception.Message, Does.Contain(typeof(IBeta).FullName));
        }

        [Test]
        public void Build_WhenDependenciesFormCycle_ReportsCyclePath()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.AddModule(new TestModule("cycle", services =>
            {
                services.Add<IAlpha, ProbeService, IBeta>(_ => new ProbeService(new List<string>(), "alpha"));
                services.Add<IBeta, ProbeService, IAlpha>(_ => new ProbeService(new List<string>(), "beta"));
            }));

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(
                () => builder.Build());

            Assert.That(exception.Message, Does.Contain("cycle"));
            Assert.That(exception.Message, Does.Contain(typeof(IAlpha).FullName));
            Assert.That(exception.Message, Does.Contain(typeof(IBeta).FullName));
        }

        [Test]
        public void Build_WithParent_ResolvesParentServiceForChildFactory()
        {
            List<string> calls = new List<string>();
            ProbeService betaService = null;
            FrameworkServicePlan rootPlan = new FrameworkCompositionBuilder()
                .AddModule(new TestModule("root", services =>
                {
                    services.Add<IBeta, ProbeService>(() => betaService = new ProbeService(calls, "beta"));
                }))
                .Build();
            FrameworkScope root = new FrameworkScope("root", rootPlan);
            root.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            FrameworkServicePlan childPlan = new FrameworkCompositionBuilder()
                .AddModule(new TestModule("child", services =>
                {
                    services.Add<IAlpha, ProbeService, IBeta>(beta =>
                        new ProbeService(calls, ReferenceEquals(beta, betaService) ? "alpha-parent" : "alpha-other"));
                }))
                .Build(root);
            calls.Clear();
            FrameworkScope child = new FrameworkScope("child", childPlan, root);
            child.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[] { "alpha-parent.Create", "alpha-parent.Start" }));
            child.DisposeAsync().GetAwaiter().GetResult();
            root.DisposeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Build_WithParent_RejectsContractShadowing()
        {
            FrameworkServicePlan rootPlan = Plan(services =>
            {
                services.Add<IBeta, ProbeService>(() => new ProbeService(new List<string>(), "beta"));
            });
            FrameworkScope root = new FrameworkScope("root", rootPlan);
            root.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder();
            builder.AddModule(new TestModule("child", services =>
            {
                services.Add<IBeta, ProbeService>(() => new ProbeService(new List<string>(), "beta"));
            }));

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(
                () => builder.Build(root));

            Assert.That(exception.Message, Does.Contain(typeof(IBeta).FullName));
            root.DisposeAsync().GetAwaiter().GetResult();
        }
    }
}
