namespace GameFramework.Framework
{
    /// <summary>
    /// 由宿主显式驱动的一帧更新。服务按启动顺序调用。
    /// </summary>
    public interface IFrameworkUpdatable
    {
        void Update(float deltaTime);
    }

    public interface IFrameworkFixedUpdatable
    {
        void FixedUpdate(float fixedDeltaTime);
    }

    public interface IFrameworkLateUpdatable
    {
        void LateUpdate(float deltaTime);
    }
}
