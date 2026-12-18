using System.Threading;
using Cysharp.Threading.Tasks;

namespace GameFramework.Framework
{
    /// <summary>
    /// 加载项目选择的流程入口代码。实现可以装载程序集，也可以直接返回已编译入口。
    /// </summary>
    public interface IFrameworkCodeLoader
    {
        /// <summary>
        /// 加载并创建类型为 T 的入口，返回值不能为 null。只能在应用服务、项目服务和内容准备阶段完成后调用；
        /// 服务启动阶段不得读取内容或装载热更代码。入口不存在、类型不匹配或加载失败时抛出异常。
        /// </summary>
        UniTask<T> LoadAsync<T>(CancellationToken cancellationToken = default) where T : class;
    }
}
