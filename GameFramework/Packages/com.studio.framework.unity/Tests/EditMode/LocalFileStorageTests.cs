using System;
using System.IO;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class LocalFileStorageTests
    {
        private string rootDirectory;
        private LocalFileStorage storage;

        [SetUp]
        public void SetUp()
        {
            rootDirectory = Path.Combine(Path.GetTempPath(), "Framework.Tests." + Guid.NewGuid().ToString("N"));
            storage = new LocalFileStorage(rootDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(rootDirectory))
            {
                Directory.Delete(rootDirectory, true);
            }
        }

        [Test]
        public void ExistsWriteReadDelete_UsePathsRelativeToRoot()
        {
            byte[] data = { 1, 2, 3, 4 };

            Assert.That(storage.Exists("nested/slot.bin"), Is.False);

            storage.WriteAllBytes("nested/slot.bin", data);

            Assert.That(storage.Exists("nested/slot.bin"), Is.True);
            Assert.That(storage.ReadAllBytes("nested/slot.bin"), Is.EqualTo(data));
            Assert.That(storage.Delete("nested/slot.bin"), Is.True);
            Assert.That(storage.Delete("nested/slot.bin"), Is.False);
            Assert.That(storage.Exists("nested/slot.bin"), Is.False);
        }

        [Test]
        public void ListFiles_ReturnsDirectFileNamesAndEmptyForMissingFolder()
        {
            storage.WriteAllBytes("saves/0.save", new byte[] { 1 });
            storage.WriteAllBytes("saves/1.save", new byte[] { 2 });
            storage.WriteAllBytes("other/2.save", new byte[] { 3 });

            string[] names = storage.ListFiles("saves");

            Assert.That(names, Is.EquivalentTo(new[] { "0.save", "1.save" }));
            Assert.That(storage.ListFiles("missing"), Is.Empty);
        }

        [Test]
        public void RootWithForwardSlashes_AllowsRelativeKeys()
        {
            string slashRoot = rootDirectory.Replace('\\', '/');
            LocalFileStorage slashStorage = new LocalFileStorage(slashRoot);
            byte[] data = { 5, 6, 7 };

            slashStorage.WriteAllBytes("saves/slot_0.sav", data);

            Assert.That(slashStorage.ReadAllBytes("saves/slot_0.sav"), Is.EqualTo(data));
        }

        [Test]
        public void KeysOutsideRoot_AreRejected()
        {
            Assert.Throws<ArgumentException>(
                () => storage.WriteAllBytes("../escaped.bin", new byte[] { 1 }));
            Assert.Throws<ArgumentException>(
                () => storage.WriteAllBytes(Path.Combine(rootDirectory, "absolute.bin"), new byte[] { 1 }));
            Assert.Throws<ArgumentException>(
                () => storage.ReadAllBytes(""));
        }
    }
}
