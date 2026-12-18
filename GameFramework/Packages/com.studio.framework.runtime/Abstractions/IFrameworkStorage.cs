namespace GameFramework.Framework
{
    /// <summary>
    /// 原始字节存取
    /// </summary>
    public interface IFrameworkStorage
    {
        bool Exists(string key);

        byte[] ReadAllBytes(string key);

        void WriteAllBytes(string key, byte[] data);

        bool Delete(string key);

        /// <summary>
        /// 列出目录直接包含的文件名。返回值不含路径前缀和子目录；目录不存在时返回空数组。
        /// 目录使用与其他存储键相同的相对路径规则。
        /// </summary>
        string[] ListFiles(string folder);
    }
}
