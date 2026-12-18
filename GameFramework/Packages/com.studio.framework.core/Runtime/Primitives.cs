using System;
using System.Collections.Generic;
using System.Threading;

namespace GameFramework.Framework
{
    public sealed class Subscription : IDisposable
    {
        private Action release;

        public Subscription(Action release) => this.release = release ?? throw new ArgumentNullException(nameof(release));

        public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
    }

    public sealed class TimeDomain
    {
        private float rate = 1;

        public double Elapsed { get; private set; }
        public float Delta { get; private set; }
        public bool Paused { get; set; }
        public float Rate
        {
            get => rate;
            set => rate = value >= 0 && !float.IsInfinity(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        public void Advance(float seconds)
        {
            if (!(seconds >= 0) || float.IsInfinity(seconds))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }
            Delta = Paused ? 0 : seconds * rate;
            Elapsed += Delta;
        }
    }

    public interface IState
    {
        void Enter();
        void Tick(float delta);
        void Exit();
    }

    public sealed class StateMachine : IDisposable
    {
        private bool changing;

        public IState Current { get; private set; }

        public void Dispose() => Switch(null);

        public void Switch(IState next)
        {
            if (changing)
            {
                throw new InvalidOperationException("Nested transition");
            }
            if (ReferenceEquals(Current, next))
            {
                return;
            }
            changing = true;
            try
            {
                Current?.Exit();
                Current = null;
                next?.Enter();
                Current = next;
            }
            finally { changing = false; }
        }

        public void Tick(float delta) => Current?.Tick(delta);
    }

    public sealed class ObjectPool<T> where T : class
    {
        private sealed class Identity : IEqualityComparer<T>
        {
            public bool Equals(T a, T b) => ReferenceEquals(a,b);

            public int GetHashCode(T item) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
        }

        private readonly Stack<T> free = new Stack<T>();
        private readonly HashSet<T> leased = new HashSet<T>(new Identity());
        private readonly Func<T> factory;
        private readonly Action<T> reset;
        private readonly int capacity;

        public int Active => leased.Count;
        public int Available => free.Count;

        public ObjectPool(Func<T> factory, int capacity = 32, Action<T> reset = null)
        {
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.reset = reset;
            this.capacity = capacity >= 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        public T Rent()
        {
            T item = free.Count > 0 ? free.Pop() : factory();
            if (item == null || !leased.Add(item))
            {
                throw new InvalidOperationException("Factory must return a fresh object");
            }
            return item;
        }

        public void Return(T item)
        {
            if (!leased.Remove(item))
            {
                throw new ArgumentException("Not leased from this pool");
            }
            reset?.Invoke(item);
            if (free.Count < capacity)
            {
                free.Push(item);
            }
            else
            {
                (item as IDisposable)?.Dispose();
            }
        }

        public void Clear()
        {
            while (free.Count > 0)
            {
                (free.Pop() as IDisposable)?.Dispose();
            }
        }
    }

    // Xorshift32 uses an explicit nonzero state for reproducible sequences across runtimes.
    public sealed class RandomStream
    {
        private uint state;

        public uint State
        {
            get => state;
            set => state = value == 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
        }

        public RandomStream(uint seed) => State = seed;

        public uint Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            return state ^= state << 5;
        }

        public float Unit() => (Next() >> 8) / 16777216f;
    }

    public sealed class RingBuffer<T>
    {
        private readonly T[] items;
        private int cursor;

        public int Count { get; private set; }
        public T this[int i] => i >= 0 && i < Count
            ? items[(cursor + items.Length - Count + i) % items.Length] : throw new IndexOutOfRangeException();

        public RingBuffer(int size) => items = size > 0 ? new T[size] : throw new ArgumentOutOfRangeException(nameof(size));

        public void Push(T value)
        {
            items[cursor] = value;
            cursor = (cursor + 1) % items.Length;
            Count = Math.Min(Count + 1, items.Length);
        }
    }

    public static class Ranges
    {
        public static float Lerp(float start, float end, float t) => start + (end - start) * Math.Min(1f, Math.Max(0f,t));
    }
}
