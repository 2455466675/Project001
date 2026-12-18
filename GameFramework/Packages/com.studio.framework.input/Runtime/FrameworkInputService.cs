using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using UnityEngine.InputSystem;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 设备输入服务。只负责持有并启停由游戏侧提供的 InputActionAsset，
    /// Action 名称、输入模式和业务路由不在框架中定义。
    /// </summary>
    public sealed class FrameworkInputService : FrameworkService, IFrameworkInputService
    {
        private readonly IAssetService assets;
        private readonly string actionAssetAddress;
        private IAssetHandle<InputActionAsset> actionHandle;
        private InputActionAsset actions;

        public InputActionAsset Actions => actions;

        public FrameworkInputService(IAssetService assets, string actionAssetAddress)
        {
            this.assets = assets ?? throw new ArgumentNullException(nameof(assets));
            if (string.IsNullOrWhiteSpace(actionAssetAddress))
            {
                throw new ArgumentException("Input action asset address must not be empty.", nameof(actionAssetAddress));
            }

            this.actionAssetAddress = actionAssetAddress;
        }

        public void Enable()
        {
            if (actions == null)
            {
                throw new InvalidOperationException("Input action asset has not been initialized.");
            }

            actions.Enable();
        }

        public void Disable()
        {
            actions?.Disable();
        }

        public async UniTask<InputActionAsset> LoadAsync(CancellationToken cancellationToken = default)
        {
            if (actions != null)
            {
                return actions;
            }

            cancellationToken.ThrowIfCancellationRequested();
            IAssetHandle<InputActionAsset> handle =
                await assets.LoadAsync<InputActionAsset>(actionAssetAddress, cancellationToken);
            if (handle == null)
            {
                throw new InvalidOperationException("InputActionAsset could not be loaded: " + actionAssetAddress);
            }

            InputActionAsset loaded = handle.Asset;
            if (loaded == null)
            {
                handle.Dispose();
                throw new InvalidOperationException("InputActionAsset could not be loaded: " + actionAssetAddress);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                handle.Dispose();
                cancellationToken.ThrowIfCancellationRequested();
            }

            actionHandle = handle;
            actions = loaded;
            try
            {
                actions.Enable();
            }
            catch
            {
                actionHandle = null;
                actions = null;
                handle.Dispose();
                throw;
            }
            return actions;
        }

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            Disable();
            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            Disable();
            actions = null;
            IAssetHandle<InputActionAsset> handle = actionHandle;
            actionHandle = null;
            handle?.Dispose();
            return UniTask.CompletedTask;
        }
    }
}
