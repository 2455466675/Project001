using System;
using System.Collections.Generic;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;

namespace Framework.Tests
{
    public sealed class FrameworkEventBusTests
    {
        private sealed class TestLogger : IFrameworkLogger
        {
            public List<Exception> Exceptions { get; } = new List<Exception>();

            public void Info(string message)
            {
            }

            public void Warning(string message)
            {
            }

            public void Error(string message)
            {
            }

            public void Exception(Exception exception, string message = null)
            {
                Exceptions.Add(exception);
            }
        }

        [Test]
        public void SubscribeAndDispose_ControlDelivery()
        {
            FrameworkEventBus bus = new FrameworkEventBus(new TestLogger());
            List<int> received = new List<int>();

            IDisposable first = bus.Subscribe<int>(received.Add);
            IDisposable second = bus.Subscribe<int>(value => received.Add(value * 10));

            bus.Publish(2);
            first.Dispose();
            first.Dispose();
            bus.Publish(3);
            second.Dispose();
            bus.Publish(4);

            Assert.That(received, Is.EqualTo(new[] { 2, 20, 30 }));
        }

        [Test]
        public void Publish_UsesSnapshotWhenHandlersChangeSubscriptions()
        {
            FrameworkEventBus bus = new FrameworkEventBus(new TestLogger());
            List<int> received = new List<int>();
            IDisposable self = null;

            self = bus.Subscribe<int>(value =>
            {
                received.Add(value);
                self.Dispose();
                bus.Publish(2);
            });

            bus.Publish(1);

            Assert.That(received, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Publish_IsIsolatedByEventType()
        {
            FrameworkEventBus bus = new FrameworkEventBus(new TestLogger());
            List<string> received = new List<string>();

            bus.Subscribe<int>(value => received.Add("int:" + value));
            bus.Subscribe<string>(value => received.Add("string:" + value));

            bus.Publish(5);
            bus.Publish("five");

            Assert.That(received, Is.EqualTo(new[] { "int:5", "string:five" }));
        }

        [Test]
        public void Subscribe_RejectsNullHandler()
        {
            FrameworkEventBus bus = new FrameworkEventBus(new TestLogger());

            Assert.Throws<ArgumentNullException>(() => bus.Subscribe<int>(null));
        }

        [Test]
        public void Publish_WhenHandlerThrows_LogsAndContinuesWithOtherHandlers()
        {
            TestLogger logger = new TestLogger();
            FrameworkEventBus bus = new FrameworkEventBus(logger);
            int received = 0;

            bus.Subscribe<int>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<int>(_ => received++);

            Assert.DoesNotThrow(() => bus.Publish(1));
            Assert.That(received, Is.EqualTo(1));
            Assert.That(logger.Exceptions.Count, Is.EqualTo(1));
        }
    }
}
