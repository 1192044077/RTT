using System;
using NUnit.Framework;
using RTT.Core.Events;

namespace RTT.Tests.EditMode
{
    public sealed class EventBusTests
    {
        private readonly struct Signal
        {
            public readonly int Value;
            public Signal(int value) => Value = value;
        }

        private readonly struct OtherSignal { }

        [TearDown]
        public void ResetBus() => EventBus.ClearAll();

        [Test]
        public void Publish_DeliversPayloadOnlyToMatchingChannel()
        {
            int received = 0;
            EventBus.Subscribe<Signal>(e => received += e.Value);
            EventBus.Subscribe<OtherSignal>(_ => Assert.Fail("Unexpected channel"));
            EventBus.Publish(new Signal(7));
            Assert.That(received, Is.EqualTo(7));
        }

        [Test]
        public void Publish_DispatchesOnceToEachSubscriber()
        {
            int first = 0, second = 0;
            EventBus.Subscribe<Signal>(_ => first++);
            EventBus.Subscribe<Signal>(_ => second++);
            EventBus.Publish(new Signal());
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_TwiceKeepsOtherSubscriberActive()
        {
            int remaining = 0;
            var subscription = EventBus.Subscribe<Signal>(_ => Assert.Fail("Disposed handler ran"));
            EventBus.Subscribe<Signal>(_ => remaining++);
            subscription.Dispose();
            subscription.Dispose();
            Assert.That(subscription.IsActive, Is.False);
            Assert.That(EventBus.GetSubscriberCount<Signal>(), Is.EqualTo(1));
            EventBus.Publish(new Signal());
            Assert.That(remaining, Is.EqualTo(1));
        }

        [Test]
        public void Unsubscribe_RemovesHandlerBeforeNextPublish()
        {
            int calls = 0;
            Action<Signal> handler = _ => calls++;
            EventBus.Subscribe(handler);
            EventBus.Publish(new Signal());
            EventBus.Unsubscribe(handler);
            EventBus.Publish(new Signal());
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void ClearAll_EmptiesChannelsAndAllowsNewSubscriptions()
        {
            int calls = 0;
            EventBus.Subscribe<Signal>(_ => calls++);
            EventBus.Subscribe<OtherSignal>(_ => calls++);
            EventBus.ClearAll();
            Assert.That(EventBus.GetSubscriberCount<Signal>(), Is.Zero);
            Assert.That(EventBus.GetSubscriberCount<OtherSignal>(), Is.Zero);
            EventBus.Publish(new OtherSignal());
            EventBus.Subscribe<Signal>(_ => calls++);
            EventBus.Publish(new Signal());
            Assert.That(calls, Is.EqualTo(1));
        }
    }
}
