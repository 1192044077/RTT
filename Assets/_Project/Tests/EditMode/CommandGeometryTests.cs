using NUnit.Framework;
using RTT.Gameplay.Commands;
using UnityEngine;

namespace RTT.Tests.EditMode
{
    public sealed class CommandGeometryTests
    {
        [TestCase(0f, 0f, 0f, 0f)]
        [TestCase(0f, 500f, 0f, 0f)]
        [TestCase(-3f, -20f, 4f, 5f)]
        [TestCase(0f, 8f, -2.5f, 2.5f)]
        [TestCase(0.75f, -50f, 0f, 0.75f)]
        public void FlatDistances_UseOnlyXZAndAreSymmetric(float dx, float dy, float dz, float distance)
        {
            var a = new Vector3(-12f, 2f, 5f);
            var b = a + new Vector3(dx, dy, dz);
            float squared = distance * distance;
            Assert.That(CommandGeometry.FlatDistance(a, b), Is.EqualTo(distance).Within(1e-6f));
            Assert.That(CommandGeometry.FlatDistance(b, a), Is.EqualTo(distance).Within(1e-6f));
            Assert.That(CommandGeometry.FlatSqrDistance(a, b), Is.EqualTo(squared).Within(1e-6f));
            Assert.That(CommandGeometry.FlatSqrDistance(b, a), Is.EqualTo(squared).Within(1e-6f));
        }
    }
}
