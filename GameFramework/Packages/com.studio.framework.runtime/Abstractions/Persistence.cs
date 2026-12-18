namespace GameFramework.Framework
{
    public interface ISerializer
    {
        string Encode<T>(T value);
        T Decode<T>(string json);
    }
    public interface IPlatformService
    {
        string Name { get; }
        string DataDirectory { get; }
        bool Online { get; }
    }
}
