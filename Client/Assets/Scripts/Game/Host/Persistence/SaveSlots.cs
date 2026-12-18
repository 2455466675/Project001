using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using GameFramework.Framework;

namespace GameFramework.Host.Persistence
{
    public sealed class SaveSlots : ISaveSlotService
    {
        private static string Key(int slot) => slot >= 0 ? "slots/" + slot + ".save" : throw new ArgumentOutOfRangeException(nameof(slot));

        private static byte[] Hash(byte[] data)
        {
            using var sha = SHA256.Create();
            return sha.ComputeHash(data);
        }

        private readonly IFrameworkStorage files;
        private readonly ISerializer serializer;
        private readonly int version;
        private readonly IReadOnlyDictionary<int,Func<string,string>> upgrades;
        private readonly object gate = new object();

        public SaveSlots(IFrameworkStorage files, ISerializer serializer, int version = 1,
            IReadOnlyDictionary<int,Func<string,string>> upgrades = null)
        {
            this.files = files ?? throw new ArgumentNullException(nameof(files));
            this.serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            this.version = version > 0 ? version : throw new ArgumentOutOfRangeException(nameof(version));
            this.upgrades = upgrades;
        }

        public int[] Slots()
        {
            lock (gate)
            {
                var slots = new SortedSet<int>();
                foreach (string file in files.ListFiles("slots"))
                {
                    string name = file.EndsWith(".bak", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(file) : file;
                    if (name.EndsWith(".save", StringComparison.Ordinal) &&
                        int.TryParse(Path.GetFileNameWithoutExtension(name), out int slot) && slot >= 0)
                    {
                        slots.Add(slot);
                    }
                }
                var ids = new int[slots.Count];
                slots.CopyTo(ids);
                return ids;
            }
        }

        public void Save(int slot, string payload, string metadata = "")
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }
            lock (gate)
            {
                var key = Key(slot);
                bool existing = files.Exists(key) || files.Exists(key + ".bak");
                long time = DateTime.UtcNow.Ticks;
                var doc = existing ? Load(slot) : new SaveDocument { createdUtc = time, version = version };
                doc.updatedUtc = time;
                doc.payload = payload;
                doc.metadata = metadata;
                byte[] data = Encoding.UTF8.GetBytes(serializer.Encode(doc));
                var bytes = new byte[data.Length + 32];
                Hash(data).CopyTo(bytes,0);
                data.CopyTo(bytes,32);
                if (existing && !doc.recovered)
                {
                    files.WriteAllBytes(key + ".bak", files.ReadAllBytes(key));
                }
                files.WriteAllBytes(key, bytes);
            }
        }

        public SaveDocument Load(int slot)
        {
            lock (gate)
            {
                var key = Key(slot);
                SaveDocument doc;
                try { doc = Read(key); }
                catch (Exception e) when ((e is InvalidDataException || e is FileNotFoundException) && files.Exists(key + ".bak"))
                {
                    doc = Read(key + ".bak");
                    doc.recovered = true;
                }
                if (doc.version > version)
                {
                    throw new NotSupportedException("Newer save format " + doc.version);
                }
                while (doc.version < version)
                {
                    if (upgrades == null || !upgrades.TryGetValue(doc.version, out var migrate))
                    {
                        throw new NotSupportedException("Missing migration from " + doc.version);
                    }
                    doc.payload = migrate(doc.payload) ?? throw new InvalidDataException("Migration failed");
                    doc.version++;
                }
                return doc;
            }
        }

        public void Delete(int slot)
        {
            lock (gate)
            {
                var key = Key(slot);
                files.Delete(key + ".bak");
                files.Delete(key);
            }
        }

        private SaveDocument Read(string key)
        {
            if (!files.Exists(key))
            {
                throw new FileNotFoundException("Slot not found",key);
            }
            var bytes = files.ReadAllBytes(key);
            if (bytes.Length <= 32)
            {
                throw new InvalidDataException("Truncated slot " + key);
            }
            var data = new byte[bytes.Length - 32];
            Buffer.BlockCopy(bytes,32,data,0,data.Length);
            var digest = Hash(data);
            for (int i = 0; i < digest.Length; i++)
            {
                if (bytes[i] != digest[i])
                {
                    throw new InvalidDataException("Bad slot checksum " + key);
                }
            }
            SaveDocument result;
            try { result = serializer.Decode<SaveDocument>(Encoding.UTF8.GetString(data)); }
            catch (ArgumentException e) { throw new InvalidDataException(key,e); }
            if (result == null || result.version < 1 || result.payload == null)
            {
                throw new InvalidDataException(key);
            }
            return result;
        }
    }
}
