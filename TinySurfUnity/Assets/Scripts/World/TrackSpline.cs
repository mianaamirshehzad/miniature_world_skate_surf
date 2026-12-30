using System;
using UnityEngine;

namespace TinySurf.World
{
    public enum TrackZoneType
    {
        ManicuredGrass = 0,
        WildGarden = 1,
        BrickTunnel = 2,
        PondsAndRiver = 3
    }

    [Serializable]
    public struct ZoneSegment
    {
        public TrackZoneType zoneType;
        public float startDistance;
        public float endDistance;
        [Tooltip("Length in meters over which lighting, fog, and surface blend into this zone.")]
        public float blendLength;
        public bool isWaterSurface;
        [Tooltip("Half-width of the rideable track in this zone.")]
        public float halfWidth;
    }

    /// <summary>
    /// Continuous Catmull-Rom spline track that winds smoothly through all 4 biomes
    /// without hard cuts, exposing tangent, normal, lateral offset, and zone blend weights.
    /// </summary>
    public class TrackSpline : MonoBehaviour
    {
        [Header("Spline Control Points (World Space)")]
        [SerializeField] private Transform[] controlPoints;
        [SerializeField] private float defaultHalfWidth = 5.25f;

        [Header("Continuous Zone Layout (Meters along spline)")]
        [SerializeField] private ZoneSegment[] zones = new ZoneSegment[]
        {
            new ZoneSegment { zoneType = TrackZoneType.ManicuredGrass, startDistance = 0f,    endDistance = 550f,  blendLength = 40f, isWaterSurface = false, halfWidth = 5.25f },
            new ZoneSegment { zoneType = TrackZoneType.WildGarden,     startDistance = 550f,  endDistance = 1150f, blendLength = 50f, isWaterSurface = false, halfWidth = 5.25f },
            new ZoneSegment { zoneType = TrackZoneType.BrickTunnel,    startDistance = 1150f, endDistance = 1600f, blendLength = 35f, isWaterSurface = false, halfWidth = 4.75f },
            new ZoneSegment { zoneType = TrackZoneType.PondsAndRiver,  startDistance = 1600f, endDistance = 3200f, blendLength = 60f, isWaterSurface = true,  halfWidth = 5.75f }
        };

        private const int LutSamplesPerSegment = 24;
        private Vector3[] _lutPositions;
        private float[] _lutDistances;
        private float _totalLength;

        public float TotalLength => _totalLength;
        public ZoneSegment[] Zones => zones;

        private void Awake()
        {
            BuildLookupTable();
        }

        /// <summary>
        /// Precomputes arc-length parameterization so constant-speed auto-run
        /// never speeds up or slows down across uneven spline control points.
        /// </summary>
        public void BuildLookupTable()
        {
            if (controlPoints == null || controlPoints.Length < 4)
            {
                // Fallback straight track if grey-boxing without placed control points
                _totalLength = 3200f;
                _lutPositions = new[] { Vector3.zero, Vector3.forward * _totalLength };
                _lutDistances = new[] { 0f, _totalLength };
                return;
            }

            int segCount = controlPoints.Length - 3;
            int totalSamples = segCount * LutSamplesPerSegment + 1;
            _lutPositions = new Vector3[totalSamples];
            _lutDistances = new float[totalSamples];

            float accumDist = 0f;
            int idx = 0;

            for (int s = 0; s < segCount; s++)
            {
                Vector3 p0 = controlPoints[s].position;
                Vector3 p1 = controlPoints[s + 1].position;
                Vector3 p2 = controlPoints[s + 2].position;
                Vector3 p3 = controlPoints[s + 3].position;

                int steps = (s == segCount - 1) ? LutSamplesPerSegment + 1 : LutSamplesPerSegment;
                for (int i = 0; i < steps; i++)
                {
                    float t = i / (float)LutSamplesPerSegment;
                    Vector3 pos = CatmullRom(p0, p1, p2, p3, t);
                    if (idx > 0)
                    {
                        accumDist += Vector3.Distance(_lutPositions[idx - 1], pos);
                    }
                    _lutPositions[idx] = pos;
                    _lutDistances[idx] = accumDist;
                    idx++;
                }
            }

            _totalLength = Mathf.Max(1f, accumDist);
        }

        public void Evaluate(float distance, out Vector3 centerPos, out Vector3 forward, out Vector3 right)
        {
            if (_lutPositions == null || _lutPositions.Length < 2) BuildLookupTable();

            float d = Mathf.Clamp(distance, 0f, _totalLength);
            int lo = 0;
            int hi = _lutDistances.Length - 1;

            while (lo < hi - 1)
            {
                int mid = (lo + hi) >> 1;
                if (_lutDistances[mid] <= d) lo = mid;
                else hi = mid;
            }

            float segLen = Mathf.Max(0.0001f, _lutDistances[hi] - _lutDistances[lo]);
            float alpha = Mathf.Clamp01((d - _lutDistances[lo]) / segLen);

            centerPos = Vector3.Lerp(_lutPositions[lo], _lutPositions[hi], alpha);
            forward = (_lutPositions[hi] - _lutPositions[lo]).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            right = Vector3.Cross(Vector3.up, forward).normalized;
        }

        /// <summary>
        /// Returns active zone and smooth 0..1 transition blend into the next zone.
        /// </summary>
        public void GetZoneAtDistance(float distance, out ZoneSegment activeZone, out ZoneSegment nextZone, out float blendToNext)
        {
            activeZone = zones[0];
            nextZone = zones[0];
            blendToNext = 0f;

            for (int i = 0; i < zones.Length; i++)
            {
                if (distance >= zones[i].startDistance && (distance < zones[i].endDistance || i == zones.Length - 1))
                {
                    activeZone = zones[i];
                    if (i + 1 < zones.Length)
                    {
                        nextZone = zones[i + 1];
                        float blendStart = zones[i].endDistance - Mathf.Max(1f, nextZone.blendLength);
                        if (distance > blendStart)
                        {
                            blendToNext = Mathf.Clamp01((distance - blendStart) / Mathf.Max(1f, nextZone.blendLength));
                        }
                    }
                    else
                    {
                        nextZone = activeZone;
                    }
                    return;
                }
            }
        }

        public float GetHalfWidthAtDistance(float distance)
        {
            GetZoneAtDistance(distance, out var active, out var next, out float blend);
            float w = Mathf.Lerp(active.halfWidth, next.halfWidth, blend);
            return w > 0.1f ? w : defaultHalfWidth;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }
    }
}
