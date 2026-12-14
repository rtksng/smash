using System.Collections.Generic;
using DominoSmash.Levels;
using NUnit.Framework;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>Structural (physics-free) checks done by <see cref="LevelValidation.Validate"/>.</summary>
    public sealed class LevelValidationTests
    {
        private static string Describe(List<string> problems)
        {
            return problems.Count == 0 ? "(no problems)" : string.Join(" | ", problems);
        }

        private static void AssertProblem(LevelDefinition level, string fragment)
        {
            List<string> problems = LevelValidation.Validate(level);
            Assert.IsTrue(problems.Exists(p => p.Contains(fragment)), "Expected a problem containing \"" + fragment + "\", got: " + Describe(problems));
        }

        [Test]
        public void WellFormedLevel_HasNoProblems()
        {
            List<string> problems = LevelValidation.Validate(TestData.SampleLevel());
            Assert.IsEmpty(problems, Describe(problems));
        }

        [Test]
        public void NullLevel_IsReported()
        {
            CollectionAssert.IsNotEmpty(LevelValidation.Validate(null));
        }

        [Test]
        public void MissingIdAndName_AreFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.id = "";
            level.name = null;

            AssertProblem(level, "Missing level id");
            AssertProblem(level, "Missing level name");
        }

        [Test]
        public void LevelWithoutTargets_IsFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects.RemoveAll(o => o.EffectiveRole == ObjectRoles.Target);

            AssertProblem(level, "requires clearing targets but has none");
        }

        [Test]
        public void EndlessLevelWithoutTargets_IsAllowed()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects.RemoveAll(o => o.EffectiveRole == ObjectRoles.Target);
            level.mode = LevelModes.Endless;

            List<string> problems = LevelValidation.Validate(level);
            Assert.IsEmpty(problems, Describe(problems));
        }

        [Test]
        public void DuplicateObjectIds_AreFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects.Add(new LevelObjectDefinition { id = "plate-1", type = LevelObjectTypes.Block, material = MaterialIds.Stone });

            AssertProblem(level, "Duplicate object id: plate-1");
        }

        [Test]
        public void ObjectWithoutId_IsFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects.Add(new LevelObjectDefinition { id = "" });

            AssertProblem(level, "Object 3 has no id");
        }

        [Test]
        public void LinksToUnknownObjects_AreFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.links.Add(new LinkDefinition { from = "ghost", to = "target-1" });
            level.links.Add(new LinkDefinition { from = "plate-1", to = "phantom" });

            AssertProblem(level, "source 'ghost' does not exist");
            AssertProblem(level, "destination 'phantom' does not exist");
        }

        [Test]
        public void NegativeLinkDelay_IsFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.links[0].delay = -0.5f;

            AssertProblem(level, "negative delay");
        }

        [Test]
        public void UnknownTypeAndMaterial_AreFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects[1].type = "trampoline";
            level.objects[1].material = "cheese";

            AssertProblem(level, "unknown type 'trampoline'");
            AssertProblem(level, "unknown material 'cheese'");
        }

        [TestCase(0f, 1f, 1f)]
        [TestCase(1f, -2f, 1f)]
        [TestCase(1f, 1f, 0.005f)]
        public void NonPositiveSize_IsFlagged(float x, float y, float z)
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects[0].size = new Vector3(x, y, z);

            AssertProblem(level, "target-1: size must be positive");
        }

        [Test]
        public void HugeSize_IsFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects[0].size = new Vector3(1f, 100f, 1f);

            AssertProblem(level, "size is unreasonably large");
        }

        [Test]
        public void ObjectBelowTheKillHeight_IsFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.objects[2].position = new Vector3(0f, level.arena.killY - 1f, 0f);

            AssertProblem(level, "mover-1: starts below the kill height");
        }

        [TestCase(0f)]
        [TestCase(-0.5f)]
        [TestCase(-80f)]
        public void GravityOutOfRange_IsFlagged(float gravity)
        {
            LevelDefinition level = TestData.SampleLevel();
            level.gravity = gravity;

            AssertProblem(level, "Gravity out of range");
        }

        [Test]
        public void ImpossibleAllowanceAndSimultaneousShots_AreRejected()
        {
            var level = TestData.SampleLevel();
            level.ballLimit = 1;
            level.solution.shots.Add(new RecordedShot());
            level.solution.shots.Add(new RecordedShot { step = 1 });
            AssertProblem(level, "exceeds ball allowance");
            AssertProblem(level, "shot timing");
            level.ballLimit = 0;
            AssertProblem(level, "ball limit");
        }

        [Test]
        public void BudgetAndTimingInvalidateAStoredSolution()
        {
            var level = TestData.SampleLevel();
            var original = Gameplay.LevelValidator.ContentHash(level);
            level.ballLimit++;
            Assert.AreNotEqual(original, Gameplay.LevelValidator.ContentHash(level));
            level.ballLimit--;
            level.solution.shots.Add(new RecordedShot());
            Assert.AreNotEqual(original, Gameplay.LevelValidator.ContentHash(level));
        }

        [Test]
        public void BrokenCannonSettings_AreFlagged()
        {
            LevelDefinition level = TestData.SampleLevel();
            level.cannon.minYaw = 10f;
            level.cannon.maxYaw = 10f;
            level.cannon.minPitch = 20f;
            level.cannon.maxPitch = 5f;
            level.cannon.speed = 200f;
            level.cannon.minPower = 0f;
            level.cannon.previewFraction = 1.5f;

            AssertProblem(level, "yaw range is empty");
            AssertProblem(level, "pitch range is empty");
            AssertProblem(level, "speed out of range");
            AssertProblem(level, "minPower");
            AssertProblem(level, "previewFraction");
        }
    }
}
