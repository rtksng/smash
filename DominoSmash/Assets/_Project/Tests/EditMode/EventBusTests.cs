using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DominoSmash.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DominoSmash.Tests.EditMode
{
    public sealed class EventBusTests
    {
        private struct Ping
        {
            public int Value;
        }

        private struct Pong
        {
            public string Text;
        }

        private EventBus _bus;
        private LogLevel _previousLogLevel;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            // The throwing-handler test expects the error that Log.Exception writes, so make sure it is not filtered.
            _previousLogLevel = Log.MinimumLevel;
            Log.MinimumLevel = LogLevel.Info;
        }

        [TearDown]
        public void TearDown()
        {
            Log.MinimumLevel = _previousLogLevel;
        }

        [Test]
        public void Publish_DeliversEventToSubscriber()
        {
            var received = new List<int>();
            _bus.Subscribe<Ping>(e => received.Add(e.Value));

            _bus.Publish(new Ping { Value = 7 });

            CollectionAssert.AreEqual(new[] { 7 }, received);
        }

        [Test]
        public void Publish_WithoutSubscribers_DoesNothing()
        {
            Assert.DoesNotThrow(() => _bus.Publish(new Ping { Value = 1 }));
        }

        [Test]
        public void Publish_OnlyReachesSubscribersOfThatEventType()
        {
            int pings = 0;
            var pongs = new List<string>();
            _bus.Subscribe<Ping>(e => pings++);
            _bus.Subscribe<Pong>(e => pongs.Add(e.Text));

            _bus.Publish(new Pong { Text = "hello" });

            Assert.AreEqual(0, pings);
            CollectionAssert.AreEqual(new[] { "hello" }, pongs);
        }

        [Test]
        public void MultipleSubscribers_AllReceive_InSubscriptionOrder()
        {
            var order = new List<string>();
            _bus.Subscribe<Ping>(e => order.Add("first"));
            _bus.Subscribe<Ping>(e => order.Add("second"));
            _bus.Subscribe<Ping>(e => order.Add("third"));

            _bus.Publish(new Ping());

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, order);
        }

        [Test]
        public void Unsubscribe_StopsDelivery()
        {
            int count = 0;
            Action<Ping> handler = e => count++;
            _bus.Subscribe(handler);
            _bus.Publish(new Ping());

            _bus.Unsubscribe(handler);
            _bus.Publish(new Ping());

            Assert.AreEqual(1, count);
        }

        [Test]
        public void DisposingSubscription_StopsDelivery_AndIsIdempotent()
        {
            int count = 0;
            IDisposable subscription = _bus.Subscribe<Ping>(e => count++);
            _bus.Publish(new Ping());

            subscription.Dispose();
            Assert.DoesNotThrow(() => subscription.Dispose());
            _bus.Publish(new Ping());

            Assert.AreEqual(1, count);
        }

        [Test]
        public void ThrowingHandler_IsLogged_AndOtherHandlersStillRun()
        {
            var received = new List<string>();
            _bus.Subscribe<Ping>(e => received.Add("before"));
            _bus.Subscribe<Ping>(e => throw new InvalidOperationException("handler boom"));
            _bus.Subscribe<Ping>(e => received.Add("after"));

            // Log.Exception writes an error line, then the exception itself.
            LogAssert.Expect(LogType.Error, new Regex("handler boom"));
            LogAssert.Expect(LogType.Exception, new Regex("handler boom"));
            Assert.DoesNotThrow(() => _bus.Publish(new Ping()));

            CollectionAssert.AreEqual(new[] { "before", "after" }, received);
        }

        [Test]
        public void HandlerUnsubscribingItselfDuringPublish_IsSafe()
        {
            int selfCount = 0;
            int otherCount = 0;
            IDisposable self = null;
            self = _bus.Subscribe<Ping>(e =>
            {
                selfCount++;
                self.Dispose();
            });
            _bus.Subscribe<Ping>(e => otherCount++);

            Assert.DoesNotThrow(() => _bus.Publish(new Ping()));
            _bus.Publish(new Ping());

            Assert.AreEqual(1, selfCount, "The handler sees the event it unsubscribed in, and nothing after");
            Assert.AreEqual(2, otherCount, "Other handlers are unaffected");
        }

        [Test]
        public void HandlerUnsubscribingAnotherDuringPublish_IsSafe_AndStopsLaterDelivery()
        {
            int victimCount = 0;
            Action<Ping> victim = e => victimCount++;
            _bus.Subscribe<Ping>(e => _bus.Unsubscribe(victim));
            _bus.Subscribe(victim);

            Assert.DoesNotThrow(() => _bus.Publish(new Ping()));
            int afterFirstPublish = victimCount;
            _bus.Publish(new Ping());

            Assert.LessOrEqual(afterFirstPublish, 1);
            Assert.AreEqual(afterFirstPublish, victimCount, "An unsubscribed handler must not receive later events");
        }

        [Test]
        public void HandlerSubscribingDuringPublish_IsSafe_AndReceivesLaterEvents()
        {
            int lateCount = 0;
            bool added = false;
            _bus.Subscribe<Ping>(e =>
            {
                if (added) return;
                added = true;
                _bus.Subscribe<Ping>(x => lateCount++);
            });

            Assert.DoesNotThrow(() => _bus.Publish(new Ping()));
            int afterFirstPublish = lateCount;
            _bus.Publish(new Ping());

            Assert.AreEqual(afterFirstPublish + 1, lateCount);
        }

        [Test]
        public void Subscribe_NullHandler_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _bus.Subscribe<Ping>(null));
        }

        [Test]
        public void Clear_RemovesAllSubscribers()
        {
            int count = 0;
            _bus.Subscribe<Ping>(e => count++);
            _bus.Subscribe<Pong>(e => count++);

            _bus.Clear();
            _bus.Publish(new Ping());
            _bus.Publish(new Pong());

            Assert.AreEqual(0, count);
        }

        [Test]
        public void SubscriptionBag_ReleasesEverySubscription()
        {
            int count = 0;
            var bag = new SubscriptionBag();
            bag.Add(_bus.Subscribe<Ping>(e => count++));
            bag.Add(_bus.Subscribe<Pong>(e => count++));
            bag.Add(null);

            bag.Dispose();
            _bus.Publish(new Ping());
            _bus.Publish(new Pong());

            Assert.AreEqual(0, count);
        }
    }
}
