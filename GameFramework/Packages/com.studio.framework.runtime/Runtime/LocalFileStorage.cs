using System;
using System.IO;
using GameFramework.Framework;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 本地文件字节存储。key 始终相对构造时给定的根目录，不允许跳出根目录。
    /// </summary>
    public sealed class LocalFileStorage : FrameworkService, IFrameworkStorage
    {
        private readonly string rootDirectory;
        private readonly string rootWithSeparator;
        private readonly StringComparison pathComparison;

        public LocalFileStorage(string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Storage root directory must not be empty.", nameof(rootDirectory));
            }

            string fullRoot = Path.GetFullPath(rootDirectory);
            string pathRoot = Path.GetPathRoot(fullRoot);
            if (!string.Equals(fullRoot, pathRoot, StringComparison.Ordinal))
            {
                fullRoot = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }

            this.rootDirectory = fullRoot;
            // 用归一化后的 fullRoot 构造前缀。Unity 的 persistentDataPath 在 Windows 上可能包含正斜杠，
            // 若使用原始输入，规范化后的目标路径将无法与这个前缀匹配，导致合法 key 被拒绝。
            bool endsWithSeparator = fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                || fullRoot.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal);
            rootWithSeparator = endsWithSeparator ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
            pathComparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            Directory.CreateDirectory(this.rootDirectory);
        }

        public string[] ListFiles(string folder)
        {
            string directory = ResolvePath(folder);
            return Directory.Exists(directory) ? Array.ConvertAll(Directory.GetFiles(directory), Path.GetFileName)
                                               : Array.Empty<string>();
        }

        public bool Exists(string key)
        {
            return File.Exists(ResolvePath(key));
        }

        public byte[] ReadAllBytes(string key)
        {
            return File.ReadAllBytes(ResolvePath(key));
        }

        public void WriteAllBytes(string key, byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            string path = ResolvePath(key);
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Stage on the same volume. Only a completely flushed file can replace the old one.
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(data, 0, data.Length);
                    file.Flush(true);
                }
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            finally { if (File.Exists(temp))
            {
                File.Delete(temp);
            } }
        }

        public bool Delete(string key)
        {
            string path = ResolvePath(key);
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }

        private string ResolvePath(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Storage key must not be empty.", nameof(key));
            }

            if (Path.IsPathRooted(key))
            {
                throw new ArgumentException("Storage key must be relative to the storage root.", nameof(key));
            }

            string fullPath = Path.GetFullPath(Path.Combine(rootDirectory, key));
            if (!fullPath.StartsWith(rootWithSeparator, pathComparison))
            {
                throw new ArgumentException("Storage key resolves outside the storage root.", nameof(key));
            }

            return fullPath;
        }
    }
}
