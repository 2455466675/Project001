using System;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 时钟适配器。其他服务通过 IFrameworkClock 读取时间，测试中可替换为假时钟。
    /// </summary>
    public sealed class UnityFrameworkClock : IFrameworkClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public float DeltaTime => Time.deltaTime;
        public float FixedDeltaTime => Time.fixedDeltaTime;
        public float UnscaledDeltaTime => Time.unscaledDeltaTime;
        public float RealtimeSinceStartup => Time.realtimeSinceStartup;
    }
}
