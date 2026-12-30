using System.Collections.Generic;
using UnityEngine;
using TinySurf.Core;
using TinySurf.Physics;
using TinySurf.World;

namespace TinySurf.Environment
{
    public enum FoliageAssetType
    {
        OakTree = 0,
        WillowTree = 1,
        Fern = 2,
        Reeds = 3,
        LilyPad = 4,
        Sunflower = 5,
        TallGrass = 6,
        Rock = 7,
        Root = 8
    }

    [System.Serializable]
    public struct ScatterAssetConfig
    {
        public FoliageAssetType type;
        public string poolKey;
        public GameObject prefab;
        public Vector2 scaleRange;
        public float minEdgeOffset;
        public float maxEdgeOffset;
        [Tooltip("Allow spawning inside the water edge (e.g., reeds, lily pads).")]
        public bool waterEdgeOnly;
    }

    /// <summary>
    /// Continuously scatters 9 varied macro-scale plant/tree/rock assets along both sides
    /// of the spline track using ObjectPool and GPU-instanced tall grass batches.
    /// </summary>
    public class EnvironmentScatterer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TrackSpline trackSpline;
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private ObjectPool objectPool;

        [Header("8+ Varied Macro Assets (Poly Haven / Quaternius)")]
        [SerializeField] private ScatterAssetConfig[] assetConfigs;

        [Header("Streaming Window & Density")]
        [SerializeField] private float spawnAheadDistance = 95f;
        [SerializeField] private float despawnBehindDistance = 18f;
        [SerializeField] private float baseStepMeters = 3.5f;
        [SerializeField] [Range(0.25f, 1f)] private float densityMultiplier = 1f;

        [Header("GPU Instanced Tall Grass")]
        [SerializeField] private Mesh grassMesh;
        [SerializeField] private Material grassInstancedMaterial;
        [SerializeField] private int grassInstancesPerCluster = 24;

        private struct ActiveProp
        {
            public string poolKey;
            public GameObject instance;
            public float trackDistance;
        }

        private readonly List<ActiveProp> _activeProps = new List<ActiveProp>();
        private readonly List<Matrix4x4> _grassMatrices = new List<Matrix4x4>(1024);
        private float _nextSpawnDistance;

        private static readonly int WindTimeId = Shader.PropertyToID("_WindTime");

        private void Start()
        {
            if (objectPool != null && assetConfigs != null)
            {
                foreach (var cfg in assetConfigs)
                {
                    if (cfg.prefab != null && !string.IsNullOrEmpty(cfg.poolKey))
                        objectPool.RegisterPool(cfg.poolKey, cfg.prefab, 16);
                }
            }
            _nextSpawnDistance = 8f;
        }

        public void SetDensityMultiplier(float multiplier)
        {
            densityMultiplier = Mathf.Clamp(multiplier, 0.25f, 1f);
        }

        private void Update()
        {
            if (boardPhysics == null || trackSpline == null) return;

            Shader.SetGlobalFloat(WindTimeId, Time.time);

            float currentDist = boardPhysics.TrackDistance;
            float targetAhead = Mathf.Min(trackSpline.TotalLength, currentDist + spawnAheadDistance);
            float step = baseStepMeters / Mathf.Max(0.25f, densityMultiplier);

            while (_nextSpawnDistance < targetAhead)
            {
                SpawnPairAt(_nextSpawnDistance);
                _nextSpawnDistance += step;
            }

            // Despawn behind camera
            float cullDist = currentDist - despawnBehindDistance;
            for (int i = _activeProps.Count - 1; i >= 0; i--)
            {
                if (_activeProps[i].trackDistance < cullDist)
                {
                    if (objectPool != null)
                        objectPool.Despawn(_activeProps[i].poolKey, _activeProps[i].instance);
                    _activeProps.RemoveAt(i);
                }
            }

            // Render GPU-instanced grass clusters if assigned
            if (grassMesh != null && grassInstancedMaterial != null && _grassMatrices.Count > 0)
            {
                int batchSize = Mathf.Min(_grassMatrices.Count, 1023);
                Graphics.DrawMeshInstanced(grassMesh, 0, grassInstancedMaterial, _grassMatrices.GetRange(0, batchSize));
            }
        }

        private void SpawnPairAt(float dist)
        {
            if (assetConfigs == null || assetConfigs.Length == 0 || objectPool == null) return;

            trackSpline.Evaluate(dist, out Vector3 center, out Vector3 fwd, out Vector3 right);
            trackSpline.GetZoneAtDistance(dist, out var zone, out _, out _);
            float halfW = trackSpline.GetHalfWidthAtDistance(dist);

            for (int side = -1; side <= 1; side += 2)
            {
                // Pick a valid asset for this zone
                ScatterAssetConfig cfg = assetConfigs[Random.Range(0, assetConfigs.Length)];
                if (cfg.waterEdgeOnly && !zone.isWaterSurface) continue;
                if (zone.zoneType == TrackZoneType.BrickTunnel && (cfg.type == FoliageAssetType.OakTree || cfg.type == FoliageAssetType.WillowTree))
                    continue;

                float lateral = side * (halfW + Random.Range(cfg.minEdgeOffset, cfg.maxEdgeOffset));
                Vector3 pos = center + right * lateral;
                Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float scale = Random.Range(cfg.scaleRange.x, cfg.scaleRange.y);

                GameObject obj = objectPool.Spawn(cfg.poolKey, pos, rot);
                if (obj != null)
                {
                    obj.transform.localScale = Vector3.one * scale;
                    _activeProps.Add(new ActiveProp { poolKey = cfg.poolKey, instance = obj, trackDistance = dist });
                }

                // Queue GPU-instanced grass blades around non-tunnel zones
                if (grassMesh != null && zone.zoneType != TrackZoneType.BrickTunnel && _grassMatrices.Count < 950)
                {
                    for (int g = 0; g < Mathf.RoundToInt(grassInstancesPerCluster * densityMultiplier); g++)
                    {
                        Vector3 gPos = pos + new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f));
                        Quaternion gRot = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f));
                        Vector3 gScale = Vector3.one * Random.Range(0.75f, 1.45f);
                        _grassMatrices.Add(Matrix4x4.TRS(gPos, gRot, gScale));
                    }
                }
            }
        }
    }
}
