using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Framework.Tests
{
    public sealed class FrameworkFoundationTests
    {
        private sealed class RecordingLogger : IFrameworkLogger
        {
            public void Info(string message) { }

            public void Warning(string message) { }

            public void Error(string message) { }

            public void Exception(Exception exception, string message = null) { }
        }

        private sealed class TestPlatform : IPlatformService
        {
            public string Name => "Test";
            public string DataDirectory { get; }
            public bool Online => false;

            public TestPlatform(string directory) => DataDirectory = directory;
        }

        private interface IShutdownProbe
        {
        }

        private sealed class ShutdownProbe : FrameworkService, IShutdownProbe
        {
            private readonly Func<bool> isRootAlive;

            public bool WasRootAliveDuringStop { get; private set; }

            public ShutdownProbe(Func<bool> isRootAlive) => this.isRootAlive = isRootAlive;

            public override UniTask StopAsync(CancellationToken cancellationToken)
            {
                WasRootAliveDuringStop = isRootAlive();
                return UniTask.CompletedTask;
            }
        }

        private sealed class NonLifecycleContent : IFrameworkContentService
        {
            UniTask IFrameworkContentService.PrepareAsync(CancellationToken cancellationToken)
            {
                throw new NotSupportedException("The constructor test does not prepare content.");
            }
        }

        [Test]
        public void LifetimeScope_DisposesChildrenAndRegistrationsInReverseOrder_AndIsIdempotent()
        {
            var calls = new List<string>();
            var root = new LifetimeScope("root");
            var child = root.CreateChild("child");
            root.Register(() => { calls.Add("root-first"); return UniTask.CompletedTask; });
            child.Register(() => { calls.Add("child"); return UniTask.CompletedTask; });
            root.Register(() => { calls.Add("root-last"); return UniTask.CompletedTask; });

            root.DisposeAsync().GetAwaiter().GetResult();
            root.DisposeAsync().GetAwaiter().GetResult();

            // 子作用域依赖父级资源，先关闭所有子作用域，再逆序释放父级注册项。
            Assert.That(calls, Is.EqualTo(new[] { "child", "root-last", "root-first" }));
            Assert.That(root.Token.IsCancellationRequested, Is.True);
            Assert.That(root.IsDisposed, Is.True);
        }

        [Test]
        public void Scheduler_HandlesDelayRepeatPauseAndCancellation()
        {
            var logger = new RecordingLogger();
            var scheduler = new Scheduler(logger);
            int delayed = 0;
            int repeated = 0;
            scheduler.Delay(0.5, () => delayed++);
            var repeat = scheduler.Repeat(0.25, () => repeated++);

            scheduler.Tick(0.25f);
            scheduler.Tick(0.25f);
            scheduler.Clock.Paused = true;
            scheduler.Tick(1f);
            repeat.Dispose();
            scheduler.Clock.Paused = false;
            scheduler.Tick(1f);

            Assert.That(delayed, Is.EqualTo(1));
            Assert.That(repeated, Is.EqualTo(2));
            Assert.That(scheduler.Count, Is.Zero);
            scheduler.Dispose();
        }

        [Test]
        public void Bootstrap_StopsServicesBeforeDisposingScopeResources()
        {
            string directory = Path.Combine(Path.GetTempPath(), "Framework.Bootstrap." + Guid.NewGuid().ToString("N"));
            var options = ScriptableObject.CreateInstance<FrameworkOptions>();
            options.dataFolder = "TestData";
            var platform = new TestPlatform(directory);
            FrameworkBootstrap bootstrap = null;
            var probe = new ShutdownProbe(() => bootstrap != null && !bootstrap.Scope.Resources.IsDisposed);
            var module = new TestModule("shutdown-probe",
                services => services.AddInstance<IShutdownProbe>(probe));
            bootstrap = new FrameworkBootstrap(options, new FrameworkBootstrapSetup
            {
                Platform = platform,
                Logger = new UnityFrameworkLogger(),
                Storage = new LocalFileStorage(Path.Combine(directory, "Storage")),
                AssetService = new AssetService(new LocalAssetProvider()),
                ProjectModules = new[] { module },
            });
            try
            {
                bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
                bootstrap.StopAsync().GetAwaiter().GetResult();

                Assert.That(probe.WasRootAliveDuringStop, Is.True);
                Assert.That(bootstrap.Scope.Resources.IsDisposed, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(options);
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void Bootstrap_WithOnlyPlatform_CreatesDefaultServicesAndSkipsOptionalStages()
        {
            string directory = Path.Combine(Path.GetTempPath(), "Framework.Bootstrap." + Guid.NewGuid().ToString("N"));
            var options = ScriptableObject.CreateInstance<FrameworkOptions>();
            options.dataFolder = "TestData";
            FrameworkBootstrap bootstrap = null;
            try
            {
                bootstrap = new FrameworkBootstrap(options, new FrameworkBootstrapSetup
                {
                    Platform = new TestPlatform(directory),
                });
                bootstrap.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                bootstrap.StartProjectAsync(CancellationToken.None).GetAwaiter().GetResult();
                bootstrap.PrepareContentAsync(CancellationToken.None).GetAwaiter().GetResult();

                Assert.That(bootstrap.Logger, Is.InstanceOf<UnityFrameworkLogger>());
                Assert.That(bootstrap.Storage, Is.InstanceOf<LocalFileStorage>());
                Assert.That(bootstrap.Assets, Is.InstanceOf<AssetService>());
                Assert.That(bootstrap.CodeLoader, Is.Null);
                bootstrap.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                if (bootstrap != null)
                {
                    bootstrap.StopAsync().GetAwaiter().GetResult();
                }
                UnityEngine.Object.DestroyImmediate(options);
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void Bootstrap_WhenOptionalContentDoesNotImplementLifecycle_Throws()
        {
            string directory = Path.Combine(Path.GetTempPath(), "Framework.Bootstrap." + Guid.NewGuid().ToString("N"));
            var options = ScriptableObject.CreateInstance<FrameworkOptions>();
            options.dataFolder = "TestData";
            options.fileLogging = false;
            var setup = new FrameworkBootstrapSetup
            {
                Platform = new TestPlatform(directory),
                Content = new NonLifecycleContent(),
            };
            try
            {
                Assert.Throws<ArgumentException>(() => new FrameworkBootstrap(options, setup));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(options);
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }
    }
}
