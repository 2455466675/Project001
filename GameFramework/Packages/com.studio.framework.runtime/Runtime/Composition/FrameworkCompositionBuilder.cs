using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 构建服务组合的入口。模块、必需契约和依赖都被收集为只读计划，构建失败时不创建任何服务实例。
    /// </summary>
    public sealed class FrameworkCompositionBuilder
    {
        private readonly List<IFrameworkModule> modules = new List<IFrameworkModule>();
        private readonly List<Type> requiredContracts = new List<Type>();

        internal IReadOnlyList<IFrameworkModule> Modules => modules;

        internal IReadOnlyList<Type> RequiredContracts => requiredContracts;

        /// <summary>
        /// 添加一个模块。模块登记的服务在 Build 时才参与校验和排序。
        /// </summary>
        public FrameworkCompositionBuilder AddModule(IFrameworkModule module)
        {
            modules.Add(module ?? throw new ArgumentNullException(nameof(module)));
            return this;
        }

        /// <summary>
        /// 声明本次组合必须提供的能力契约。缺少提供方时，Build 抛出组合异常。
        /// </summary>
        public FrameworkCompositionBuilder Require<TContract>() where TContract : class
        {
            requiredContracts.Add(typeof(TContract));
            return this;
        }

        /// <summary>
        /// 校验组合并生成有序计划。父作用域用于校验子作用域可使用的服务和名称冲突；
        /// 该计划要与同一个父作用域一起创建作用域，否则会在作用域构造时再次校验。
        /// 组合无效时抛出 FrameworkCompositionException，包含所有可发现的缺失、重复和依赖问题。
        /// </summary>
        public FrameworkServicePlan Build(FrameworkScope parent = null)
        {
            return new FrameworkCompositionCompiler(modules, requiredContracts).Compile(parent);
        }
    }
}
