using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.36: exact per-scan cache of ray results. A surface scan scores many nearby
    /// spots for the same word, so the same probes repeat against an unchanged world.
    /// The key uses the exact double bits and the stored hit is copied as it was, so the
    /// search sees the same answers in the same order and placements stay identical.
    /// </summary>
    public sealed class CachedRayWorld : IRayWorld
    {
        private readonly IRayWorld _world;
        private readonly Dictionary<RayQuery, CachedHit> _cache =
            new Dictionary<RayQuery, CachedHit>(512);

        private struct RayQuery : IEquatable<RayQuery>
        {
            public long Ox;
            public long Oy;
            public long Oz;
            public long Dx;
            public long Dy;
            public long Dz;
            public long Reach;

            public bool Equals(RayQuery other)
            {
                return Ox == other.Ox && Oy == other.Oy && Oz == other.Oz &&
                       Dx == other.Dx && Dy == other.Dy && Dz == other.Dz &&
                       Reach == other.Reach;
            }

            public override bool Equals(object obj)
            {
                return obj is RayQuery && Equals((RayQuery)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = Ox.GetHashCode();
                    hash = hash * 397 ^ Oy.GetHashCode();
                    hash = hash * 397 ^ Oz.GetHashCode();
                    hash = hash * 397 ^ Dx.GetHashCode();
                    hash = hash * 397 ^ Dy.GetHashCode();
                    hash = hash * 397 ^ Dz.GetHashCode();
                    return hash * 397 ^ Reach.GetHashCode();
                }
            }
        }

        private struct CachedHit
        {
            public bool Found;
            public RayHit Hit;
        }

        public CachedRayWorld(IRayWorld world)
        {
            _world = world;
        }

        /// <summary>Rays asked of this wrapper, and answers served from its cache.</summary>
        public int Requests { get; private set; }
        public int Hits { get; private set; }

        public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
        {
            Requests++;
            hit = new RayHit();
            if (_world == null || maxDistance <= 0.0)
            {
                return false;
            }

            var key = new RayQuery
            {
                Ox = BitConverter.DoubleToInt64Bits(origin.X),
                Oy = BitConverter.DoubleToInt64Bits(origin.Y),
                Oz = BitConverter.DoubleToInt64Bits(origin.Z),
                Dx = BitConverter.DoubleToInt64Bits(direction.X),
                Dy = BitConverter.DoubleToInt64Bits(direction.Y),
                Dz = BitConverter.DoubleToInt64Bits(direction.Z),
                Reach = BitConverter.DoubleToInt64Bits(maxDistance)
            };

            CachedHit cached;
            if (_cache.TryGetValue(key, out cached))
            {
                Hits++;
                hit = cached.Hit;
                return cached.Found;
            }

            var found = _world.Cast(origin, direction, maxDistance, out hit);
            cached = new CachedHit { Found = found, Hit = hit };
            _cache[key] = cached;
            return found;
        }
    }
}
