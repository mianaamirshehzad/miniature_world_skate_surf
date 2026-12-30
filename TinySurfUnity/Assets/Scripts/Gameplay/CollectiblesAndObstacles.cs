using System.Collections.Generic;
using UnityEngine;
using TinySurf.Core;
using TinySurf.Physics;
using TinySurf.World;

namespace TinySurf.Gameplay
{
    public enum TrackItemKind
    {
        Gem,
        Obstacle,
        LaunchRamp,
        LaunchLog,
        LilyPadLauncher
    }

    /// <summary>
    /// Streams pooled gems, obstacles, and launch ramps/logs/lily pads along the spline
    /// and checks lightweight distance/bounds interactions without Rigidbody overhead.
    /// </summary>
    public class CollectiblesAndObstacles : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TrackSpline trackSpline;
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private ObjectPool objectPool;

        [Header("Prefabs & Pool Keys")]
        [SerializeField] private GameObject gemPrefab;
        [SerializeField] private GameObject obstaclePrefab;
        [SerializeField] private GameObject rampPrefab;
        [SerializeField] private GameObject logLauncherPrefab;
        [SerializeField] private GameObject lilyPadLauncherPrefab;

        [Header("Spawn Cadence")]
        [SerializeField] private float spawnAheadDistance = 90f;
        [SerializeField] private float despawnBehindDistance = 12f;

        private struct SpawnedItem
        {
            public TrackItemKind kind;
            public string poolKey;
            public GameObject instance;
            public float trackDistance;
            public float lateralOffset;
            public float heightOffset;
        }

        private readonly List<SpawnedItem> _items = new List<SpawnedItem>();
        private float _nextObstacleDist = 28f;
        private float _nextGemDist = 18f;
        private float _nextLauncherDist = 45f;

        private void Start()
        {
            if (objectPool == null) return;
            if (gemPrefab != null) objectPool.RegisterPool("gem", gemPrefab, 24);
            if (obstaclePrefab != null) objectPool.RegisterPool("obstacle", obstaclePrefab, 16);
            if (rampPrefab != null) objectPool.RegisterPool("ramp", rampPrefab, 6);
            if (logLauncherPrefab != null) objectPool.RegisterPool("log", logLauncherPrefab, 6);
            if (lilyPadLauncherPrefab != null) objectPool.RegisterPool("lilypad", lilyPadLauncherPrefab, 6);
        }

        private void Update()
        {
            if (boardPhysics == null || trackSpline == null || objectPool == null) return;

            float d = boardPhysics.TrackDistance;
            float horizon = Mathf.Min(trackSpline.TotalLength, d + spawnAheadDistance);

            while (_nextObstacleDist < horizon)
            {
                SpawnSingle(_nextObstacleDist, TrackItemKind.Obstacle, "obstacle");
                _nextObstacleDist += Random.Range(14f, 24f);
            }

            while (_nextGemDist < horizon)
            {
                float lane = Random.Range(-3.2f, 3.2f);
                for (int i = 0; i < 4; i++)
                    SpawnSingle(_nextGemDist + i * 2.5f, TrackItemKind.Gem, "gem", lane, 0.75f);
                _nextGemDist += Random.Range(22f, 32f);
            }

            while (_nextLauncherDist < horizon)
            {
                trackSpline.GetZoneAtDistance(_nextLauncherDist, out var zone, out _, out _);
                TrackItemKind kind = zone.isWaterSurface
                    ? (Random.value > 0.5f ? TrackItemKind.LilyPadLauncher : TrackItemKind.LaunchLog)
                    : TrackItemKind.LaunchRamp;
                string key = kind == TrackItemKind.LilyPadLauncher ? "lilypad" : (kind == TrackItemKind.LaunchLog ? "log" : "ramp");
                SpawnSingle(_nextLauncherDist, kind, key);
                _nextLauncherDist += Random.Range(38f, 56f);
            }

            CheckInteractionsAndCull(d);
        }

        private void SpawnSingle(float dist, TrackItemKind kind, string poolKey, float? forcedLat = null, float heightOffset = 0.2f)
        {
            float halfW = trackSpline.GetHalfWidthAtDistance(dist) - 1.0f;
            float lat = forcedLat ?? Random.Range(-halfW, halfW);
            trackSpline.Evaluate(dist, out Vector3 center, out Vector3 fwd, out Vector3 right);
            Vector3 pos = center + right * lat + Vector3.up * heightOffset;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

            GameObject obj = objectPool.Spawn(poolKey, pos, rot);
            if (obj != null)
            {
                _items.Add(new SpawnedItem
                {
                    kind = kind,
                    poolKey = poolKey,
                    instance = obj,
                    trackDistance = dist,
                    lateralOffset = lat,
                    heightOffset = heightOffset
                });
            }
        }

        private void CheckInteractionsAndCull(float currentDist)
        {
            float playerLat = boardPhysics.LateralOffset;
            float playerY = boardPhysics.VerticalPosition;

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                if (item.trackDistance < currentDist - despawnBehindDistance)
                {
                    objectPool.Despawn(item.poolKey, item.instance);
                    _items.RemoveAt(i);
                    continue;
                }

                float dz = Mathf.Abs(item.trackDistance - currentDist);
                float dx = Mathf.Abs(item.lateralOffset - playerLat);

                if (item.kind == TrackItemKind.Gem && dz < 1.3f && dx < 1.1f && Mathf.Abs(playerY - item.heightOffset) < 1.5f)
                {
                    if (gameManager != null) gameManager.AddGem(1);
                    objectPool.Despawn(item.poolKey, item.instance);
                    _items.RemoveAt(i);
                }
                else if (item.kind == TrackItemKind.Obstacle && dz < 1.1f && dx < 0.9f && playerY < 0.85f && boardPhysics.CurrentState != BoardState.Glide)
                {
                    boardPhysics.ApplyObstacleSlowdown(0.45f);
                    objectPool.Despawn(item.poolKey, item.instance);
                    _items.RemoveAt(i);
                }
                else if ((item.kind == TrackItemKind.LaunchRamp || item.kind == TrackItemKind.LaunchLog || item.kind == TrackItemKind.LilyPadLauncher)
                         && dz < 1.6f && dx < 1.4f && playerY < 1.2f)
                {
                    bool triggerGlide = item.kind == TrackItemKind.LaunchRamp;
                    boardPhysics.LaunchAlongArc(triggerGlide ? 13.5f : 11.5f, 3.5f, triggerGlide);
                    objectPool.Despawn(item.poolKey, item.instance);
                    _items.RemoveAt(i);
                }
            }
        }
    }
}
