using System;

namespace GameFramework.Framework
{
    public interface IFrameworkLogger
    {
        void Info(string message);

        void Warning(string message);

        void Error(string message);

        void Exception(Exception exception, string message = null);
    }
}
