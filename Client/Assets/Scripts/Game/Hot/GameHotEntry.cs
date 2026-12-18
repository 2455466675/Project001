using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;

namespace GameFramework.Hot
{
    // 热更流程入口：只创建游戏流程，不登记服务模块。
    public sealed class GameHotEntry : IGameFlowFactory
    {
        private sealed class GameHotFlow : IGameFlow
        {
            private IFrameworkLogger logger;

            UniTask IGameFlow.StartAsync(IGameContext context, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                logger = context.Logger;
                logger.Info("[游戏流程] Game.Hot 空流程已启动");
                return UniTask.CompletedTask;
            }

            UniTask IGameFlow.StopAsync()
            {
                logger?.Info("[游戏流程] Game.Hot 空流程已停止");
                logger = null;
                return UniTask.CompletedTask;
            }
        }

        IGameFlow IGameFlowFactory.CreateFlow(IGameContext context, IProjectServices services)
        {
            return new GameHotFlow();
        }
    }
}
