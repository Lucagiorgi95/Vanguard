using System;
using System.Collections.Generic;
using Game.Core.Events;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class EventBusTests
    {
        private struct Ping : IGameEvent
        {
            public int Value;
        }

        private struct Pong : IGameEvent
        {
        }

        [Test]
        public void Publish_DeliversEventToSubscriber()
        {
            var bus = new EventBus();
            var received = 0;
            bus.Subscribe<Ping>(e => received = e.Value);

            bus.Publish(new Ping { Value = 7 });

            Assert.AreEqual(7, received);
        }

        [Test]
        public void Publish_WithoutSubscribers_DoesNothing()
        {
            var bus = new EventBus();

            Assert.DoesNotThrow(() => bus.Publish(new Ping()));
        }

        [Test]
        public void Publish_OnlyReachesHandlersOfThatEventType()
        {
            var bus = new EventBus();
            var pongCalls = 0;
            bus.Subscribe<Pong>(_ => pongCalls++);

            bus.Publish(new Ping());

            Assert.AreEqual(0, pongCalls);
        }

        [Test]
        public void Handlers_RunInSubscriptionOrder()
        {
            var bus = new EventBus();
            var order = new List<int>();
            bus.Subscribe<Ping>(_ => order.Add(1));
            bus.Subscribe<Ping>(_ => order.Add(2));
            bus.Subscribe<Ping>(_ => order.Add(3));

            bus.Publish(new Ping());

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, order);
        }

        [Test]
        public void Dispose_Unsubscribes()
        {
            var bus = new EventBus();
            var calls = 0;
            var token = bus.Subscribe<Ping>(_ => calls++);

            token.Dispose();
            token.Dispose(); // Disposing twice is harmless.
            bus.Publish(new Ping());

            Assert.AreEqual(0, calls);
            Assert.AreEqual(0, bus.SubscriberCount<Ping>());
        }

        [Test]
        public void UnsubscribeDuringDispatch_LaterHandlerIsNotCalled()
        {
            var bus = new EventBus();
            IDisposable second = null;
            var secondCalls = 0;
            bus.Subscribe<Ping>(_ => second.Dispose());
            second = bus.Subscribe<Ping>(_ => secondCalls++);

            bus.Publish(new Ping());

            Assert.AreEqual(0, secondCalls);
        }

        [Test]
        public void SubscribeDuringDispatch_NewHandlerRunsFromNextPublish()
        {
            var bus = new EventBus();
            var lateCalls = 0;
            var subscribed = false;
            bus.Subscribe<Ping>(_ =>
            {
                if (!subscribed)
                {
                    subscribed = true;
                    bus.Subscribe<Ping>(__ => lateCalls++);
                }
            });

            bus.Publish(new Ping());
            Assert.AreEqual(0, lateCalls);

            bus.Publish(new Ping());
            Assert.AreEqual(1, lateCalls);
        }

        [Test]
        public void ThrowingHandler_WithSink_OtherHandlersStillRun()
        {
            var errors = new List<Exception>();
            var bus = new EventBus(errors.Add);
            var calls = 0;
            bus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<Ping>(_ => calls++);

            bus.Publish(new Ping());

            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, errors.Count);
        }

        [Test]
        public void ThrowingHandler_WithoutSink_RethrowsAfterAllHandlersRan()
        {
            var bus = new EventBus();
            var calls = 0;
            bus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<Ping>(_ => calls++);

            Assert.Throws<InvalidOperationException>(() => bus.Publish(new Ping()));
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Subscribe_NullHandler_Throws()
        {
            var bus = new EventBus();

            Assert.Throws<ArgumentNullException>(() => bus.Subscribe<Ping>(null));
        }
    }
}
