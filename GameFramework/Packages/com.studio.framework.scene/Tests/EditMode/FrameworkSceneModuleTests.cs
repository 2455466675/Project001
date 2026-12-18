using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace Framework.Tests
{
    public sealed class FrameworkSceneModuleTests
    {
        private sealed class TestModule : IFrameworkModule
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

        private sealed class StubAssetService : FrameworkService, IAssetService
        {
            UniTask<IAssetHandle<T>> IAssetService.LoadAsync<T>(string address, CancellationToken token) =>
                throw new NotSupportedException();
            ISceneHandle IAssetService.LoadScene(string assetPath, LoadSceneMode mode) => throw new NotSupportedException();
            UniTask<ISceneHandle> IAssetService.LoadSceneAsync(string assetPath, LoadSceneMode mode) =>
                throw new NotSupportedException();
        }

        [Test]
        public void FrameworkSceneModule_WithAssets_ResolvesFrameworkSceneService()
        {
            FrameworkServicePlan plan = new FrameworkCompositionBuilder()
                .AddModule(new TestModule("assets", services => services.AddInstance<IAssetService>(
                    new StubAssetService())))
                .AddModule(new FrameworkSceneModule())
                .Build();
            FrameworkScope scope = new FrameworkScope("project", plan);
            try
            {
                scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(((IProjectServices)scope).Resolve<IFrameworkScenes>(), Is.TypeOf<FrameworkSceneService>());
            }
            finally
            {
                scope.DisposeAsync().GetAwaiter().GetResult();
            }
        }

        [Test]
        public void FrameworkSceneModule_WithoutAssetService_ReportsMissingDependency()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder()
                .AddModule(new FrameworkSceneModule());

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(() => builder.Build());

            Assert.That(exception.Message, Does.Contain(typeof(IAssetService).FullName));
        }

        [Test]
        public void LocalSceneModule_ResolvesLocalScenesWithoutAssets()
        {
            FrameworkServicePlan plan = new FrameworkCompositionBuilder()
                .AddModule(new LocalSceneModule())
                .Build();
            FrameworkScope scope = new FrameworkScope("project", plan);
            try
            {
                scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(((IProjectServices)scope).Resolve<IFrameworkScenes>(), Is.TypeOf<LocalScenes>());
            }
            finally
            {
                scope.DisposeAsync().GetAwaiter().GetResult();
            }
        }
    }
}
