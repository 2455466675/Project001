using System;
using System.Collections.Generic;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 模块登记服务的入口。每个能力契约只能登记一个实现；依赖通过工厂参数显式声明，不在运行期查询服务。
    /// </summary>
    public sealed class FrameworkServiceCollection
    {
        private readonly string moduleName;
        private readonly List<FrameworkServiceRegistration> registrations = new List<FrameworkServiceRegistration>();
        private readonly List<Type> requirements = new List<Type>();

        internal IReadOnlyList<FrameworkServiceRegistration> Registrations => registrations;
        internal IReadOnlyList<Type> Requirements => requirements;

        internal FrameworkServiceCollection(string moduleName)
        {
            if (string.IsNullOrWhiteSpace(moduleName))
            {
                throw new ArgumentException("Module name must not be empty.", nameof(moduleName));
            }

            this.moduleName = moduleName;
        }

        /// <summary>
        /// 声明当前模块需要一个能力契约。缺少提供方时，组合构建失败。
        /// </summary>
        public void Require<TContract>() where TContract : class
        {
            requirements.Add(typeof(TContract));
        }

        /// <summary>
        /// 登记一个不依赖其他框架服务的实现。服务由作用域创建并持有。
        /// </summary>
        public void Add<TContract, TImplementation>(Func<TImplementation> factory)
            where TContract : class
            where TImplementation : class, IFrameworkService, TContract
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            AddRegistration(typeof(TContract), Array.Empty<Type>(), _ => factory());
        }

        /// <summary>
        /// 登记一个依赖单个框架服务的实现；依赖会在启动前注入工厂。
        /// </summary>
        public void Add<TContract, TImplementation, TDependency>(Func<TDependency, TImplementation> factory)
            where TContract : class
            where TImplementation : class, IFrameworkService, TContract
            where TDependency : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            AddRegistration(typeof(TContract), new[] { typeof(TDependency) }, values => factory((TDependency)values[0]));
        }

        /// <summary>
        /// 登记一个依赖两个框架服务的实现；依赖按声明顺序注入工厂。
        /// </summary>
        public void Add<TContract, TImplementation, TDependency1, TDependency2>(
            Func<TDependency1, TDependency2, TImplementation> factory)
            where TContract : class
            where TImplementation : class, IFrameworkService, TContract
            where TDependency1 : class
            where TDependency2 : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            AddRegistration(typeof(TContract), new[] { typeof(TDependency1), typeof(TDependency2) }, values => factory((TDependency1)values[0], (TDependency2)values[1]));
        }

        /// <summary>
        /// 登记一个依赖三个框架服务的实现；依赖按声明顺序注入工厂。
        /// </summary>
        public void Add<TContract, TImplementation, TDependency1, TDependency2, TDependency3>(
            Func<TDependency1, TDependency2, TDependency3, TImplementation> factory)
            where TContract : class
            where TImplementation : class, IFrameworkService, TContract
            where TDependency1 : class
            where TDependency2 : class
            where TDependency3 : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            AddRegistration(typeof(TContract), new[] { typeof(TDependency1), typeof(TDependency2), typeof(TDependency3) }, values => factory((TDependency1)values[0], (TDependency2)values[1], (TDependency3)values[2]));
        }

        /// <summary>
        /// 登记一个依赖四个框架服务的实现；依赖按声明顺序注入工厂。服务依赖更多时，应先合并为更小的职责。
        /// </summary>
        public void Add<TContract, TImplementation, TDependency1, TDependency2, TDependency3, TDependency4>(
            Func<TDependency1, TDependency2, TDependency3, TDependency4, TImplementation> factory)
            where TContract : class
            where TImplementation : class, IFrameworkService, TContract
            where TDependency1 : class
            where TDependency2 : class
            where TDependency3 : class
            where TDependency4 : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            AddRegistration(typeof(TContract), new[] { typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4) }, values => factory((TDependency1)values[0], (TDependency2)values[1], (TDependency3)values[2], (TDependency4)values[3]));
        }

        /// <summary>
        /// 登记一个已经由宿主创建的服务实例，用于 Unity 宿主或原生对象等必须先于组合创建的服务。
        /// 实例必须实现 IFrameworkService；依赖只用于确定启动和停止顺序。
        /// </summary>
        public void AddInstance<TContract>(TContract service, params Type[] dependencies)
            where TContract : class
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }
            if (service is not IFrameworkService lifecycle)
            {
                throw new ArgumentException("Service instance must implement IFrameworkService.", nameof(service));
            }

            AddRegistration(typeof(TContract), dependencies ?? Array.Empty<Type>(), _ => lifecycle);
        }

        private void AddRegistration(Type contract, Type[] dependencies, Func<object[], IFrameworkService> factory)
        {
            registrations.Add(new FrameworkServiceRegistration(contract, dependencies, moduleName, factory));
        }
    }
}
