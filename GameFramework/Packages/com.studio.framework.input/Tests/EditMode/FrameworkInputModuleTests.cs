using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Framework.Tests
{
    public sealed class FrameworkInputModuleTests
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

        private sealed class FakeHandle<T> : IAssetHandle<T> where T : Object
        {
            private Action release;

            public T Asset { get; }
            public bool IsValid => release != null;

            public FakeHandle(T asset, Action release)
            {
                Asset = asset;
                this.release = release ?? throw new ArgumentNullException(nameof(release));
            }

            public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
        }

        private sealed class FakeAssets : FrameworkService, IAssetService
        {
            private readonly List<string> calls;
            private readonly InputActionAsset asset;

            public FakeAssets(List<string> calls, InputActionAsset asset)
            {
                this.calls = calls ?? throw new ArgumentNullException(nameof(calls));
                this.asset = asset ?? throw new ArgumentNullException(nameof(asset));
            }

            UniTask<IAssetHandle<T>> IAssetService.LoadAsync<T>(string address, CancellationToken token)
            {
                calls.Add("Load:" + address);
                if (!(asset is T typed))
                {
                    throw new InvalidOperationException("Unexpected asset type: " + typeof(T).FullName);
                }

                return UniTask.FromResult<IAssetHandle<T>>(new FakeHandle<T>(typed, () => calls.Add("Release")));
            }

            ISceneHandle IAssetService.LoadScene(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("Input module tests do not load scenes.");
            }

            UniTask<ISceneHandle> IAssetService.LoadSceneAsync(string assetPath, LoadSceneMode mode)
            {
                throw new NotSupportedException("Input module tests do not load scenes.");
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void Constructor_WhenAddressIsInvalid_Throws(string actionAssetAddress)
        {
            Assert.Throws<ArgumentException>(() => new FrameworkInputModule(actionAssetAddress));
        }

        [Test]
        public void Build_WhenAssetServiceIsMissing_ReportsMissingDependency()
        {
            FrameworkCompositionBuilder builder = new FrameworkCompositionBuilder()
                .AddModule(new FrameworkInputModule("input/actions"));

            FrameworkCompositionException exception = Assert.Throws<FrameworkCompositionException>(() => builder.Build());

            Assert.That(exception.Message, Does.Contain(typeof(IAssetService).FullName));
        }

        [Test]
        public void Start_DoesNotLoad_AndLoadAsync_LoadsOnceUntilDispose()
        {
            List<string> calls = new List<string>();
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            FrameworkScope scope = null;
            try
            {
                FakeAssets assets = new FakeAssets(calls, asset);
                FrameworkServicePlan plan = new FrameworkCompositionBuilder()
                    .AddModule(new TestModule("assets", services => services.AddInstance<IAssetService>(assets)))
                    .AddModule(new FrameworkInputModule("input/actions"))
                    .Build();
                scope = new FrameworkScope("input", plan);
                scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(calls, Is.Empty);

                IFrameworkInputService input = ((IProjectServices)scope).Resolve<IFrameworkInputService>();
                InputActionAsset loaded = input.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
                InputActionAsset loadedAgain = input.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

                Assert.That(loaded, Is.SameAs(asset));
                Assert.That(loadedAgain, Is.SameAs(asset));
                Assert.That(input.Actions, Is.SameAs(asset));
                Assert.That(calls, Is.EqualTo(new[] { "Load:input/actions" }));

                scope.DisposeAsync().GetAwaiter().GetResult();
                Assert.That(calls, Is.EqualTo(new[] { "Load:input/actions", "Release" }));
            }
            finally
            {
                scope?.DisposeAsync().GetAwaiter().GetResult();
                Object.DestroyImmediate(asset);
            }
        }
    }
}
