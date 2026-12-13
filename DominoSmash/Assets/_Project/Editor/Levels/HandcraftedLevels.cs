using System.Collections.Generic;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// The hand-designed levels: each introduces or combines a mechanic. Slots (index) are their positions inside
    /// the world; generated levels fill the remaining slots. Coordinates: arena top y = 0, cannon at z = -13.
    /// All designs are original to this project.
    /// </summary>
    public static class HandcraftedLevels
    {
        public static List<LevelDefinition> All()
        {
            return new List<LevelDefinition>
            {
                // World 1 — Toy Workshop
                FirstSmash(), DominoEffect(), SideStep(), Timber(), ForkInTheRoad(), Skewer(),
                // World 2 — Frost Peaks
                ThinIce(), GlassHouse(), IcicleDrop(), Curling(),
                // World 3 — Clockwork Garden
                SwingTime(), DominoPendulum(), Clockwork(), WreckingBall(),
                // World 4 — Sunset Canyon
                BoulderRun(), BridgeOut(), Monoliths(), LogRoll(),
                // World 5 — Rope Harbor
                CutLoose(), DoubleDrop(), SwingShift(), AnchorSwing(),
                // World 6 — Spring Factory
                BounceHouse(), AssemblyLine(), Piston(),
                // World 7 — Magnet Lab
                IronPull(), ZeroGRoom(), Polarity(),
                // World 8 — Pop Festival
                Confetti(), ChainPop(), GrandFinale()
            };
        }

        // ================================================================== World 1 — Toy Workshop

        private static LevelDefinition FirstSmash()
        {
            var k = new LevelKit("w1-01", "First Smash", 1, 1, "workshop", 1)
                .Teaches("Drag to aim, release to fire").Hint("Line the arc up with the crystal and let go.");
            k.Cannon(startPitch: 4f).Objectives(twoStar: 0.3f);
            LevelObjectDefinition box = k.Block(0f, 0f, 1f, new Vector3(1.2f, 0.6f, 1.2f), MaterialIds.Wood, 0f, 2);
            k.Target(0f, LevelKit.Top(box), 1f);
            k.Stack(-0.5f, 2.6f, 2, 0.7f, MaterialIds.Wood, 1);
            k.Stack(0.5f, 2.6f, 2, 0.7f, MaterialIds.Wood, 4);
            return k.Done();
        }

        private static LevelDefinition DominoEffect()
        {
            var k = new LevelKit("w1-02", "Domino Effect", 1, 2, "workshop", 1)
                .Teaches("Dominoes carry the chain").Hint("Tip the first domino and the rest will follow.");
            k.Cannon().Objectives(twoStar: 0.5f);
            k.DominoRow(new Vector2(0f, -2.5f), new Vector2(0f, 2.9f), 7, chainLinks: true);
            k.Target(0f, 0f, 3.95f);
            k.Vase(-2.6f, 0f, 1f);
            k.Vase(2.6f, 0f, 1f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition SideStep()
        {
            var k = new LevelKit("w1-03", "Side Step", 1, 3, "workshop", 1)
                .Teaches("Protect the vases").Hint("Blue vases must survive. Aim around them.");
            k.Cannon().Objectives(twoStar: 0.4f);
            LevelObjectDefinition stand = k.Pedestal(2.2f, 2f, 0.9f, 0.8f);
            k.Target(2.2f, LevelKit.Top(stand), 2f);
            k.DominoRow(new Vector2(2.2f, 3.0f), new Vector2(2.2f, 4.6f), 3);
            k.Vase(0f, 0f, 2f);
            k.Vase(-2.2f, 0f, 2f, 1f, 1);
            k.Vase(4.3f, 0f, 3.4f);
            return k.Done();
        }

        private static LevelDefinition Timber()
        {
            var k = new LevelKit("w1-04", "Timber!", 1, 4, "workshop", 2)
                .Teaches("Topple tall structures onto targets").Hint("Hit the tall plank high: it falls onto the crystals behind it.");
            k.Cannon().Objectives(twoStar: 0.45f);
            k.Vase(-3.6f, 0f, 1f);
            k.Vase(3.6f, 0f, 1f, 1f, 1);
            k.Block(0f, 0f, 0f, new Vector3(1.4f, 3.4f, 0.35f), MaterialIds.Wood, 0f, 3);
            k.Target(-0.35f, 0f, 2.2f);
            k.Target(0.35f, 0f, 2.2f);
            k.Target(0f, 0f, 3.0f);
            return k.Done();
        }

        private static LevelDefinition ForkInTheRoad()
        {
            var k = new LevelKit("w1-05", "Fork in the Road", 1, 5, "workshop", 2)
                .Teaches("One push can split into two chains").Hint("Start the stem; the stone shields the vase behind it.");
            k.Cannon().Objectives(twoStar: 0.5f);
            k.DominoRow(new Vector2(0f, -3f), new Vector2(0f, -0.3f), 4, chainLinks: true);
            k.DominoRow(new Vector2(-0.45f, 0.55f), new Vector2(-2.2f, 3.4f), 5, color: 3, chainLinks: true);
            k.DominoRow(new Vector2(0.45f, 0.55f), new Vector2(2.2f, 3.4f), 5, color: 5, chainLinks: true);
            k.Target(-2.68f, 0f, 4.2f);
            k.Target(2.68f, 0f, 4.2f);
            k.StaticBlock(0f, 0f, 1.75f, new Vector3(0.7f, 1.8f, 0.5f));
            k.Vase(0f, 0f, 3.3f);
            return k.Done();
        }

        private static LevelDefinition Skewer()
        {
            var k = new LevelKit("w1-06", "Skewer", 1, 6, "workshop", 2)
                .Teaches("Line targets up along the arc").Hint("One flat shot can pass through all three.");
            k.Cannon().Objectives(twoStar: 0.4f);
            LevelObjectDefinition a = k.Pedestal(0f, 0f, 0.7f, 0.7f);
            LevelObjectDefinition b = k.Pedestal(0f, 2.5f, 0.4f, 0.7f);
            k.Target(0f, LevelKit.Top(a), 0f);
            k.Target(0f, LevelKit.Top(b), 2.5f);
            k.Target(0f, 0f, 5f);
            k.Stack(-2.2f, 3.2f, 3, 0.6f, MaterialIds.Wood, 2);
            k.Vase(-2.4f, 0f, 0.6f);
            k.Vase(2.4f, 0f, 2.2f, 1f, 1);
            return k.Done();
        }

        // ================================================================== World 2 — Frost Peaks

        private static LevelDefinition ThinIce()
        {
            var k = new LevelKit("w2-01", "Thin Ice", 2, 1, "glacier", 2)
                .Teaches("Ice slides almost without friction").Hint("Give the ice block a push down the lane.");
            k.Cannon().Objectives(twoStar: 0.35f);
            k.StaticBlock(0f, 0f, 1.5f, new Vector3(1.8f, 0.2f, 8f), MaterialIds.Ice);
            k.Block(0f, 0.2f, -1.6f, new Vector3(0.9f, 0.9f, 0.9f), MaterialIds.Ice);
            k.Target(-0.35f, 0.2f, 4.6f);
            k.Target(0.35f, 0.2f, 4.6f);
            k.Vase(-2.4f, 0f, 4.6f);
            k.Vase(2.4f, 0f, 4.6f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition GlassHouse()
        {
            var k = new LevelKit("w2-02", "Glass House", 2, 2, "glacier", 2)
                .Teaches("Glass shatters and lets the ball through").Hint("The panes barely slow the ball down.");
            k.Cannon().Objectives(twoStar: 0.5f);
            k.Block(0f, 0f, 1.0f, new Vector3(2.4f, 1.6f, 0.12f), MaterialIds.Glass);
            k.Block(-1.15f, 0f, 2.0f, new Vector3(0.12f, 1.6f, 1.88f), MaterialIds.Glass);
            k.Block(1.15f, 0f, 2.0f, new Vector3(0.12f, 1.6f, 1.88f), MaterialIds.Glass);
            k.Block(0f, 0f, 3.0f, new Vector3(2.4f, 1.6f, 0.12f), MaterialIds.Glass);
            k.Target(0f, 0f, 1.7f, 0.9f);
            k.Target(0f, 0f, 2.45f, 0.9f);
            k.Vase(-2.8f, 0f, 2f);
            k.Vase(2.8f, 0f, 2f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition IcicleDrop()
        {
            var k = new LevelKit("w2-03", "Icicle Drop", 2, 3, "glacier", 3)
                .Teaches("Push things off ledges").Hint("Shove the ice block: it sweeps the crystals off the shelf.");
            k.Cannon().Objectives(twoStar: 0.3f);
            k.Vase(-2.6f, 0f, -0.6f);
            k.Vase(2.6f, 0f, -0.6f, 1f, 1);
            k.StaticBlock(0f, 0f, 1.2f, new Vector3(3.2f, 1.8f, 1.6f), MaterialIds.Stone);
            k.Block(0f, 1.8f, 0.9f, new Vector3(2.6f, 1.2f, 0.6f), MaterialIds.Ice);
            k.Target(-0.85f, 1.8f, 1.65f);
            k.Target(0f, 1.8f, 1.65f);
            k.Target(0.85f, 1.8f, 1.65f);
            return k.Done();
        }

        private static LevelDefinition Curling()
        {
            var k = new LevelKit("w2-04", "Curling", 2, 4, "glacier", 3)
                .Teaches("Steer a sliding stone").Hint("Hit the stone dead centre so it slides straight.");
            k.Cannon().Objectives(twoStar: 0.35f);
            k.StaticBlock(0f, 0f, 1.5f, new Vector3(6f, 0.1f, 8f), MaterialIds.Ice);
            k.Pillar(0f, 0.1f, -0.5f, 0.45f, 1.5f, MaterialIds.Ice);
            k.Target(-0.33f, 0.1f, 3.0f);
            k.Target(0.33f, 0.1f, 3.0f);
            k.Vase(-2.6f, 0.1f, 3.6f);
            k.Vase(2.6f, 0.1f, 3.6f, 1f, 1);
            return k.Done();
        }

        // ================================================================== World 3 — Clockwork Garden

        /// <summary>Wall that hides whatever is behind it from direct shots.</summary>
        private static void Hedge(LevelKit k, float x, float z, float width, float height, float depth = 0.4f)
        {
            k.StaticBlock(x, 0f, z, new Vector3(width, height, depth), MaterialIds.Stone);
        }

        private static LevelDefinition SwingTime()
        {
            var k = new LevelKit("w3-01", "Swing Time", 3, 1, "garden", 2)
                .Teaches("Pressure plates release machines").Hint("Land the ball on the yellow plate.");
            k.Cannon().Objectives(twoStar: 0.3f);
            LevelObjectDefinition plate = k.Plate(0f, 0f, -1.5f, 1.3f);
            Hedge(k, 0f, 2.5f, 5f, 2.6f, 0.5f);
            LevelObjectDefinition pend = k.Pendulum(new Vector3(-0.6f, 4.1f, 3.6f), 3.4f, 75f, 0.9f, MaterialIds.Metal, 90f);
            pend.chainLink = true;
            k.Target(-0.2f, 0f, 3.6f);
            k.Target(0.6f, 0f, 3.6f);
            k.Vase(-3.6f, 0f, 0f);
            k.Vase(3.6f, 0f, 0f, 1f, 1);
            k.Link(plate.id, pend.id);
            return k.Done();
        }

        private static LevelDefinition DominoPendulum()
        {
            var k = new LevelKit("w3-02", "Relay", 3, 2, "garden", 3)
                .Teaches("Chains can press plates too").Hint("The last domino falls onto the plate.");
            k.Cannon().Objectives(twoStar: 0.45f);
            k.DominoRow(new Vector2(-3f, -2.5f), new Vector2(-3f, 0.2f), 4, chainLinks: true);
            LevelObjectDefinition plate = k.Plate(-3f, 0f, 1.5f, 1.2f);
            Hedge(k, 0.2f, 2.6f, 4.6f, 2.6f, 0.4f);
            LevelObjectDefinition pend = k.Pendulum(new Vector3(-0.6f, 4.1f, 3.6f), 3.4f, 75f, 0.9f, MaterialIds.Metal, 90f);
            pend.chainLink = true;
            k.Target(-0.2f, 0f, 3.6f);
            k.Target(0.6f, 0f, 3.6f);
            k.Vase(1.2f, 0f, 0.2f);
            k.Link(plate.id, pend.id);
            return k.Done();
        }

        private static LevelDefinition Clockwork()
        {
            var k = new LevelKit("w3-03", "Clockwork", 3, 3, "garden", 3)
                .Teaches("Plates can start motors").Hint("Wake the big gear and let its arm sweep.");
            k.Cannon().Objectives(twoStar: 0.3f);
            LevelObjectDefinition plate = k.Plate(0f, 0f, -1.2f, 1.3f);
            Hedge(k, 0f, 1.9f, 5.2f, 2.6f, 0.4f);
            LevelObjectDefinition gear = k.Gear(new Vector3(0f, 2.2f, 2.7f), 1.2f, 0.3f, 12, 1.5f, 220f);
            gear.rotation = new Vector3(0f, 0f, 180f);
            gear.chainLink = true;
            LevelObjectDefinition left = k.Pedestal(-1.6f, 2.7f, 0.4f, 0.6f);
            LevelObjectDefinition right = k.Pedestal(1.6f, 2.7f, 0.4f, 0.6f);
            k.Target(-1.6f, LevelKit.Top(left), 2.7f);
            k.Target(1.6f, LevelKit.Top(right), 2.7f);
            k.Vase(-3.8f, 0f, 0.5f);
            k.Vase(3.8f, 0f, 0.5f, 1f, 1);
            k.Link(plate.id, gear.id);
            return k.Done();
        }

        private static LevelDefinition WreckingBall()
        {
            var k = new LevelKit("w3-04", "Wrecking Ball", 3, 4, "garden", 2)
                .Teaches("Momentum transfers").Hint("Hit the hanging ball hard and let it swing through.");
            k.Cannon().Objectives(twoStar: 0.45f);
            LevelObjectDefinition pend = k.Pendulum(new Vector3(0f, 4.4f, 0f), 3.3f, 0f, 1.0f, MaterialIds.Metal, 0f, false);
            pend.chainLink = true;
            k.StaticBlock(0f, 0f, 1.5f, new Vector3(2.4f, 0.6f, 0.4f), MaterialIds.Stone);
            LevelObjectDefinition shelf = k.StaticBlock(0f, 0f, 2.6f, new Vector3(2.6f, 1.0f, 1.0f), MaterialIds.Stone);
            k.Target(-0.4f, LevelKit.Top(shelf), 2.35f);
            k.Target(0.4f, LevelKit.Top(shelf), 2.35f);
            k.Stack(-2.2f, 3.6f, 2, 0.6f, MaterialIds.Wood, 3);
            k.Stack(2.2f, 3.6f, 2, 0.6f, MaterialIds.Wood, 6);
            k.Vase(-3.6f, 0f, 0.5f);
            k.Vase(3.6f, 0f, 0.5f, 1f, 1);
            return k.Done();
        }

        // ================================================================== World 4 — Sunset Canyon

        private static LevelDefinition BoulderRun()
        {
            var k = new LevelKit("w4-01", "Boulder Run", 4, 1, "canyon", 2)
                .Teaches("Gravity does the heavy lifting").Hint("Nudge the boulder over the edge of its ledge.");
            k.Cannon().Objectives(twoStar: 0.4f);
            k.StaticBlock(0f, 0f, -3.6f, new Vector3(2.4f, 1.6f, 1.2f), MaterialIds.Stone);
            k.Ramp(0f, 0f, -1.0f, new Vector3(2.4f, 1.6f, 4f), 180f, MaterialIds.Stone);
            k.Ball(0f, 1.6f, -3.55f, 1.0f, MaterialIds.Stone);
            k.Target(-0.55f, 0f, 2.6f);
            k.Target(0.55f, 0f, 2.6f);
            k.Target(0f, 0f, 3.7f);
            k.Vase(-3f, 0f, 1.6f);
            k.Vase(3f, 0f, 1.6f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition BridgeOut()
        {
            var k = new LevelKit("w4-02", "Bridge Out", 4, 2, "canyon", 2)
                .Teaches("Joints break under impact").Hint("Bring the whole bridge down at once.");
            k.Cannon().Objectives(twoStar: 0.4f);
            LevelObjectDefinition bridge = k.Bridge(0f, 1.8f, 1.5f, 4.2f, 1.2f, 6);
            bridge.chainLink = true;
            k.Target(-1.25f, 1.8f, 1.5f, 0.85f);
            k.Target(0f, 1.8f, 1.5f, 0.85f);
            k.Target(1.25f, 1.8f, 1.5f, 0.85f);
            k.Vase(-3.8f, 0f, 2.5f);
            k.Vase(3.8f, 0f, 2.5f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition Monoliths()
        {
            var k = new LevelKit("w4-03", "Monoliths", 4, 3, "canyon", 3)
                .Teaches("Heavy dominoes hit harder").Hint("Stone slabs fall slowly — but they fall hard.");
            k.Cannon().Objectives(twoStar: 0.45f);
            for (int i = 0; i < 4; i++)
            {
                LevelObjectDefinition slab = k.Block(0f, 0f, -2.4f + i * 1.5f, new Vector3(0.9f, 2.4f, 0.4f), MaterialIds.Stone);
                slab.chainLink = true;
            }

            k.Target(-0.3f, 0f, 3.3f);
            k.Target(0.3f, 0f, 3.3f);
            k.Vase(-2.4f, 0f, 1f);
            k.Vase(2.4f, 0f, 1f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition LogRoll()
        {
            var k = new LevelKit("w4-04", "Log Roll", 4, 4, "canyon", 3)
                .Teaches("Round things roll").Hint("Start the log rolling down the slope.");
            k.Cannon().Objectives(twoStar: 0.35f);
            k.StaticBlock(0f, 0f, -2.3f, new Vector3(3.4f, 1.4f, 1.4f), MaterialIds.Stone);
            k.Ramp(0f, 0f, 0.2f, new Vector3(3.4f, 1.4f, 3.6f), 180f, MaterialIds.Stone);
            LevelObjectDefinition log = k.Add(LevelObjectTypes.Pillar, MaterialIds.Wood, new Vector3(0f, 1.4f + 0.35f + 0.002f, -2.15f), new Vector3(0.7f, 3f, 0.7f),
                new Vector3(0f, 0f, 90f), prefix: "log");
            log.chainLink = true;
            k.Target(-1f, 0f, 3.1f);
            k.Target(0f, 0f, 3.1f);
            k.Target(1f, 0f, 3.1f);
            k.Vase(-3.6f, 0f, 3f);
            k.Vase(3.6f, 0f, 3f, 1f, 1);
            return k.Done();
        }

        // ================================================================== World 5 — Rope Harbor

        /// <summary>Static crane frame (two posts and a beam) the ropes hang from.</summary>
        private static void Gantry(LevelKit k, float x, float z, float halfWidth, float height)
        {
            k.StaticBlock(x - halfWidth, 0f, z, new Vector3(0.3f, height, 0.3f), MaterialIds.Wood);
            k.StaticBlock(x + halfWidth, 0f, z, new Vector3(0.3f, height, 0.3f), MaterialIds.Wood);
            k.StaticBlock(x, height, z, new Vector3(halfWidth * 2f + 0.3f, 0.3f, 0.3f), MaterialIds.Wood);
        }

        private static LevelDefinition CutLoose()
        {
            var k = new LevelKit("w5-01", "Cut Loose", 5, 1, "harbor", 2)
                .Teaches("The ball cuts ropes").Hint("Fly through the rope, not the weight.");
            k.Cannon().Objectives(twoStar: 0.3f);
            Gantry(k, 0f, 2.6f, 1.6f, 5.4f);
            LevelObjectDefinition weight = k.Weight(0f, 2.8f, 2.6f, new Vector3(0.9f, 0.8f, 0.9f));
            LevelObjectDefinition rope = k.Rope(new Vector3(0f, 5.35f, 2.6f), weight.id);
            rope.chainLink = true;
            k.StaticBlock(0f, 0f, 1.85f, new Vector3(2f, 1.1f, 0.3f), MaterialIds.Stone);
            k.Target(0f, 0f, 2.6f);
            k.Vase(-3f, 0f, 2.6f);
            k.Vase(3f, 0f, 2.6f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition DoubleDrop()
        {
            var k = new LevelKit("w5-02", "Double Drop", 5, 2, "harbor", 3)
                .Teaches("One flight, two ropes").Hint("Find the height where both ropes cross the arc.");
            k.Cannon().Objectives(twoStar: 0.3f);
            Gantry(k, 0f, 0.6f, 1.4f, 5.4f);
            Gantry(k, 0f, 3.4f, 1.4f, 5.4f);
            LevelObjectDefinition w1 = k.Weight(0f, 2.6f, 0.6f, new Vector3(0.8f, 0.8f, 0.8f));
            LevelObjectDefinition w2 = k.Weight(0f, 2.6f, 3.4f, new Vector3(0.8f, 0.8f, 0.8f));
            k.Rope(new Vector3(0f, 5.35f, 0.6f), w1.id).chainLink = true;
            k.Rope(new Vector3(0f, 5.35f, 3.4f), w2.id).chainLink = true;
            k.StaticBlock(0f, 0f, -0.15f, new Vector3(1.8f, 1.1f, 0.3f), MaterialIds.Stone);
            k.StaticBlock(0f, 0f, 2.65f, new Vector3(1.8f, 1.1f, 0.3f), MaterialIds.Stone);
            k.Target(0f, 0f, 0.6f);
            k.Target(0f, 0f, 3.4f);
            k.Vase(-3f, 0f, 2f);
            k.Vase(3f, 0f, 2f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition SwingShift()
        {
            var k = new LevelKit("w5-03", "Swing Shift", 5, 3, "harbor", 4)
                .Teaches("Cut the right rope").Hint("Release the side line only — the vase is right below the weight.");
            k.Cannon().Objectives(twoStar: 0.3f);
            k.StaticBlock(-3.6f, 0f, 2.5f, new Vector3(0.3f, 5.8f, 0.3f), MaterialIds.Wood);
            k.StaticBlock(2.7f, 0f, 2.5f, new Vector3(0.3f, 5.8f, 0.3f), MaterialIds.Wood);
            k.StaticBlock(-0.45f, 5.8f, 2.5f, new Vector3(6.6f, 0.3f, 0.3f), MaterialIds.Wood);
            LevelObjectDefinition weight = k.Weight(-1.2f, 2.2f, 2.5f, new Vector3(0.8f, 0.8f, 0.8f));
            k.Rope(new Vector3(0f, 5.78f, 2.5f), weight.id);
            k.Rope(new Vector3(-3.4f, 3.6f, 2.5f), weight.id).chainLink = true;
            k.Vase(-1.2f, 0f, 2.5f);
            k.StaticBlock(0.9f, 0f, 1.75f, new Vector3(2.0f, 3.0f, 0.3f), MaterialIds.Stone);
            LevelObjectDefinition shelf = k.StaticBlock(0.9f, 0f, 2.5f, new Vector3(1.2f, 1.75f, 0.8f), MaterialIds.Stone);
            k.Target(0.6f, LevelKit.Top(shelf), 2.5f, 0.8f);
            k.Target(1.2f, LevelKit.Top(shelf), 2.5f, 0.8f);
            return k.Done();
        }

        private static LevelDefinition AnchorSwing()
        {
            var k = new LevelKit("w5-04", "Anchors Away", 5, 4, "harbor", 3)
                .Teaches("Hanging weights swing").Hint("Hit the anchor and it swings into the shelf.");
            k.Cannon().Objectives(twoStar: 0.4f);
            Gantry(k, 0f, 0.5f, 1.4f, 5.9f);
            LevelObjectDefinition weight = k.Weight(0f, 1.95f, 0.5f, new Vector3(1.0f, 0.9f, 0.7f));
            k.Rope(new Vector3(0f, 5.85f, 0.5f), weight.id);
            LevelObjectDefinition shelf = k.StaticBlock(0f, 0f, 1.75f, new Vector3(2.4f, 1.75f, 0.8f), MaterialIds.Stone);
            k.Target(-0.5f, LevelKit.Top(shelf), 1.65f, 0.9f);
            k.Target(0.5f, LevelKit.Top(shelf), 1.65f, 0.9f);
            k.Vase(-3.4f, 0f, 1.5f);
            k.Vase(3.4f, 0f, 1.5f, 1f, 1);
            return k.Done();
        }

        // ================================================================== World 6 — Spring Factory

        private static LevelDefinition BounceHouse()
        {
            var k = new LevelKit("w6-01", "Bounce House", 6, 1, "factory", 2)
                .Teaches("Springs launch what rests on them").Hint("Hit the button to fire the spring.");
            k.Cannon().Objectives(twoStar: 0.3f);
            LevelObjectDefinition plate = k.Button(0f, 1.0f, -2f, 1.2f);
            LevelObjectDefinition spring = k.Spring(0f, 0f, 0.2f, 1.3f, 0.6f, 10f, 15f);
            spring.chainLink = true;
            float tilt = 15f * Mathf.Deg2Rad;
            var padUp = new Vector3(0f, Mathf.Cos(tilt), Mathf.Sin(tilt));
            Vector3 padTop = new Vector3(0f, 0.3f, 0.2f) + padUp * 0.3f;
            LevelObjectDefinition cargo = k.Add(LevelObjectTypes.Block, MaterialIds.Rubber, padTop + padUp * 0.302f, new Vector3(0.6f, 0.6f, 0.6f), new Vector3(15f, 0f, 0f), prefix: "b");
            cargo.colorVariant = 4;
            Hedge(k, 0f, 1.6f, 3.4f, 2f, 0.4f);
            k.Target(-0.4f, 0f, 3.5f);
            k.Target(0.4f, 0f, 3.5f);
            k.Vase(-3.2f, 0f, 0f);
            k.Vase(3.2f, 0f, 0f, 1f, 1);
            k.Link(plate.id, spring.id);
            return k.Done();
        }

        private static LevelDefinition AssemblyLine()
        {
            var k = new LevelKit("w6-02", "Assembly Line", 6, 2, "factory", 2)
                .Teaches("Conveyors move what sits on them").Hint("The button starts the belt; it carries the crystals off the table.");
            k.Cannon().Objectives(twoStar: 0.3f);
            k.Vase(-3.6f, 0f, 0.5f);
            k.Vase(3.6f, 0f, -1.2f, 1f, 1);
            LevelObjectDefinition plate = k.Button(0f, 1.0f, -1.5f, 1.2f);
            Hedge(k, 0f, 1.5f, 5f, 2.8f, 0.4f);
            k.StaticBlock(0f, 0f, 4.0f, new Vector3(1.6f, 1.5f, 4.0f), MaterialIds.Concrete);
            LevelObjectDefinition belt = k.Conveyor(0f, 1.5f, 4.0f, 4.0f, 1.2f, 3f, -90f, "signal");
            belt.chainLink = true;
            k.Target(0f, 1.85f, 2.6f);
            k.Target(0f, 1.85f, 3.6f);
            k.Target(0f, 1.85f, 4.6f);
            k.Link(plate.id, belt.id);
            return k.Done();
        }

        private static LevelDefinition Piston()
        {
            var k = new LevelKit("w6-03", "Piston", 6, 3, "factory", 3)
                .Teaches("Buttons can drive pistons").Hint("The button drives the ram into the dominoes.");
            k.Cannon().Objectives(twoStar: 0.45f);
            LevelObjectDefinition plate = k.Button(0f, 1.0f, -1.5f, 1.2f);
            Hedge(k, 0f, 1.6f, 6f, 2.6f, 0.4f);
            LevelObjectDefinition ram = k.Mover(-2.6f, 0f, 3f, new Vector3(0.6f, 1f, 1.0f), new Vector3(1.4f, 0f, 0f), 3f);
            ram.chainLink = true;
            k.Vase(-3.6f, 0f, 0f);
            k.Vase(3.6f, 0f, 0f, 1f, 1);
            k.Link(plate.id, ram.id);
            k.DominoRow(new Vector2(-1.6f, 3f), new Vector2(1.6f, 3f), 5, chainLinks: true);
            k.Pedestal(2.65f, 3f, 0.8f, 0.7f);
            k.Target(2.65f, 0.8f, 3f);
            return k.Done();
        }

        // ================================================================== World 7 — Magnet Lab

        private static LevelDefinition IronPull()
        {
            var k = new LevelKit("w7-01", "Iron Pull", 7, 1, "lab", 3)
                .Teaches("Magnets pull iron").Hint("Hit the button: the magnet drags the iron blocks through the crystals.");
            k.Cannon(speed: 18f, maxPitch: 36f).Objectives(twoStar: 0.3f);
            k.Vase(-3.6f, 0f, 3f);
            k.Vase(3.6f, 0f, 3f, 1f, 1);
            LevelObjectDefinition plate = k.Button(0f, 1.0f, -1.5f, 1.2f);
            k.StaticBlock(0f, 0f, 0.7f, new Vector3(4.6f, 1.3f, 0.3f), MaterialIds.Concrete);
            LevelObjectDefinition magnet = k.Magnet(new Vector3(0f, 0.5f, 4.4f), 5f, 125f, 0f, "signal");
            magnet.chainLink = true;
            foreach (float s in new[] { -1f, 1f })
            {
                k.Block(s * 1.5f, 0f, 1.6f, new Vector3(0.6f, 0.6f, 0.6f), MaterialIds.Metal);
                k.Target(s * 0.75f, 0f, 3.0f);
            }

            k.Link(plate.id, magnet.id);
            return k.Done();
        }

        private static LevelDefinition ZeroGRoom()
        {
            var k = new LevelKit("w7-02", "Zero-G Room", 7, 2, "lab", 2)
                .Teaches("Gravity fields can reverse gravity").Hint("Switch the field on and watch the crystals rise.");
            k.Cannon().Objectives(twoStar: 0.3f);
            LevelObjectDefinition plate = k.Plate(0f, 0f, -1.5f, 1.3f);
            Hedge(k, 0f, 1.0f, 3.6f, 1.4f, 0.4f);
            k.StaticBlock(0f, 3.0f, 2.3f, new Vector3(3.6f, 0.3f, 2.0f), MaterialIds.Concrete);
            LevelObjectDefinition field = k.GravityZone(new Vector3(0f, 1.5f, 2.3f), new Vector3(3.2f, 3f, 1.8f), new Vector3(0f, 10f, 0f), "signal");
            field.chainLink = true;
            k.Target(-0.8f, 0f, 2.3f);
            k.Target(0f, 0f, 2.3f);
            k.Target(0.8f, 0f, 2.3f);
            k.Vase(-3.4f, 0f, 2.3f);
            k.Vase(3.4f, 0f, 2.3f, 1f, 1);
            k.Link(plate.id, field.id);
            return k.Done();
        }

        private static LevelDefinition Polarity()
        {
            var k = new LevelKit("w7-03", "Polarity", 7, 3, "lab", 3)
                .Teaches("Magnets pull metal blocks").Hint("Turn the magnet on and the iron blocks do the rest.");
            k.Cannon().Objectives(twoStar: 0.3f);
            LevelObjectDefinition plate = k.Plate(0f, 0f, -1.2f, 1.3f);
            Hedge(k, 0f, 0.7f, 4.4f, 1.3f, 0.3f);
            LevelObjectDefinition magnet = k.Magnet(new Vector3(0f, 0.5f, 4.6f), 5f, 120f, 0f, "signal");
            magnet.chainLink = true;
            k.Block(-1.5f, 0f, 1.6f, new Vector3(0.6f, 0.6f, 0.6f), MaterialIds.Metal);
            k.Block(1.5f, 0f, 1.6f, new Vector3(0.6f, 0.6f, 0.6f), MaterialIds.Metal);
            k.Target(-0.8f, 0f, 3.1f);
            k.Target(0.8f, 0f, 3.1f);
            k.Vase(-3.6f, 0f, 3f);
            k.Vase(3.6f, 0f, 3f, 1f, 1);
            k.Link(plate.id, magnet.id);
            return k.Done();
        }

        // ================================================================== World 8 — Pop Festival

        private static LevelDefinition Confetti()
        {
            var k = new LevelKit("w8-01", "Confetti", 8, 1, "festival", 2)
                .Teaches("Pop crates explode").Hint("Hit the pink crate and stand back.");
            k.Cannon().Objectives(twoStar: 0.35f);
            k.PopCrate(0f, 0f, 2f).chainLink = true;
            k.Target(-1.5f, 0f, 2f);
            k.Target(1.5f, 0f, 2f);
            k.Target(0f, 0f, 3.6f);
            k.Target(-1.1f, 0f, 3.1f);
            k.Target(1.1f, 0f, 3.1f);
            k.Vase(-4.2f, 0f, 2f);
            k.Vase(4.2f, 0f, 2f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition ChainPop()
        {
            var k = new LevelKit("w8-02", "Chain Pop", 8, 2, "festival", 3)
                .Teaches("Explosions set off other crates").Hint("The first crate lights the next one.");
            k.Cannon().Objectives(twoStar: 0.35f);
            k.PopCrate(-3f, 0f, -1f).chainLink = true;
            k.PopCrate(-1.2f, 0f, 0.8f).chainLink = true;
            k.PopCrate(0.8f, 0f, 2.4f).chainLink = true;
            k.PopCrate(2.8f, 0f, 4.0f).chainLink = true;
            k.Target(0f, 0f, 3.4f);
            k.Target(2.1f, 0f, 5.0f);
            k.Target(3.9f, 0f, 3.0f);
            k.Vase(-2.2f, 0f, 4.8f);
            k.Vase(4.5f, 0f, -1f, 1f, 1);
            return k.Done();
        }

        private static LevelDefinition GrandFinale()
        {
            var k = new LevelKit("w8-03", "Grand Finale", 8, 3, "festival", 4)
                .Teaches("Everything at once").Hint("Dominoes, a plate, a pendulum and a pop. Start at the front.");
            k.Cannon().Objectives(twoStar: 0.4f);
            k.DominoRow(new Vector2(-2.6f, -2.6f), new Vector2(-2.6f, 0.1f), 4, chainLinks: true);
            LevelObjectDefinition plate = k.Plate(-2.6f, 0f, 1.4f, 1.2f);
            Hedge(k, 0.6f, 2.5f, 4.2f, 2.6f, 0.4f);
            LevelObjectDefinition pend = k.Pendulum(new Vector3(-0.6f, 4.1f, 3.6f), 3.4f, 75f, 0.9f, MaterialIds.Metal, 90f);
            pend.chainLink = true;
            k.PopCrate(0.2f, 0f, 3.6f).chainLink = true;
            k.Target(1.4f, 0f, 3.6f);
            k.Target(0.6f, 0f, 4.8f);
            k.Target(1.8f, 0f, 4.6f);
            k.Vase(0.4f, 0f, -0.6f);
            k.Link(plate.id, pend.id);
            return k.Done();
        }
    }
}
