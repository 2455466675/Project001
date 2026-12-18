using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    public sealed class ConfigStore
    {
        private readonly IAssetService assets;
        private readonly ISerializer serializer;
        private readonly Dictionary<(Type,string),object> cache = new Dictionary<(Type,string),object>();

        public ConfigStore(IAssetService assets, ISerializer serializer)
        {
            this.assets = assets;
            this.serializer = serializer;
        }

        public async UniTask<T> ReadAsync<T>(string key, Func<T,bool> validate, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (cache.TryGetValue((typeof(T),key),out object existing))
            {
                return (T)existing;
            }
            using var data = await assets.LoadAsync<TextAsset>(key,token);
            var parsed = serializer.Decode<T>(data.Asset.text);
            if (parsed == null || !validate(parsed))
            {
                throw new FormatException(key);
            }
            cache[(typeof(T),key)] = parsed;
            return parsed;
        }

        public void Clear() => cache.Clear();
    }

    [Serializable] public sealed class Catalog
    {
        [Serializable] public sealed class Line { public string key, language, value; }

        public Line[] entries;
    }
    public sealed class Localization
    {
        private readonly Dictionary<(string,string),string> table = new Dictionary<(string,string),string>();
        private readonly Dictionary<string,Font> fonts = new Dictionary<string,Font>();
        public readonly Observable<string> Language = new Observable<string>("en");

        public Font Font => fonts.TryGetValue(Language.Value,out var font) ? font : null;

        public Localization(Catalog catalog)
        {
            foreach (var line in catalog.entries)
            {
                if (string.IsNullOrWhiteSpace(line.key) || string.IsNullOrEmpty(line.language) || line.value == null)
                {
                    throw new FormatException("Missing catalog field");
                }
                table.Add((line.language,line.key),line.value);
            }
        }

        public void SetFont(string locale, Font font) => fonts[locale] = font;

        public string Text(string key, params object[] args)
        {
            if (!table.TryGetValue((Language.Value,key),out string text) && !table.TryGetValue(("en",key),out text))
            {
                return "["+key+"]";
            }
            return args.Length == 0 ? text : string.Format(text,args);
        }
    }
    public sealed class Observable<T>
    {
        private T value;

        public T Value
        {
            get => value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(this.value,value))
                {
                    return;
                }
                this.value = value;
                changed?.Invoke(value);
            }
        }
        private event Action<T> changed;

        public Observable(T initial) => value = initial;

        public IDisposable Bind(Action<T> apply)
        {
            apply(value);
            changed += apply;
            return new Subscription(() => changed -= apply);
        }
    }

    public sealed class LoadProgress
    {
        public readonly Observable<float> Value = new Observable<float>(0);
        private readonly float[] tasks;

        public LoadProgress(int count) => tasks = count > 0 ? new float[count] : throw new ArgumentOutOfRangeException(nameof(count));

        public IProgress<float> Task(int index) => Cysharp.Threading.Tasks.Progress.Create<float>(v =>
        {
            tasks[index] = Mathf.Clamp01(v);
            float sum = 0;
            foreach (float x in tasks)
            {
                sum += x;
            }
            Value.Value = sum / tasks.Length;
        });
    }
}
