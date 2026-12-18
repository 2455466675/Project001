using System;
using System.Collections.Generic;
using System.Linq;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using GameFramework.Host.Persistence;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class SaveSlotsTests
    {
        private sealed class MemoryStorage : IFrameworkStorage
        {
            private readonly Dictionary<string, byte[]> content = new Dictionary<string, byte[]>();

            string[] IFrameworkStorage.ListFiles(string folder)
            {
                string prefix = folder.TrimEnd('/', '\\') + "/";
                return content.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                    .Select(key => key.Substring(prefix.Length)).ToArray();
            }

            bool IFrameworkStorage.Exists(string key) => content.ContainsKey(key);

            byte[] IFrameworkStorage.ReadAllBytes(string key) => (byte[])content[key].Clone();

            void IFrameworkStorage.WriteAllBytes(string key, byte[] data) => content[key] = (byte[])data.Clone();

            bool IFrameworkStorage.Delete(string key) => content.Remove(key);

            public void Corrupt(string key)
            {
                byte[] data = content[key];
                data[data.Length - 1] ^= 0x7f;
            }
        }

        [Test]
        public void RecoversBackupWhenPrimaryChecksumFails()
        {
            var files = new MemoryStorage();
            var slots = new SaveSlots(files, new UnityJson());
            slots.Save(0, "first");
            slots.Save(0, "second");
            files.Corrupt("slots/0.save");

            SaveDocument recovered = slots.Load(0);

            Assert.That(recovered.payload, Is.EqualTo("first"));
            Assert.That(recovered.recovered, Is.True);
            Assert.That(slots.Slots(), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void MigratesOlderPayloadAndRejectsNewerFormat()
        {
            var files = new MemoryStorage();
            new SaveSlots(files, new UnityJson(), 1).Save(1, "old");
            var migrations = new Dictionary<int, Func<string, string>>
            {
                { 1, payload => payload + "-migrated" },
            };
            SaveDocument migrated = new SaveSlots(files, new UnityJson(), 2, migrations).Load(1);
            new SaveSlots(files, new UnityJson(), 3).Save(2, "future");

            Assert.That(migrated.version, Is.EqualTo(2));
            Assert.That(migrated.payload, Is.EqualTo("old-migrated"));
            Assert.Throws<NotSupportedException>(() => new SaveSlots(files, new UnityJson(), 2).Load(2));
        }
    }
}
