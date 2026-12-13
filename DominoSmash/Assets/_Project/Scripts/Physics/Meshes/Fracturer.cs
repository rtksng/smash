using System.Collections.Generic;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Physics
{
    public enum FractureStyle
    {
        /// <summary>Wood: long splinters along the grain (the solid's longest axis) plus a few cross cuts.</summary>
        Splinter,
        /// <summary>Glass, crystal, ice, ceramic: many sharp shards from uniformly random cuts.</summary>
        Shatter,
        /// <summary>Stone and concrete: a few heavy chunks, cuts biased toward axis-aligned planes.</summary>
        Chunk
    }

    public sealed class FracturePiece
    {
        public ConvexPolyhedron Solid;
        /// <summary>Centre of mass in the parent's local space.</summary>
        public Vector3 LocalCenter;
        public float Volume;
        public Mesh Mesh;
    }

    /// <summary>Generates deterministic pre-fracture patterns by recursive plane slicing.</summary>
    public static class Fracturer
    {
        public static List<FracturePiece> Fracture(ConvexPolyhedron solid, FractureStyle style, int pieceCount, ulong seed)
        {
            var rng = new DeterministicRandom(seed);
            var pieces = new List<ConvexPolyhedron> { solid };
            float totalVolume = solid.Volume();
            float minVolume = totalVolume * (style == FractureStyle.Shatter ? 0.012f : 0.03f);
            Bounds rootBounds = solid.GetBounds();
            Vector3 grain = LongestAxis(rootBounds.size);
            int attempts = 0;
            int maxAttempts = pieceCount * 10;

            while (pieces.Count < pieceCount && attempts < maxAttempts)
            {
                attempts++;
                int index = LargestIndex(pieces, out float largestVolume);
                ConvexPolyhedron target = pieces[index];
                if (largestVolume < minVolume * 2.2f) break;

                Bounds b = target.GetBounds();
                Vector3 center = target.Centroid();
                Vector3 normal = PickNormal(style, grain, b.size, rng);
                Vector3 offset = new Vector3(
                    rng.Range(-0.28f, 0.28f) * b.size.x,
                    rng.Range(-0.28f, 0.28f) * b.size.y,
                    rng.Range(-0.28f, 0.28f) * b.size.z);
                var plane = new Plane(normal, center + offset);
                if (!target.Split(plane, out ConvexPolyhedron front, out ConvexPolyhedron back)) continue;
                float vf = front.Volume();
                float vb = back.Volume();
                if (vf < minVolume || vb < minVolume) continue;
                pieces[index] = front;
                pieces.Add(back);
            }

            var result = new List<FracturePiece>(pieces.Count);
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i].Volume(out float volume, out Vector3 centroid);
                result.Add(new FracturePiece { Solid = pieces[i], LocalCenter = centroid, Volume = volume });
            }

            return result;
        }

        private static Vector3 PickNormal(FractureStyle style, Vector3 grain, Vector3 pieceSize, DeterministicRandom rng)
        {
            switch (style)
            {
                case FractureStyle.Splinter:
                {
                    if (rng.Chance(0.22f))
                    {
                        // Cross cut: roughly perpendicular to the grain.
                        return (grain + rng.OnUnitSphere() * 0.25f).normalized;
                    }

                    // Cuts parallel to the grain make long splinters.
                    Vector3 random = rng.OnUnitSphere();
                    Vector3 perpendicular = Vector3.ProjectOnPlane(random, grain);
                    if (perpendicular.sqrMagnitude < 1e-4f) perpendicular = Vector3.Cross(grain, Vector3.up);
                    if (perpendicular.sqrMagnitude < 1e-4f) perpendicular = Vector3.Cross(grain, Vector3.right);
                    return (perpendicular.normalized + grain * rng.Range(-0.12f, 0.12f)).normalized;
                }
                case FractureStyle.Chunk:
                {
                    // Prefer cutting across the piece's longest dimension to keep chunks compact.
                    Vector3 axis = LongestAxis(pieceSize);
                    return (axis + rng.OnUnitSphere() * 0.55f).normalized;
                }
                default:
                    return rng.OnUnitSphere();
            }
        }

        private static int LargestIndex(List<ConvexPolyhedron> pieces, out float volume)
        {
            int best = 0;
            volume = -1f;
            for (int i = 0; i < pieces.Count; i++)
            {
                float v = pieces[i].Volume();
                if (v > volume)
                {
                    volume = v;
                    best = i;
                }
            }

            return best;
        }

        private static Vector3 LongestAxis(Vector3 size)
        {
            if (size.x >= size.y && size.x >= size.z) return Vector3.right;
            if (size.y >= size.x && size.y >= size.z) return Vector3.up;
            return Vector3.forward;
        }
    }
}
