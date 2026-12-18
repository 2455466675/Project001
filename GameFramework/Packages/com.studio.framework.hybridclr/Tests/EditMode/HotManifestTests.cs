using System;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class HotManifestTests
    {
        [Test]
        public void Validate_AcceptsDeclaredEntryAndDistinctAssemblies()
        {
            var manifest = new HotManifest
            {
                aotAssemblies = new[] { "mscorlib", "UniTask" },
                hotAssemblies = new[] { "Game.Host" },
                entryAssemblyName = "Game.Host",
                entryClassName = "GameFramework.Host.GameHostEntry",
            };

            Assert.DoesNotThrow(manifest.Validate);
        }

        [TestCase(null, "Game.Host", "GameFramework.Host.Entry")]
        [TestCase(new string[0], "Other", "GameFramework.Host.Entry")]
        [TestCase(new[] { "Game.Host" }, null, "GameFramework.Host.Entry")]
        [TestCase(new[] { "Game.Host" }, "Game.Host", " ")]
        public void Validate_RejectsMissingEntryData(string[] hot, string entryAssembly, string entryType)
        {
            var manifest = new HotManifest
            {
                aotAssemblies = new[] { "mscorlib" },
                hotAssemblies = hot,
                entryAssemblyName = entryAssembly,
                entryClassName = entryType,
            };

            Assert.Throws<ArgumentException>(manifest.Validate);
        }

        [TestCase(new[] { "Game.Host" }, new[] { "Game.Host" })]
        [TestCase(new[] { "mscorlib", "Game.Host" }, new[] { "Game.Host" })]
        [TestCase(new[] { "mscorlib", "UniTask" }, new[] { "Game.Host", "game.host" })]
        public void Validate_RejectsDuplicateAssemblyNames(string[] aot, string[] hot)
        {
            var manifest = new HotManifest
            {
                aotAssemblies = aot,
                hotAssemblies = hot,
                entryAssemblyName = "Game.Host",
                entryClassName = "GameFramework.Host.Entry",
            };

            Assert.Throws<ArgumentException>(manifest.Validate);
        }

        [Test]
        public void Validate_RejectsEmptyAssemblyNames()
        {
            foreach (string name in new[] { "", "   " })
            {
                var manifest = new HotManifest
                {
                    aotAssemblies = Array.Empty<string>(),
                    hotAssemblies = new[] { name },
                    entryAssemblyName = name,
                    entryClassName = "GameFramework.Host.Entry",
                };

                Assert.Throws<ArgumentException>(manifest.Validate);
            }
        }
    }
}
