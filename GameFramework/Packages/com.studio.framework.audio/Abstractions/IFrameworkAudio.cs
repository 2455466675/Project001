using UnityEngine;

namespace GameFramework.Framework
{
    /// <summary>
    /// 循环音乐和一次性音效的播放能力。调用方负责加载、持有并释放 AudioClip，
    /// 服务只保留播放期间的引用。所有操作必须在 Unity 主线程调用；
    /// 服务释放后设置音量、播放或停止会抛出 ObjectDisposedException。
    /// </summary>
    public interface IFrameworkAudio
    {
        /// <summary>
        /// 主音量，取值范围 [0, 1]。修改后立即更新已播放音效和音乐的音量。
        /// 超出范围或不是有限值时抛出 ArgumentOutOfRangeException。
        /// </summary>
        float Volume { get; set; }

        /// <summary>
        /// 在空闲音效通道中播放一次指定片段。没有空闲通道时返回 false，不排队等待。
        /// clip 为 null 时抛出 ArgumentNullException；gain 超出 [0, 1] 或不是有限值时抛出 ArgumentOutOfRangeException。
        /// </summary>
        bool PlayEffect(AudioClip clip, float gain = 1f);

        /// <summary>
        /// 切换循环音乐。旧音乐在 fadeSeconds 内淡出，新音乐同步淡入并循环播放；
        /// fadeSeconds 为 0 时立即切换。淡入淡出不受 Time.timeScale 影响。
        /// 已有切换或停止仍在进行时再次调用，会以当前音量为起点开始新的切换。
        /// clip 为 null 时抛出 ArgumentNullException；fadeSeconds 小于 0 或不是有限值时抛出 ArgumentOutOfRangeException。
        /// 场景中需要存在 AudioListener。
        /// </summary>
        void PlayMusic(AudioClip clip, float fadeSeconds = 0f);

        /// <summary>
        /// 淡出并停止当前音乐；fadeSeconds 为 0 时立即停止。没有音乐时调用不产生效果。
        /// fadeSeconds 小于 0 或不是有限值时抛出 ArgumentOutOfRangeException。
        /// </summary>
        void StopMusic(float fadeSeconds = 0f);
    }
}
