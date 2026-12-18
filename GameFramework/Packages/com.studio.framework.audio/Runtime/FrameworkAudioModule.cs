using System;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 把基于 Unity AudioSource 的音频服务注册到当前组合作用域。
    /// 服务不依赖资源包接口，片段由游戏侧加载后通过 IFrameworkAudio 传入；
    /// 不需要音频能力的项目不要登记本模块。
    /// </summary>
    public sealed class FrameworkAudioModule : IFrameworkModule
    {
        private const int DefaultEffectVoices = 8;

        private readonly int effectVoices;

        string IFrameworkModule.Name => "Audio";

        /// <summary>
        /// 创建音频模块。effectVoices 是可同时播放的音效通道数，必须大于 0。
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">effectVoices 小于或等于 0。</exception>
        public FrameworkAudioModule(int effectVoices = DefaultEffectVoices)
        {
            if (effectVoices <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(effectVoices), "Effect voice count must be greater than zero.");
            }

            this.effectVoices = effectVoices;
        }

        void IFrameworkModule.Register(FrameworkServiceCollection services)
        {
            services.Add<IFrameworkAudio, FrameworkAudioService>(() => new FrameworkAudioService(effectVoices));
        }
    }
}
