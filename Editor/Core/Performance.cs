// ============================================================
//  VRC Outfit Batch Uploader — measured performance figures
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  The numbers, ranks and limits come from the VRChat SDK. This
//  file only answers what a person wants to know about them: what
//  holds the avatar back, and how much less it would have to be.
// ============================================================

using System.Collections.Generic;
using System.Linq;

namespace ShiroTools
{
    /// <summary>VRChat's performance ranks, best first.</summary>
    internal enum PerformanceRank { Unknown, Excellent, Good, Medium, Poor, VeryPoor }

    internal enum MetricKind
    {
        Triangles,
        TextureMemory,   // MB
        MaterialSlots,
        SkinnedMeshes,
        Meshes,
        Bones,
        PhysBones,
        PhysBoneTransforms,
        PhysBoneColliders,
        PhysBoneChecks,
        Contacts,
        Constraints,
        Animators,
        Lights,
        ParticleSystems,
        AudioSources,
        // Most avatars have none of what follows.
        Particles,
        ParticleTriangles,
        ParticleTrails,      // on or off
        ParticleCollision,   // on or off
        TrailRenderers,
        LineRenderers,
        Cloths,
        ClothVertices,
        PhysicsColliders,
        Rigidbodies,
        ConstraintDepth,
        Bounds,              // m, the side that fits its limit worst
        Other                // what later SDKs add; 0 when they keep the figure somewhere else
    }

    internal sealed class Metric
    {
        public MetricKind Kind;
        public string SdkName = "";   // only for MetricKind.Other
        public double Value;
        public PerformanceRank Rank;

        /// <summary>The most each rank allows, from Excellent to Poor. Above the last one it is Very Poor.</summary>
        public double[] Limits = new double[0];

        private double LimitForBetter => Limits.Where(l => l < Value).DefaultIfEmpty(-1).Max();

        /// <summary>The rank the next reduction leads to; Unknown when there is no better one. Several ranks
        /// can share a limit (70,000 triangles are both Good and Poor on PC), then it is the best of them.</summary>
        public PerformanceRank BetterRank
        {
            get
            {
                double limit = LimitForBetter;
                if (limit < 0) return PerformanceRank.Unknown;
                for (int i = 0; i < Limits.Length; i++)
                    if (Limits[i] >= limit) return PerformanceRank.Excellent + i;
                return PerformanceRank.Unknown;
            }
        }

        /// <summary>The value to get down to for <see cref="BetterRank"/>.</summary>
        public double BetterLimit => LimitForBetter;

        /// <summary>The value VRChat still rates Poor. Above it, many people do not see the avatar.</summary>
        public double WorstLimit => Limits.Length > 0 ? Limits[Limits.Length - 1] : 0;

        /// <summary>0…1 of <see cref="WorstLimit"/>, for a bar.</summary>
        public double Fill => WorstLimit <= 0 ? (Value > 0 ? 1 : 0) : System.Math.Min(1, Value / WorstLimit);
    }

    internal sealed class PerformanceReport
    {
        public PerformanceRank Rank;
        public List<Metric> Metrics = new List<Metric>();

        public Metric Find(MetricKind kind) => Metrics.FirstOrDefault(m => m.Kind == kind);

        /// <summary>The figures the overall rank comes from. Empty for Excellent: nothing holds that back.</summary>
        public List<Metric> HeldBackBy => Rank <= PerformanceRank.Excellent
            ? new List<Metric>()
            : Metrics.Where(m => m.Rank == Rank).ToList();
    }
}
