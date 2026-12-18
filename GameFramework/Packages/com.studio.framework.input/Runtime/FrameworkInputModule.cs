using System;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 把设备输入服务注册到当前组合作用域。模块依赖 IAssetService，
    /// 从项目提供的地址加载 InputActionAsset；不需要输入的项目不要登记本模块。
    /// </summary>
    public sealed class FrameworkInputModule : IFrameworkModule
    {
        private readonly string actionAssetAddress;

        string IFrameworkModule.Name => "Input";

        /// <summary>
        /// 创建输入模块。actionAssetAddress 是项目配置的 InputActionAsset 资源地址，不能为空。
        /// </summary>
        /// <exception cref="ArgumentException">actionAssetAddress 为 null、空字符串或仅空白字符。</exception>
        public FrameworkInputModule(string actionAssetAddress)
        {
            if (string.IsNullOrWhiteSpace(actionAssetAddress))
            {
                throw new ArgumentException("Input action asset address must not be empty.", nameof(actionAssetAddress));
            }

            this.actionAssetAddress = actionAssetAddress;
        }

        void IFrameworkModule.Register(FrameworkServiceCollection services)
        {
            services.Add<IFrameworkInputService, FrameworkInputService, IAssetService>(
                assets => new FrameworkInputService(assets, actionAssetAddress));
        }
    }
}
