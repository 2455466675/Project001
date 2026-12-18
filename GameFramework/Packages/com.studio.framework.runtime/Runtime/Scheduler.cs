using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    public sealed class Scheduler : IScheduler, IDisposable
    {
        private sealed class Job
        {
            public double Due, Period;
            public Action Action;
        }

        private readonly List<Job> jobs = new List<Job>();
        private readonly IFrameworkLogger log;
        private bool ticking, disposed;

        public TimeDomain Clock { get; } = new TimeDomain();
        public int Count { get; private set; }

        public Scheduler(IFrameworkLogger log) => this.log = log ?? throw new ArgumentNullException(nameof(log));

        public IDisposable Delay(double seconds, Action action) => Add(seconds, 0, action);

        public IDisposable NextFrame(Action action) => Delay(0, action);

        public IDisposable Repeat(double seconds, Action action) => seconds > 0
            ? Add(seconds, seconds, action) : throw new ArgumentOutOfRangeException(nameof(seconds));

        public void Dispose()
        {
            disposed = true;
            foreach (var job in jobs)
            {
                job.Action = null;
            }
            Count = 0;
            if (!ticking)
            {
                jobs.Clear();
            }
        }

        public void Tick(float seconds)
        {
            if (disposed || Clock.Paused || Clock.Rate == 0)
            {
                return;
            }
            if (ticking)
            {
                throw new InvalidOperationException("Nested tick");
            }
            Clock.Advance(seconds);
            ticking = true;
            try
            {
                int count = jobs.Count;
                for (int i = 0; i < count; i++)
                {
                    var job = jobs[i];
                    var invoke = job.Action;
                    if (invoke == null || job.Due > Clock.Elapsed)
                    {
                        continue;
                    }
                    if (job.Period == 0)
                    {
                        Cancel(job);
                    }
                    else
                    {
                        job.Due += job.Period * (1 + Math.Floor((Clock.Elapsed - job.Due) / job.Period));
                    }
                    try { invoke(); } catch (Exception e) { log.Exception(e); }
                }
            }
            finally { ticking = false; jobs.RemoveAll(job => job.Action == null); }
        }

        private IDisposable Add(double seconds, double period, Action action)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(Scheduler));
            }
            if (!(seconds >= 0) || double.IsInfinity(seconds))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds));
            }
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }
            var job = new Job { Due = Clock.Elapsed + seconds, Period = period, Action = action };
            jobs.Add(job);
            ++Count;
            return new Subscription(() => Cancel(job));
        }

        private void Cancel(Job job)
        {
            if (job.Action == null)
            {
                return;
            }
            --Count;
            job.Action = null;
            if (!ticking)
            {
                jobs.Remove(job);
            }
        }
    }
}
