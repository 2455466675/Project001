using System;
using System.Collections.Generic;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    internal sealed class FrameworkServiceRegistration
    {
        private readonly Type[] dependencyTypes;
        private readonly Func<object[], IFrameworkService> create;

        public Type Contract { get; }
        public string ModuleName { get; }
        public IReadOnlyList<Type> DependencyTypes => dependencyTypes;

        public FrameworkServiceRegistration(Type contract, Type[] dependencyTypes, string moduleName,
            Func<object[], IFrameworkService> create)
        {
            Contract = contract ?? throw new ArgumentNullException(nameof(contract));
            this.dependencyTypes = dependencyTypes ?? throw new ArgumentNullException(nameof(dependencyTypes));
            ModuleName = moduleName ?? throw new ArgumentNullException(nameof(moduleName));
            this.create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public IFrameworkService Create(object[] dependencies)
        {
            return create(dependencies ?? throw new ArgumentNullException(nameof(dependencies)));
        }
    }
}
