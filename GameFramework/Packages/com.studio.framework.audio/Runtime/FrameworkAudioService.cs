using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// Unity 音频服务。音源由服务在自己的根节点上创建并统一释放，场景需要提供 AudioListener。
    /// 根节点在播放模式下跨场景保留；播放、音量设置和淡入淡出都必须在 Unity 主线程调用。
    /// 淡入淡出使用未缩放帧时间，不受游戏暂停和时间倍率影响。
    /// </summary>
    public sealed class FrameworkAudioService : FrameworkService, IFrameworkAudio
    {
        private sealed class MusicFade
        {
            private readonly float[] from;
            private readonly float[] to;
            private readonly float durationSeconds;
            private readonly int stopSourceIndex;
            private readonly CancellationTokenSource cancellation;
            private readonly CancellationToken token;

            public float[] From => from;
            public float[] To => to;
            public float DurationSeconds => durationSeconds;
            public int StopSourceIndex => stopSourceIndex;
            public CancellationTokenSource Cancellation => cancellation;
            public CancellationToken Token => token;

            public MusicFade(float[] from, float[] to, float durationSeconds, int stopSourceIndex)
            {
                this.from = from;
                this.to = to;
                this.durationSeconds = durationSeconds;
                this.stopSourceIndex = stopSourceIndex;
                cancellation = new CancellationTokenSource();
                token = cancellation.Token;
            }
        }

        private const int MusicSourceCount = 2;
        private const int StopAllSources = MusicSourceCount;
        private const int DefaultEffectVoices = 8;
        private const float MaximumVolume = 1f;

        private static AudioSource CreateSource(GameObject host, bool loop)
        {
            AudioSource source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            return source;
        }

        private static void ValidateClip(AudioClip clip)
        {
            if (clip == null)
            {
                throw new ArgumentNullException(nameof(clip), "Audio clip must not be null.");
            }
        }

        private static void ValidateFadeDuration(float fadeSeconds)
        {
            if (!(fadeSeconds >= 0f) || float.IsInfinity(fadeSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(fadeSeconds), "Fade duration must be finite and non-negative.");
            }
        }

        private static void ValidateUnit(float value, string parameterName)
        {
            if (!(value >= 0f && value <= MaximumVolume))
            {
                throw new ArgumentOutOfRangeException(parameterName, "Value must be in the range [0, 1].");
            }
        }

        private readonly AudioSource[] music = new AudioSource[MusicSourceCount];
        private readonly AudioSource[] effects;
        private readonly float[] musicLevels = new float[MusicSourceCount];
        private readonly float[] effectGains;
        private readonly GameObject host;
        private CancellationTokenSource fadeCancellation;
        private int currentMusic;
        private float volume = MaximumVolume;
        private bool disposed;

        float IFrameworkAudio.Volume
        {
            get => volume;
            set
            {
                ValidateUnit(value, nameof(value));
                EnsureAlive();
                volume = value;
                ApplyMusicVolumes();
                ApplyEffectVolumes();
            }
        }

        /// <summary>
        /// 创建固定数量的音源。effectVoices 大于 0；构造后会立即创建自己的音频根节点。
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">effectVoices 小于或等于 0。</exception>
        public FrameworkAudioService(int effectVoices = DefaultEffectVoices)
        {
            if (effectVoices <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(effectVoices), "Effect voice count must be greater than zero.");
            }

            effects = new AudioSource[effectVoices];
            effectGains = new float[effectVoices];
            host = new GameObject("Framework Audio");
            if (Application.isPlaying)
            {
                // 音乐需要跨场景持续，根节点由服务在 DisposeAsync 中销毁。
                UnityEngine.Object.DontDestroyOnLoad(host);
            }

            for (int i = 0; i < MusicSourceCount; i++)
            {
                music[i] = CreateSource(host, true);
            }

            for (int i = 0; i < effectVoices; i++)
            {
                effects[i] = CreateSource(host, false);
            }
        }

        bool IFrameworkAudio.PlayEffect(AudioClip clip, float gain) => PlayEffectCore(clip, gain);

        void IFrameworkAudio.PlayMusic(AudioClip clip, float fadeSeconds) => PlayMusicCore(clip, fadeSeconds);

        void IFrameworkAudio.StopMusic(float fadeSeconds) => StopMusicCore(fadeSeconds);

        public override UniTask StopAsync(CancellationToken cancellationToken)
        {
            if (!disposed)
            {
                CancelFade();
                StopAllPlayback();
            }

            return UniTask.CompletedTask;
        }

        public override UniTask DisposeAsync()
        {
            if (disposed)
            {
                return UniTask.CompletedTask;
            }

            disposed = true;
            CancelFade();
            StopAllPlayback();
            DestroyHost();
            return UniTask.CompletedTask;
        }

        private void ApplyEffectVolumes()
        {
            for (int i = 0; i < effects.Length; i++)
            {
                effects[i].volume = effectGains[i] * volume;
            }
        }

        private void ApplyFade(MusicFade fade, float progress)
        {
            for (int i = 0; i < music.Length; i++)
            {
                musicLevels[i] = Mathf.Lerp(fade.From[i], fade.To[i], progress);
            }

            ApplyMusicVolumes();
        }

        private void ApplyMusicVolumes()
        {
            for (int i = 0; i < music.Length; i++)
            {
                music[i].volume = musicLevels[i] * volume;
            }
        }

        private void CancelFade()
        {
            if (fadeCancellation == null)
            {
                return;
            }

            fadeCancellation.Cancel();
            fadeCancellation.Dispose();
            fadeCancellation = null;
        }

        private void ClearFade(MusicFade fade)
        {
            if (fade.Cancellation != fadeCancellation)
            {
                return;
            }

            fadeCancellation = null;
            fade.Cancellation.Dispose();
        }

        private void DestroyHost()
        {
            if (host == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(host);
            }
            else
            {
                // 编辑器测试不推进帧，DestroyImmediate 才能立即清理音源节点。
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private void EnsureAlive()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(FrameworkAudioService));
            }
        }

        private bool PlayEffectCore(AudioClip clip, float gain)
        {
            ValidateClip(clip);
            ValidateUnit(gain, nameof(gain));
            EnsureAlive();
            for (int i = 0; i < effects.Length; i++)
            {
                AudioSource source = effects[i];
                if (source.isPlaying)
                {
                    continue;
                }

                effectGains[i] = gain;
                source.clip = clip;
                source.volume = gain * volume;
                source.Play();
                return true;
            }

            return false;
        }

        private void PlayMusicCore(AudioClip clip, float fadeSeconds)
        {
            ValidateClip(clip);
            ValidateFadeDuration(fadeSeconds);
            EnsureAlive();
            CancelFade();
            int previous = currentMusic;
            currentMusic = 1 - currentMusic;
            AudioSource target = music[currentMusic];
            if (fadeSeconds <= 0f)
            {
                music[previous].Stop();
                musicLevels[previous] = 0f;
                musicLevels[currentMusic] = 1f;
                ApplyMusicVolumes();
                target.clip = clip;
                target.Play();
                return;
            }

            float[] from = { musicLevels[0], musicLevels[1] };
            float[] to = { 0f, 0f };
            from[currentMusic] = 0f;
            to[currentMusic] = 1f;
            musicLevels[currentMusic] = 0f;
            ApplyMusicVolumes();
            target.clip = clip;
            target.Play();
            StartFade(from, to, fadeSeconds, previous);
        }

        private async UniTask RunFadeAsync(MusicFade fade)
        {
            float elapsed = 0f;
            try
            {
                while (elapsed < fade.DurationSeconds)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, fade.Token);
                    if (fade.Cancellation != fadeCancellation)
                    {
                        return;
                    }

                    elapsed += Time.unscaledDeltaTime;
                    ApplyFade(fade, Mathf.Clamp01(elapsed / fade.DurationSeconds));
                }

                if (fade.Cancellation != fadeCancellation)
                {
                    return;
                }

                ApplyFade(fade, 1f);
                StopSources(fade.StopSourceIndex);
                ClearFade(fade);
            }
            catch (OperationCanceledException)
            {
                // 新的切换、停止或释放接管了播放状态，旧循环不能再修改音源。
            }
        }

        private void StartFade(float[] from, float[] to, float fadeSeconds, int stopSourceIndex)
        {
            MusicFade fade = new MusicFade(from, to, fadeSeconds, stopSourceIndex);
            fadeCancellation = fade.Cancellation;
            RunFadeAsync(fade).Forget();
        }

        private void StopAllPlayback()
        {
            for (int i = 0; i < music.Length; i++)
            {
                music[i].Stop();
                musicLevels[i] = 0f;
            }

            for (int i = 0; i < effects.Length; i++)
            {
                effects[i].Stop();
            }
        }

        private void StopMusicCore(float fadeSeconds)
        {
            ValidateFadeDuration(fadeSeconds);
            EnsureAlive();
            CancelFade();
            if (fadeSeconds <= 0f)
            {
                musicLevels[0] = 0f;
                musicLevels[1] = 0f;
                ApplyMusicVolumes();
                StopSources(StopAllSources);
                return;
            }

            float[] from = { musicLevels[0], musicLevels[1] };
            StartFade(from, new[] { 0f, 0f }, fadeSeconds, StopAllSources);
        }

        private void StopSources(int stopSourceIndex)
        {
            if (stopSourceIndex == StopAllSources)
            {
                for (int i = 0; i < music.Length; i++)
                {
                    music[i].Stop();
                }
                return;
            }

            music[stopSourceIndex].Stop();
        }
    }
}
