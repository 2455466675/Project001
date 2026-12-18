using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    /// <summary>
    /// 内容服务负责独立的内容准备阶段。内容包的准备、下载和校验由实现决定；
    /// 服务本身的启动阶段只完成构造和依赖准备，不读取或初始化内容。
    /// </summary>
    public interface IFrameworkContentService
    {
        /// <summary>
        /// 内容准备阶段。应用和项目服务启动完成后由启动流程调用，阻塞直到内容就绪；
        /// 实现自行决定是否执行热更下载、资源校验等步骤，调用方不区分是否存在热更。
        /// 只能成功调用一次；失败或取消时抛出异常，启动流程随后释放作用域。
        /// </summary>
        UniTask PrepareAsync(CancellationToken cancellationToken = default);
    }
}
