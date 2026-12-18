using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;

namespace GameFramework.Framework.Runtime
{
    // Optional YooAsset integration example. The shared runner has no project UI.
    public sealed class ExtendedRunner : FrameworkRunner
    {
        public string packageName;
        public TextAsset hotManifest;

        protected override async UniTask<FrameworkBootstrap> Compose(CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(packageName))
            {
                if (hotManifest)
                {
                    throw new InvalidOperationException("Select a package for the hot manifest");
                }
                return await base.Compose(token);
            }
            if (!YooAssets.Initialized)
            {
                YooAssets.Initialize();
            }
            var package = YooAssets.TryGetPackage(packageName) ?? YooAssets.CreatePackage(packageName);
            if (package.InitializeStatus != EOperationStatus.Succeed)
            {
                var init = package.InitializeAsync(new OfflinePlayModeParameters {
                    BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters()
                });
                await init;
                if (init.Status != EOperationStatus.Succeed)
                {
                    throw new InvalidOperationException(init.Error);
                }
            }
            token.ThrowIfCancellationRequested();
            var version = package.RequestPackageVersionAsync();
            await version;
            if (version.Status != EOperationStatus.Succeed)
            {
                throw new InvalidOperationException(version.Error);
            }
            var update = package.UpdatePackageManifestAsync(version.PackageVersion);
            await update;
            if (update.Status != EOperationStatus.Succeed)
            {
                throw new InvalidOperationException(update.Error);
            }
            return new FrameworkBootstrap(options, new FrameworkBootstrapSetup { Source = new YooAssetSource(packageName) });
        }

        protected override async UniTask Open(CancellationToken token)
        {
            if (!hotManifest) { await base.Open(token); return; }
            var data = App.Json.Decode<HotManifest>(hotManifest.text);
            var host = await HotAssemblies.LoadAsync<IHotEntry>(data,Read,token);
            if (host is IDisposable resource)
            {
                App.Scope.Track(resource);
            }
            await host.StartAsync(token);
        }

        private async UniTask<byte[]> Read(string name,CancellationToken token)
        {
            using var asset = await App.Assets.LoadAsync<TextAsset>(name+".dll.bytes",token);
            return asset.Asset.bytes;
        }
    }
}
