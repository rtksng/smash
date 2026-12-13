using System.Collections.Generic;
using DominoSmash.Core;
using NUnit.Framework;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    public sealed class DeterministicRandomTests
    {
        private const int Draws = 10000;

        [Test]
        public void SameSeed_ProducesSameSequence()
        {
            var a = new DeterministicRandom(12345UL);
            var b = new DeterministicRandom(12345UL);
            for (int i = 0; i < 1000; i++)
            {
                Assert.AreEqual(a.NextUInt(), b.NextUInt(), "Sequences diverged at draw " + i);
            }
        }

        [Test]
        public void Reset_RestartsTheSequence()
        {
            var random = new DeterministicRandom(77UL);
            var first = new List<uint>();
            for (int i = 0; i < 16; i++) first.Add(random.NextUInt());

            random.Reset(77UL);
            for (int i = 0; i < 16; i++) Assert.AreEqual(first[i], random.NextUInt(), "Draw " + i + " after Reset");
        }

        [Test]
        public void Seed1_MatchesReferenceSequence()
        {
            // Values from an independent re-implementation of the same xorshift64* generator. The game, the level
            // validator and recorded solutions rely on identical sequences, so the algorithm must never drift.
            var random = new DeterministicRandom(1UL);
            Assert.AreEqual(4219605471u, random.NextUInt());
            Assert.AreEqual(2326947610u, random.NextUInt());
            Assert.AreEqual(4089549330u, random.NextUInt());
        }

        [TestCase(1UL, 2UL)]
        [TestCase(0UL, 1UL)]
        [TestCase(41UL, 42UL)]
        [TestCase(ulong.MaxValue, ulong.MaxValue - 1)]
        public void DifferentSeeds_ProduceDifferentSequences(ulong seedA, ulong seedB)
        {
            var a = new DeterministicRandom(seedA);
            var b = new DeterministicRandom(seedB);
            int equal = 0;
            for (int i = 0; i < 100; i++)
            {
                if (a.NextUInt() == b.NextUInt()) equal++;
            }

            Assert.Less(equal, 5, "Seeds " + seedA + " and " + seedB + " should give unrelated sequences");
        }

        [Test]
        public void NextFloat_IsInUnitInterval()
        {
            var random = new DeterministicRandom(3UL);
            for (int i = 0; i < Draws; i++)
            {
                Assert.That(random.NextFloat(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f), "draw " + i);
            }
        }

        [TestCase(-3.5f, 7.25f)]
        [TestCase(0f, 1f)]
        [TestCase(-100f, -99f)]
        public void RangeFloat_StaysWithinBounds_AndCoversThem(float min, float max)
        {
            var random = new DeterministicRandom(2024UL);
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            for (int i = 0; i < Draws; i++)
            {
                float value = random.Range(min, max);
                // Float rounding can land exactly on max (e.g. seed 12345 in [-100, -99]), so both ends are inclusive.
                Assert.That(value, Is.InRange(min, max), "draw " + i);
                lowest = Mathf.Min(lowest, value);
                highest = Mathf.Max(highest, value);
            }

            float onePercent = (max - min) * 0.01f;
            Assert.Less(lowest, min + onePercent, "Draws should reach the bottom of the range");
            Assert.Greater(highest, max - onePercent, "Draws should reach the top of the range");
        }

        [TestCase(-3, 4)]
        [TestCase(0, 1)]
        [TestCase(10, 13)]
        public void RangeInt_StaysWithinBounds_AndHitsEveryValue(int min, int maxExclusive)
        {
            var random = new DeterministicRandom(99UL);
            var seen = new HashSet<int>();
            for (int i = 0; i < Draws; i++)
            {
                int value = random.Range(min, maxExclusive);
                Assert.That(value, Is.GreaterThanOrEqualTo(min).And.LessThan(maxExclusive), "draw " + i);
                seen.Add(value);
            }

            Assert.AreEqual(maxExclusive - min, seen.Count, "Every value in [min, maxExclusive) should occur");
        }

        [Test]
        public void RangeInt_EmptyRange_ReturnsMin()
        {
            var random = new DeterministicRandom(5UL);
            Assert.AreEqual(7, random.Range(7, 7));
            Assert.AreEqual(7, random.Range(7, 3));
        }

        [Test]
        public void Chance_ZeroNeverHappens_OneAlwaysHappens()
        {
            var random = new DeterministicRandom(8UL);
            for (int i = 0; i < 1000; i++)
            {
                Assert.IsFalse(random.Chance(0f));
                Assert.IsTrue(random.Chance(1f));
            }
        }

        [Test]
        public void SphereSamples_HaveExpectedLength()
        {
            var random = new DeterministicRandom(11UL);
            for (int i = 0; i < 1000; i++)
            {
                Assert.AreEqual(1f, random.OnUnitSphere().magnitude, 1e-4f, "OnUnitSphere draw " + i);
                Assert.LessOrEqual(random.InsideUnitSphere().magnitude, 1f + 1e-4f, "InsideUnitSphere draw " + i);
            }
        }

        [TestCase("", 0xcbf29ce484222325UL)]
        [TestCase("a", 0xaf63dc4c8601ec8cUL)]
        [TestCase("foobar", 0x85944171f73967e8UL)]
        public void HashString_MatchesFnv1a64ReferenceValues(string text, ulong expected)
        {
            Assert.AreEqual(expected, DeterministicRandom.HashString(text));
        }

        [Test]
        public void HashString_IsStable_AndDistinguishesInputs()
        {
            Assert.AreEqual(DeterministicRandom.HashString("daily/9500"), DeterministicRandom.HashString("daily/9500"));

            string[] inputs = { "daily/9500", "daily/9501", "a", "b", "ab", "ba", "level-01", "level-10" };
            var hashes = new HashSet<ulong>();
            foreach (string input in inputs) hashes.Add(DeterministicRandom.HashString(input));
            Assert.AreEqual(inputs.Length, hashes.Count, "Every distinct input should hash differently");
        }

        [Test]
        public void HashString_Null_IsSafe()
        {
            Assert.AreEqual(DeterministicRandom.HashString(""), DeterministicRandom.HashString(null));
        }
    }
}
