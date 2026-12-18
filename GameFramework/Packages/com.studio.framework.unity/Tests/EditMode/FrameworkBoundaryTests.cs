using System;
using System.Reflection;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class FrameworkBoundaryTests
    {
        private static bool IsGameAssembly(string assemblyName)
        {
            return assemblyName == "GameConfig" ||
                   assemblyName.StartsWith("GF_", StringComparison.Ordinal) ||
                   assemblyName.StartsWith("Game.", StringComparison.Ordinal);
        }

        [Test]
        public void FrameworkAssemblies_DoNotReferenceGameAssemblies()
        {
            Assembly[] assemblies =
            {
                typeof(IFrameworkService).Assembly,
                typeof(FrameworkScope).Assembly,
            };

            foreach (Assembly assembly in assemblies)
            {
                foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
                {
                    Assert.That(
                        IsGameAssembly(reference.Name),
                        Is.False,
                        assembly.GetName().Name + " references game assembly " + reference.Name);
                }
            }
        }
    }
}
