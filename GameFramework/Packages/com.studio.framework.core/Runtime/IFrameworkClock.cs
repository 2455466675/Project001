using System;

namespace GameFramework.Framework
{
    public interface IFrameworkClock
    {
        DateTimeOffset UtcNow { get; }

        float DeltaTime { get; }

        float FixedDeltaTime { get; }

        float UnscaledDeltaTime { get; }

        float RealtimeSinceStartup { get; }
    }
}
