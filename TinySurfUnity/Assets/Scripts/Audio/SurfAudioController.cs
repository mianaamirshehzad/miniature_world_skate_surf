using UnityEngine;
using TinySurf.Physics;
using TinySurf.World;

namespace TinySurf.Audio
{
    /// <summary>
    /// Layered, speed-driven procedural/clip audio controller:
    /// - Wood wheels rolling on boardwalk/land
    /// - Water-rush loop (pitch & volume follow forward speed)
    /// - Wind loop, ambient birds/nature, landing splashes, board knocks on jump
    /// - Tunnel echo via AudioReverbZone toggle/blend
    /// </summary>
    public class SurfAudioController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private TrackSpline trackSpline;
        [SerializeField] private AudioReverbZone tunnelReverbZone;

        [Header("Looping Audio Sources")]
        [SerializeField] private AudioSource wheelsLoopSource;
        [SerializeField] private AudioSource waterRushLoopSource;
        [SerializeField] private AudioSource windLoopSource;
        [SerializeField] private AudioSource natureAmbienceSource;

        [Header("One-Shot SFX")]
        [SerializeField] private AudioSource sfxOneShotSource;
        [SerializeField] private AudioClip boardJumpKnockClip;
        [SerializeField] private AudioClip waterSplashClip;
        [SerializeField] private AudioClip landWoodThudClip;

        [Header("Pitch / Volume Curves")]
        [SerializeField] private float maxRefSpeed = 28f;
        [SerializeField] private Vector2 waterPitchRange = new Vector2(0.8f, 1.45f);
        [SerializeField] private Vector2 wheelPitchRange = new Vector2(0.85f, 1.35f);

        private void OnEnable()
        {
            if (boardPhysics != null)
            {
                boardPhysics.OnJumped += HandleJumped;
                boardPhysics.OnLanded += HandleLanded;
            }
        }

        private void OnDisable()
        {
            if (boardPhysics != null)
            {
                boardPhysics.OnJumped -= HandleJumped;
                boardPhysics.OnLanded -= HandleLanded;
            }
        }

        private void HandleJumped()
        {
            if (sfxOneShotSource != null && boardJumpKnockClip != null)
                sfxOneShotSource.PlayOneShot(boardJumpKnockClip, 0.85f);
        }

        private void HandleLanded(float impactSpeed, bool isLevel)
        {
            if (sfxOneShotSource == null || boardPhysics == null) return;

            float vol = Mathf.Clamp01(impactSpeed / 14f) * (isLevel ? 1f : 0.7f);
            AudioClip clip = boardPhysics.IsWetSurface ? waterSplashClip : landWoodThudClip;
            if (clip != null) sfxOneShotSource.PlayOneShot(clip, vol);
        }

        private void Update()
        {
            if (boardPhysics == null) return;

            float speedNorm = Mathf.Clamp01(boardPhysics.ForwardSpeed / Mathf.Max(1f, maxRefSpeed));
            bool onLand = boardPhysics.CurrentState == BoardState.Land;
            bool onWater = boardPhysics.CurrentState == BoardState.WaterPlane || boardPhysics.CurrentState == BoardState.Sinking;
            bool inAir = boardPhysics.CurrentState == BoardState.Airborne || boardPhysics.CurrentState == BoardState.Glide;

            // Wood wheels rolling
            if (wheelsLoopSource != null)
            {
                wheelsLoopSource.volume = Mathf.Lerp(wheelsLoopSource.volume, onLand ? 0.65f * speedNorm : 0f, 10f * Time.deltaTime);
                wheelsLoopSource.pitch = Mathf.Lerp(wheelPitchRange.x, wheelPitchRange.y, speedNorm);
            }

            // Water rush loop
            if (waterRushLoopSource != null)
            {
                waterRushLoopSource.volume = Mathf.Lerp(waterRushLoopSource.volume, onWater ? 0.8f * speedNorm : 0f, 8f * Time.deltaTime);
                waterRushLoopSource.pitch = Mathf.Lerp(waterPitchRange.x, waterPitchRange.y, speedNorm);
            }

            // Wind scales up with speed & airborne/gliding
            if (windLoopSource != null)
            {
                float targetWind = (inAir ? 0.75f : 0.35f) * speedNorm;
                windLoopSource.volume = Mathf.Lerp(windLoopSource.volume, targetWind, 6f * Time.deltaTime);
                windLoopSource.pitch = Mathf.Lerp(0.9f, 1.3f, speedNorm);
            }

            // Tunnel reverb & nature ambience ducking
            if (trackSpline != null)
            {
                trackSpline.GetZoneAtDistance(boardPhysics.TrackDistance, out var active, out var next, out float blend);
                bool inTunnel = active.zoneType == TrackZoneType.BrickTunnel || (next.zoneType == TrackZoneType.BrickTunnel && blend > 0.5f);

                if (tunnelReverbZone != null)
                    tunnelReverbZone.enabled = inTunnel;

                if (natureAmbienceSource != null)
                    natureAmbienceSource.volume = Mathf.Lerp(natureAmbienceSource.volume, inTunnel ? 0.1f : 0.55f, 3f * Time.deltaTime);
            }
        }
    }
}
