using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    // 项目只获得服务的使用权
    public interface IGameContext
    {
        IFrameworkLogger Logger { get; }
        IFrameworkEventBus Events { get; }
        IFrameworkStorage Storage { get; }
        IAssetService Assets { get; }
    }

    public interface IGameFlow
    {
        UniTask StartAsync(IGameContext context, CancellationToken token);
        // StartAsync 部分完成后也可能收到停止请求。
        UniTask StopAsync();
    }
}
