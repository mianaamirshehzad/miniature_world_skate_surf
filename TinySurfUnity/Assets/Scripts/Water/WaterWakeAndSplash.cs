using UnityEngine;
using TinySurf.Physics;

namespace TinySurf.Water
{
    /// <summary>
    /// Drives the wake TrailRenderer behind the board, continuous water spray while planing,
    /// and a scaled splash particle burst upon landing on water.
    /// </summary>
    public class WaterWakeAndSplash : MonoBehaviour
    {
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private TrailRenderer wakeTrail;
        [SerializeField] private ParticleSystem continuousSprayParticles;
        [SerializeField] private ParticleSystem landingSplashBurst;

        private ParticleSystem.EmissionModule _sprayEmission;
        private bool _hasSpray;

        private void Awake()
        {
            if (continuousSprayParticles != null)
            {
                _sprayEmission = continuousSprayParticles.emission;
                _hasSpray = true;
            }
        }

        private void OnEnable()
        {
            if (boardPhysics != null)
                boardPhysics.OnLanded += HandleLanded;
        }

        private void OnDisable()
        {
            if (boardPhysics != null)
                boardPhysics.OnLanded -= HandleLanded;
        }

        private void HandleLanded(float impactSpeed, bool isLevel)
        {
            if (boardPhysics == null || landingSplashBurst == null) return;
            if (!boardPhysics.IsWetSurface) return;

            // Level landings keep speed and produce a bigger, cleaner splash burst
            int burstCount = isLevel
                ? Mathf.Clamp(Mathf.RoundToInt(impactSpeed * 4.5f), 20, 65)
                : Mathf.Clamp(Mathf.RoundToInt(impactSpeed * 2.5f), 10, 35);

            landingSplashBurst.Emit(burstCount);
        }

        private void Update()
        {
            if (boardPhysics == null) return;

            bool onWater = boardPhysics.CurrentState == BoardState.WaterPlane ||
                           boardPhysics.CurrentState == BoardState.Sinking;

            if (wakeTrail != null)
                wakeTrail.emitting = onWater;

            if (_hasSpray)
            {
                float speedNorm = Mathf.Clamp01(boardPhysics.ForwardSpeed / 26f);
                _sprayEmission.rateOverTime = onWater ? Mathf.Lerp(10f, 55f, speedNorm) : 0f;
            }
        }
    }
}
