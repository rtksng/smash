using DominoSmash.EditorTools;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>
    /// The Boot scene is the only scene in the build; if its AppRoot loses the AppConfig reference the game cannot
    /// start (it once was saved that way). Guards the wiring without entering Play Mode.
    /// </summary>
    public sealed class BootSceneTests
    {
        [Test]
        public void BootScene_IsInTheBuild_AndItsAppRootHasACompleteConfig()
        {
            Assert.That(AssetGenerator.BootSceneProblem(), Is.Null);
        }
    }
}
