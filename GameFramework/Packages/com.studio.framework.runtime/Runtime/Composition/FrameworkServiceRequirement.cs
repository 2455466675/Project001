using System;

namespace GameFramework.Framework.Runtime
{
    internal readonly struct FrameworkServiceRequirement
    {
        public Type Contract { get; }
        public string Source { get; }

        public FrameworkServiceRequirement(Type contract, string source)
        {
            Contract = contract ?? throw new ArgumentNullException(nameof(contract));
            Source = source ?? throw new ArgumentNullException(nameof(source));
        }
    }
}
