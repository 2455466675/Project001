using System;
using System.Collections.Generic;
using System.Threading;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class FrameworkFlowTests
    {
        [Test]
        public void StartProject_RequiresStartedFramework()
        {
            var calls = new List<string>();
            var setup = new FrameworkBootstrapSetup { };
            using var fixture = new BootstrapFixture(setup);

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(calls, Is.Empty);

            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Services_PrepareContent_AndReleaseInReverse()
        {
            var calls = new List<string>();
            var content = new RecordingContentService(calls);
            var codeLoader = new RecordingCodeLoader(calls);
            var projectService = new RecordingService(calls, "ProjectService");
            var projectModule = new TestModule("project-service",
                services => services.AddInstance<IProjectService>(projectService));
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup
            {
                Content = content,
                CodeLoader = codeLoader,
                ProjectModules = new[] { projectModule },
            });
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "Content.Start", "CodeLoader.Start",
                "ProjectService.Start",
                "Content.Prepare",
                "ProjectService.Stop", "ProjectService.Dispose",
                "CodeLoader.Stop", "Content.Stop",
                "CodeLoader.Dispose", "Content.Dispose",
            }));
        }

        [Test]
        public void AotCodeLoader_ReturnsConfiguredFlowFactory()
        {
            var calls = new List<string>();
            var factory = new RecordingFlowFactory(calls, new RecordingFlow(calls));
            IFrameworkCodeLoader loader = new AotCodeLoader(() => factory);

            IGameFlowFactory loaded = loader.LoadAsync<IGameFlowFactory>(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(loaded, Is.SameAs(factory));
        }

        [Test]
        public void PrepareContent_RequiresProjectScope_AndOnlyRunsOnce()
        {
            var calls = new List<string>();
            var content = new RecordingContentService(calls);
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup { Content = content });
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(calls, Does.Not.Contain("Content.Prepare"));

            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(calls, Is.EqualTo(new[] { "Content.Start", "Content.Prepare" }));
        }

        [Test]
        public void StartFlow_RequiresPreparedContent()
        {
            var calls = new List<string>();
            var factory = new RecordingFlowFactory(calls, new RecordingFlow(calls));
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup {});
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.StartFlowAsync(factory, CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(calls, Does.Not.Contain("Factory.Flow"));

            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartFlowAsync(factory, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(calls, Does.Contain("Factory.Flow"));
            Assert.That(calls, Does.Contain("Flow.Start"));
        }

        [Test]
        public void Bootstrap_WithoutContentOrCodeLoader_SkipsOptionalStages()
        {
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup());

            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(fixture.Bootstrap.CodeLoader, Is.Null);
            Assert.That(fixture.Bootstrap.Scope.IsStarted, Is.True);
            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();
            Assert.That(fixture.Bootstrap.Scope.State, Is.EqualTo(FrameworkScopeState.Stopped));
        }

        [Test]
        public void ContentPrepareFailure_SkipsCodeLoadingAndFlowStart()
        {
            var calls = new List<string>();
            var content = new RecordingContentService(calls)
            {
                PrepareException = new InvalidOperationException("content unavailable"),
            };
            var factory = new RecordingFlowFactory(calls, new RecordingFlow(calls));
            var codeLoader = new RecordingCodeLoader(calls, factory);
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup
            {
                Content = content,
                CodeLoader = codeLoader,
            });
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(calls, Does.Contain("Content.Prepare"));
            Assert.That(calls, Does.Not.Contain("CodeLoader.Load"));
            Assert.That(calls, Does.Not.Contain("Factory.Flow"));
            Assert.That(calls, Does.Not.Contain("Flow.Start"));
        }

        // 该用例同时验证关闭顺序、资源释放和重复关闭，拆开后会失去同一条调用记录链。
        [Test]
        public void Stop_StopsFlowBeforeProjectAndApplicationServices_AndIsIdempotent()
        {
            var calls = new List<string>();
            var appService = new RecordingService(calls, "AppService");
            var projectService = new RecordingService(calls, "ProjectService");
            var appModule = new TestModule("application-service",
                services => services.AddInstance<IApplicationService>(appService));
            var projectModule = new TestModule("project-service",
                services => services.AddInstance<IProjectService>(projectService));
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup
            {
                ProjectModules = new[] { appModule, projectModule },
            });
            var flow = new RecordingFlow(calls, () => !fixture.Bootstrap.Scope.Resources.IsDisposed,
                () => fixture.Bootstrap.Scope.IsStarted);
            var factory = new RecordingFlowFactory(calls, flow);
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartFlowAsync(factory, CancellationToken.None).GetAwaiter().GetResult();

            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();
            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();

            Assert.That(flow.StartedWithRunningFramework, Is.True);
            Assert.That(flow.StopSawLiveRoot, Is.True);
            Assert.That(fixture.Bootstrap.Scope.Resources.IsDisposed, Is.True);
            Assert.That(calls, Is.EqualTo(new[]
            {
                "AppService.Start",
                "ProjectService.Start",
                "Factory.Flow", "Flow.Start",
                "Flow.Stop",
                "ProjectService.Stop", "AppService.Stop",
                "ProjectService.Dispose", "AppService.Dispose",
            }));
        }

        [Test]
        public void StartProject_UpdatesApplicationAndProjectScopes()
        {
            var calls = new List<string>();
            var appService = new RecordingService(calls, "App");
            var projectService = new RecordingService(calls, "Project");
            var appModule = new TestModule("application-update",
                services => services.AddInstance<IApplicationService>(appService));
            var projectModule = new TestModule("project-update",
                services => services.AddInstance<IProjectService>(projectService));
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup
            {
                ProjectModules = new[] { appModule, projectModule },
            });
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            calls.Clear();

            fixture.Bootstrap.Tick(0.5f, 0.5f);
            fixture.Bootstrap.TickFixed(0.25f);
            fixture.Bootstrap.TickLate();

            Assert.That(calls, Is.EqualTo(new[]
            {
                "App.Update", "Project.Update",
                "App.FixedUpdate", "Project.FixedUpdate",
                "App.LateUpdate", "Project.LateUpdate",
            }));
        }

        [Test]
        public void StartFlow_ProjectServicesResolveProjectContractsOnly()
        {
            var calls = new List<string>();
            var projectService = new RecordingService(calls, "ProjectService");
            var projectModule = new TestModule("project-service",
                services => services.AddInstance<IProjectService>(projectService));
            var factory = new RecordingFlowFactory(calls, new RecordingFlow(calls));
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup
            {
                ProjectModules = new[] { projectModule },
            });
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartFlowAsync(factory, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(factory.Services, Is.Not.Null);
            Assert.That(factory.Services.Resolve<IProjectService>(), Is.SameAs(projectService));
            Assert.Throws<InvalidOperationException>(() => factory.Services.Resolve<IFrameworkLogger>());
        }

        [Test]
        public void Stop_ReleasesFlowWhenItsStartFailsPartially()
        {
            var calls = new List<string>();
            using var fixture = new BootstrapFixture(new FrameworkBootstrapSetup {});
            var flow = new RecordingFlow(calls, runtimeIsStarted: () => fixture.Bootstrap.Scope.IsStarted, failOnStart: true);
            var factory = new RecordingFlowFactory(calls, flow);
            fixture.Bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
            fixture.Bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Bootstrap.StartFlowAsync(factory, CancellationToken.None).GetAwaiter().GetResult());
            fixture.Bootstrap.StopAsync().GetAwaiter().GetResult();

            Assert.That(calls, Is.EqualTo(new[] { "Factory.Flow", "Flow.Start", "Flow.Stop" }));
        }
    }
}
