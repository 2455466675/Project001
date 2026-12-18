using System;
using System.Text;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    [Serializable]
    public sealed class PCSettings
    {
        public static PCSettings Defaults() => new PCSettings
        {
            width = Screen.width, height = Screen.height, mode = Screen.fullScreenMode
        };

        public int width, height;
        public FullScreenMode mode;
        public float volume = 1;
        public string language = "en", pauseKey = "<Keyboard>/escape";

        public PCSettings Copy() => (PCSettings)MemberwiseClone();
    }
    public interface ISettingsService
    {
        PCSettings Current { get; }
        void Preview(PCSettings draft);
        void Apply();
        void Cancel();
    }
    public sealed class SettingsService : ISettingsService, IDisposable
    {
        private const string Key = "preferences.json";

        private static bool Valid(PCSettings data) => data != null && data.width > 0 && data.height > 0 &&
            data.volume >= 0 && data.volume <= 1 && !string.IsNullOrEmpty(data.language) &&
            !string.IsNullOrEmpty(data.pauseKey) && Enum.IsDefined(typeof(FullScreenMode),data.mode);

        private readonly IFrameworkStorage files;
        private readonly ISerializer json;
        private readonly IScheduler timer;
        private readonly Action<PCSettings> display;
        private PCSettings saved, preview;
        private IDisposable rollback;

        public PCSettings Current => (preview ?? saved).Copy();
        public bool Pending => rollback != null;
        public event Action Reverted;

        public SettingsService(IFrameworkStorage files, ISerializer json, IScheduler timer,
            PCSettings defaults, Action<PCSettings> display)
        {
            this.files = files;
            this.json = json;
            this.timer = timer;
            this.display = display;
            saved = defaults.Copy();
            if (files.Exists(Key))
            {
                try
                {
                    var data = json.Decode<PCSettings>(Encoding.UTF8.GetString(files.ReadAllBytes(Key)));
                    if (Valid(data))
                    {
                        saved = data;
                    }
                }
                catch (ArgumentException) { Debug.LogWarning("Invalid preferences, using defaults"); }
            }
            display(saved.Copy());
        }

        public void Preview(PCSettings draft)
        {
            if (!Valid(draft))
            {
                throw new ArgumentException(nameof(draft));
            }
            rollback?.Dispose();
            rollback = null;
            preview = draft.Copy();
            if (draft.width != saved.width || draft.height != saved.height || draft.mode != saved.mode)
            {
                rollback = timer.Delay(15, () => { Cancel(); Reverted?.Invoke(); });
            }
            display(preview.Copy());
        }

        public void Apply()
        {
            if (preview == null)
            {
                return;
            }
            files.WriteAllBytes(Key,Encoding.UTF8.GetBytes(json.Encode(preview)));
            saved = preview;
            preview = null;
            rollback?.Dispose();
            rollback = null;
        }

        public void Cancel()
        {
            rollback?.Dispose();
            rollback = null;
            preview = null;
            display(saved.Copy());
        }

        public void Dispose()
        {
            if (preview != null)
            {
                Cancel();
            }
            Reverted = null;
        }
    }
}
