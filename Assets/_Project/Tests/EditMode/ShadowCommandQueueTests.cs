using NUnit.Framework;
using RTT.Core;
using RTT.Gameplay.Commands;
using UnityEngine;
using Entry = RTT.Gameplay.Commands.ShadowCommandQueue.Entry;

namespace RTT.Tests.EditMode
{
    public sealed class ShadowCommandQueueTests
    {
        private sealed class TestCommand : ICommand
        {
            public HeroId Hero { get; }
            public SkillType Skill => SkillType.None;
            public CommandPreviewData Preview => CommandPreviewData.None;
            public TestCommand(HeroId hero) => Hero = hero;
            public bool CanExecute() => true;
            public void Execute() => Assert.Fail("Queue must not execute commands");
            public CommandStatus Tick(float deltaTime) => CommandStatus.Succeeded;
            public void Cancel() { }
        }

        private ShadowCommandQueue _queue;

        [SetUp]
        public void CreateQueue() => _queue = new ShadowCommandQueue();

        private Entry Enqueue(HeroId hero)
        {
            var entry = new Entry(new TestCommand(hero), SkillType.None, Vector3.right, GuardIds.None);
            Assert.That(_queue.TrySet(hero, entry, out bool replaced), Is.True);
            Assert.That(replaced, Is.False);
            return entry;
        }

        [Test]
        public void Peek_ReturnsCommandWithoutConsumingSlot()
        {
            Assert.That(_queue.HasAny, Is.False);
            var original = Enqueue(HeroId.Blade);
            Assert.That(_queue.TryPeek(HeroId.Blade, out var entry), Is.True);
            Assert.That(entry.Command, Is.SameAs(original.Command));
            Assert.That(_queue.Count, Is.EqualTo(1));
            Assert.That(_queue.HasAny, Is.True);
        }

        [Test]
        public void Set_SameHeroReplacesCommandAndTargetWithoutGrowingQueue()
        {
            Enqueue(HeroId.Crow);
            var next = new Entry(new TestCommand(HeroId.Crow), SkillType.None, Vector3.back, GuardIds.None);
            Assert.That(_queue.TrySet(HeroId.Crow, next, out bool replaced), Is.True);
            Assert.That(replaced, Is.True);
            Assert.That(_queue.Count, Is.EqualTo(1));
            Assert.That(_queue.TryPeek(HeroId.Crow, out var actual), Is.True);
            Assert.That(actual.Command, Is.SameAs(next.Command));
            Assert.That(actual.TargetPosition, Is.EqualTo(next.TargetPosition));
        }

        [Test]
        public void Take_ConsumesEachHeroIndependentlyAndOnlyOnce()
        {
            var blade = Enqueue(HeroId.Blade);
            var crow = Enqueue(HeroId.Crow);
            Assert.That(_queue.Count, Is.EqualTo(2));
            Assert.That(_queue.TryTake(HeroId.Crow, out var first), Is.True);
            Assert.That(first.Command, Is.SameAs(crow.Command));
            Assert.That(_queue.TryTake(HeroId.Crow, out _), Is.False);
            Assert.That(_queue.Count, Is.EqualTo(1));
            Assert.That(_queue.TryTake(HeroId.Blade, out var second), Is.True);
            Assert.That(second.Command, Is.SameAs(blade.Command));
            Assert.That(_queue.Count, Is.Zero);
            Assert.That(_queue.HasAny, Is.False);
        }

        [Test]
        public void Clear_RemovesOnlyRequestedHero()
        {
            Enqueue(HeroId.Blade);
            var crow = Enqueue(HeroId.Crow);
            Assert.That(_queue.Clear(HeroId.Blade), Is.True);
            Assert.That(_queue.Clear(HeroId.Blade), Is.False);
            Assert.That(_queue.TryPeek(HeroId.Blade, out _), Is.False);
            Assert.That(_queue.TryPeek(HeroId.Crow, out var remaining), Is.True);
            Assert.That(remaining.Command, Is.SameAs(crow.Command));
            Assert.That(_queue.Count, Is.EqualTo(1));
        }

        [Test]
        public void ClearAll_EmptiesBothSlotsAndAllowsReuse()
        {
            Enqueue(HeroId.Blade);
            Enqueue(HeroId.Crow);
            _queue.ClearAll();
            Assert.That(_queue.TryTake(HeroId.Blade, out _), Is.False);
            Assert.That(_queue.TryTake(HeroId.Crow, out _), Is.False);
            Assert.That(_queue.HasAny, Is.False);
            Assert.That(_queue.Count, Is.Zero);
            Enqueue(HeroId.Blade);
        }
    }
}
