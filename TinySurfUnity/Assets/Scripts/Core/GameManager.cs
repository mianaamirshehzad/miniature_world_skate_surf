using UnityEngine;
using TinySurf.CameraSystem;
using TinySurf.Physics;
using TinySurf.World;

namespace TinySurf.Core
{
    /// <summary>
    /// Orchestrates the endless-runner loop: run state, gem/score tracking,
    /// camera switching (V), and respawning at the last safe pond on wipeout.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private SurfCameraController cameraController;
        [SerializeField] private TrackSpline trackSpline;

        public int Score { get; private set; }
        public int Gems { get; private set; }
        public bool IsPlaying { get; private set; }

        private void Start()
        {
            StartRun();
        }

        private void OnEnable()
        {
            if (boardPhysics != null)
                boardPhysics.OnMissedWater += HandleMissedWater;
        }

        private void OnDisable()
        {
            if (boardPhysics != null)
                boardPhysics.OnMissedWater -= HandleMissedWater;
        }

        public void StartRun()
        {
            Score = 0;
            Gems = 0;
            IsPlaying = true;
            if (boardPhysics != null) boardPhysics.InitializeRun(0f);
        }

        public void AddGem(int value = 1)
        {
            Gems += value;
            Score += 50 * value;
        }

        private void HandleMissedWater()
        {
            if (boardPhysics != null)
                boardPhysics.RespawnAtLastPond();
        }

        private void Update()
        {
            if (!IsPlaying || boardPhysics == null) return;

            Score = Mathf.Max(Score, Mathf.FloorToInt(boardPhysics.TrackDistance * 2f) + Gems * 50);

            if (UnityEngine.Input.GetKeyDown(KeyCode.V) && cameraController != null)
            {
                cameraController.CycleViewMode();
            }
        }
    }
}
