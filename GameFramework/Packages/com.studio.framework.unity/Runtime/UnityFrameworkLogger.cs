using System;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    public sealed class UnityFrameworkLogger : FrameworkService, IFrameworkLogger
    {
        private const string Prefix = "[Framework] ";

        private readonly string file;

        public UnityFrameworkLogger(string file = null) => this.file = file;

        public void Info(string message)
        {
            Record("INFO", message);
            Debug.Log(Prefix + message);
        }

        public void Warning(string message)
        {
            Record("WARN", message);
            Debug.LogWarning(Prefix + message);
        }

        public void Error(string message)
        {
            Record("ERROR", message);
            Debug.LogError(Prefix + message);
        }

        public void Exception(Exception exception, string message = null)
        {
            if (exception == null)
            {
                Error(message ?? "Unknown framework exception.");
                return;
            }

            if (!string.IsNullOrEmpty(message))
            {
                Error(message);
            }

            Record("EXCEPTION", exception.ToString());
            Debug.LogException(exception);
        }

        private void Record(string level, string message)
        {
            if (file == null)
            {
                return;
            }
            try { System.IO.File.AppendAllText(file, $"{DateTime.UtcNow:O} {level} {message}{Environment.NewLine}"); }
            catch (System.IO.IOException e) { Debug.LogWarning(e.Message); }
            catch (UnauthorizedAccessException e) { Debug.LogWarning(e.Message); }
        }
    }
}
