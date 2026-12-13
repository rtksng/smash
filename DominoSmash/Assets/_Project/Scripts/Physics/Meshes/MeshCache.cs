using System;
using System.Collections.Generic;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Physics
{
    /// <summary>
    /// Caches generated meshes and fracture patterns by a descriptive key. Identical props share meshes
    /// (GPU-friendly) and restarting a level reuses every mesh, so restarts allocate almost nothing.
    /// Keys round sizes to the millimetre, so the first object to ask decides a shared mesh's exact shape:
    /// a level must be built from a cache that holds only its own meshes (as the game and the validator do)
    /// for its collider hulls and fracture pieces to come out the same in every build.
    /// </summary>
    public sealed class MeshCache : IDisposable
    {
        private readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, List<FracturePiece>> _fractures = new Dictionary<string, List<FracturePiece>>();
        private readonly MeshBuilder _builder = new MeshBuilder();

        public int MeshCount => _meshes.Count;
        public int FractureSetCount => _fractures.Count;

        public Mesh GetOrCreate(string key, Action<MeshBuilder> build)
        {
            if (_meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            _builder.Clear();
            build(_builder);
            mesh = _builder.ToMesh(key);
            _meshes[key] = mesh;
            return mesh;
        }

        /// <summary>Like <see cref="GetOrCreate"/>, but pre-bakes the mesh for use by a convex MeshCollider.</summary>
        public Mesh GetOrCreateConvex(string key, Action<MeshBuilder> build)
        {
            if (_meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            mesh = GetOrCreate(key, build);
            PhysicsBaking.BakeConvex(mesh);
            return mesh;
        }

        /// <summary>
        /// Returns the fragments for <paramref name="key"/>, generating them (and their meshes, which are
        /// also pre-baked for convex collision) the first time.
        /// </summary>
        public List<FracturePiece> GetFracture(string key, Func<ConvexPolyhedron> solid, FractureStyle style, int pieces, ulong seed, Color outer, Color inner, float uvScale)
        {
            if (_fractures.TryGetValue(key, out List<FracturePiece> cached)) return cached;
            List<FracturePiece> result = Fracturer.Fracture(solid(), style, pieces, seed);
            for (int i = 0; i < result.Count; i++)
            {
                FracturePiece piece = result[i];
                _builder.Clear();
                piece.Solid.AppendTo(_builder, piece.LocalCenter, outer, inner, uvScale, 0.985f);
                piece.Mesh = _builder.ToMesh(key + "#" + i);
                PhysicsBaking.BakeConvex(piece.Mesh);
            }

            _fractures[key] = result;
            return result;
        }

        public void Dispose()
        {
            foreach (Mesh mesh in _meshes.Values)
            {
                UnityObjectUtil.SafeDestroy(mesh);
            }

            foreach (List<FracturePiece> set in _fractures.Values)
            {
                for (int i = 0; i < set.Count; i++)
                {
                    UnityObjectUtil.SafeDestroy(set[i].Mesh);
                }
            }

            _meshes.Clear();
            _fractures.Clear();
        }

        public static string Key(string kind, Vector3 size, string material, int variant)
        {
            return kind + "|" + material + "|" + Mathf.RoundToInt(size.x * 1000f) + "x" + Mathf.RoundToInt(size.y * 1000f) + "x" + Mathf.RoundToInt(size.z * 1000f) + "|v" + variant;
        }
    }

    public static class PhysicsBaking
    {
        /// <summary>
        /// Cooks convex collision data ahead of time so activating a fragment's MeshCollider mid-simulation
        /// does not stall the frame.
        /// </summary>
        public static void BakeConvex(Mesh mesh)
        {
            if (mesh == null) return;
            try
            {
                UnityEngine.Physics.BakeMesh(mesh.GetEntityId(), true);
            }
            catch (Exception e)
            {
                Log.Warn("Physics", "Convex bake failed for " + mesh.name + ": " + e.Message);
            }
        }
    }
}
