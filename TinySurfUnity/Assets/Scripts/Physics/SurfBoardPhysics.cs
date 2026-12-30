using System;
using UnityEngine;
using TinySurf.Input;
using TinySurf.World;

namespace TinySurf.Physics
{
    public enum BoardState
    {
        Land,
        WaterPlane,
        Airborne,
        Glide,
        Sinking
    }

    /// <summary>
    /// Custom non-Rigidbody skateboard & water-hover physics.
    /// Samples water/ground at 4 corner points, applies a spring-damper ride height,
    /// derives pitch/roll, handles planing vs sinking, lateral drift on water,
    /// 0.1s coyote time + input buffering, and mild landing assist.
    /// </summary>
    public class SurfBoardPhysics : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TrackSpline trackSpline;
        [SerializeField] private WaterSurfaceSampler waterSampler;
        [SerializeField] private SurfInputHandler inputHandler;

        [Header("Speed & Drag")]
        [SerializeField] private float baseRunSpeed = 16f;
        [SerializeField] private float maxSpeed = 28f;
        [SerializeField] private float acceleration = 2.5f;
        [SerializeField] private float landDrag = 0.25f;
        [SerializeField] private float waterDrag = 0.95f;

        [Header("Steering & Lateral Grip")]
        [SerializeField] private float landSteerSpeed = 11f;
        [SerializeField] private float landLateralGrip = 14f;
        [SerializeField] private float waterSteerSpeed = 9.5f;
        [SerializeField] private float waterLateralGrip = 4.2f; // Looser grip -> carves drift & recover

        [Header("4-Point Spring-Damper & Planing")]
        [SerializeField] private float boardHalfLength = 0.85f;
        [SerializeField] private float boardHalfWidth = 0.38f;
        [SerializeField] private float targetRideHeight = 0.18f;
        [SerializeField] private float springStiffness = 110f;
        [SerializeField] private float springDamper = 16f;
        [SerializeField] private float minPlaningSpeed = 11.5f;
        [SerializeField] private float sinkRate = 0.45f;
        [SerializeField] private float maxSinkDepth = 0.55f;

        [Header("Jumping, Coyote Time & Landing Assist")]
        [SerializeField] private float jumpVelocity = 11.5f;
        [SerializeField] private float gravity = 28f;
        [SerializeField] private float coyoteTimeWindow = 0.1f; // 0.1s late-jump window
        [SerializeField] private float jumpBufferWindow = 0.12f;
        [SerializeField] private float glideGravityScale = 0.22f;
        [SerializeField] private float glideDuration = 4.2f;
        [SerializeField] private float levelLandingAngleThreshold = 14f;
        [SerializeField] private float landingAssistRate = 3.5f; // Mild auto-leveling

        public BoardState CurrentState { get; private set; } = BoardState.Land;
        public float ForwardSpeed { get; private set; }
        public float TrackDistance { get; private set; }
        public float LateralOffset { get; private set; }
        public float LateralVelocity { get; private set; }
        public float VerticalPosition { get; private set; }
        public float VerticalVelocity { get; private set; }
        public float CurrentPitchDeg { get; private set; }
        public float CurrentRollDeg { get; private set; }
        public float WobbleIntensity { get; private set; }
        public float GlideRemaining { get; private set; }
        public bool IsWetSurface { get; private set; }

        public event Action<float, bool> OnLanded; // (impactSpeed, isLevelLanding)
        public event Action OnJumped;
        public event Action OnMissedWater;
        public event Action OnGlideStarted;

        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _sinkDepth;
        private float _lastSafePondDistance;
        private float _lastSafePondLateral;
        private bool _wasAirborne;

        public void InitializeRun(float startDistance = 0f)
        {
            TrackDistance = startDistance;
            LateralOffset = 0f;
            LateralVelocity = 0f;
            ForwardSpeed = baseRunSpeed;
            VerticalPosition = 0.2f;
            VerticalVelocity = 0f;
            GlideRemaining = 0f;
            WobbleIntensity = 0f;
            _sinkDepth = 0f;
            _lastSafePondDistance = startDistance;
            _lastSafePondLateral = 0f;
            CurrentState = BoardState.Land;
            UpdateTransformOnSpline();
        }

        public void RespawnAtLastPond()
        {
            TrackDistance = _lastSafePondDistance;
            LateralOffset = _lastSafePondLateral;
            LateralVelocity = 0f;
            VerticalPosition = 0.35f;
            VerticalVelocity = 0f;
            ForwardSpeed = Mathf.Max(baseRunSpeed, minPlaningSpeed + 2f);
            _sinkDepth = 0f;
            WobbleIntensity = 0.3f;
            CurrentState = BoardState.WaterPlane;
            UpdateTransformOnSpline();
        }

        /// <summary>
        /// Launches rider along a calculated parabolic arc from ramps, logs, or lily pads.
        /// </summary>
        public void LaunchAlongArc(float launchUpVelocity, float forwardBoost, bool triggerGlide)
        {
            VerticalVelocity = launchUpVelocity;
            ForwardSpeed = Mathf.Min(maxSpeed + 4f, ForwardSpeed + forwardBoost);
            _coyoteTimer = 0f;

            if (triggerGlide)
            {
                GlideRemaining = glideDuration;
                CurrentState = BoardState.Glide;
                OnGlideStarted?.Invoke();
            }
            else
            {
                CurrentState = BoardState.Airborne;
            }
        }

        public void ApplyObstacleSlowdown(float speedLossFactor = 0.45f)
        {
            ForwardSpeed = Mathf.Max(minPlaningSpeed * 0.7f, ForwardSpeed * (1f - speedLossFactor));
            WobbleIntensity = 1f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f || trackSpline == null) return;

            // 1. Input buffering for jump
            if (inputHandler != null && inputHandler.JumpPressedThisFrame)
                _jumpBufferTimer = jumpBufferWindow;
            else
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - dt);

            // 2. Query active spline zone
            trackSpline.GetZoneAtDistance(TrackDistance, out var activeZone, out var nextZone, out float zoneBlend);
            bool zoneIsWater = zoneBlend > 0.5f ? nextZone.isWaterSurface : activeZone.isWaterSurface;
            float halfWidth = trackSpline.GetHalfWidthAtDistance(TrackDistance);

            // 3. Lateral steering (drift on water vs crisp grip on land)
            float steer = inputHandler != null ? inputHandler.SteerAxis : 0f;
            float targetLatVel = steer * (zoneIsWater ? waterSteerSpeed : landSteerSpeed);
            float grip = (CurrentState == BoardState.Airborne || CurrentState == BoardState.Glide)
                ? 2.2f
                : (zoneIsWater ? waterLateralGrip : landLateralGrip);

            LateralVelocity = Mathf.Lerp(LateralVelocity, targetLatVel, grip * dt);
            LateralOffset = Mathf.Clamp(LateralOffset + LateralVelocity * dt, -halfWidth + 0.45f, halfWidth - 0.45f);

            // 4. Forward speed, drag, and river current
            float drag = zoneIsWater ? waterDrag : landDrag;
            float targetSpeed = Mathf.Min(maxSpeed, baseRunSpeed + TrackDistance * 0.004f);
            if (zoneIsWater && waterSampler != null)
            {
                targetSpeed += waterSampler.RiverCurrentSpeed;
            }
            ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, targetSpeed, (acceleration - drag * 0.35f) * dt);
            TrackDistance += ForwardSpeed * dt;

            // 5. Evaluate 4-point surface heights (Front-Left, Front-Right, Back-Left, Back-Right)
            trackSpline.Evaluate(TrackDistance, out Vector3 center, out Vector3 fwd, out Vector3 right);
            Vector3 boardOrigin = center + right * LateralOffset;

            bool hasWater = zoneIsWater && (waterSampler == null || waterSampler.HasWaterAt(TrackDistance, LateralOffset, halfWidth));
            IsWetSurface = zoneIsWater || activeZone.zoneType == TrackZoneType.WildGarden;

            float hFL = SampleSurfacePoint(boardOrigin + fwd * boardHalfLength - right * boardHalfWidth, zoneIsWater);
            float hFR = SampleSurfacePoint(boardOrigin + fwd * boardHalfLength + right * boardHalfWidth, zoneIsWater);
            float hBL = SampleSurfacePoint(boardOrigin - fwd * boardHalfLength - right * boardHalfWidth, zoneIsWater);
            float hBR = SampleSurfacePoint(boardOrigin - fwd * boardHalfLength + right * boardHalfWidth, zoneIsWater);

            float avgSurfaceHeight = (hFL + hFR + hBL + hBR) * 0.25f;
            float frontAvg = (hFL + hFR) * 0.5f;
            float backAvg = (hBL + hBR) * 0.5f;
            float leftAvg = (hFL + hBL) * 0.5f;
            float rightAvg = (hFR + hBR) * 0.5f;

            float surfacePitch = -Mathf.Atan2(frontAvg - backAvg, boardHalfLength * 2f) * Mathf.Rad2Deg;
            float surfaceRoll = Mathf.Atan2(leftAvg - rightAvg, boardHalfWidth * 2f) * Mathf.Rad2Deg;

            // 6. Coyote time & buffered jump execution
            bool canJumpFromSurface = CurrentState == BoardState.Land || CurrentState == BoardState.WaterPlane || CurrentState == BoardState.Sinking;
            if (canJumpFromSurface) _coyoteTimer = coyoteTimeWindow;
            else _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                VerticalVelocity = jumpVelocity;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                _sinkDepth = 0f;
                CurrentState = BoardState.Airborne;
                OnJumped?.Invoke();
            }

            // 7. State machine: Glide / Airborne / Land / WaterPlane / Sinking
            if (GlideRemaining > 0f)
            {
                GlideRemaining = Mathf.Max(0f, GlideRemaining - dt);
                CurrentState = BoardState.Glide;
                VerticalVelocity -= gravity * glideGravityScale * dt;
                VerticalVelocity = Mathf.Max(VerticalVelocity, -2.5f);
                VerticalPosition += VerticalVelocity * dt;

                // Gentle airborne tilt while gliding
                CurrentPitchDeg = Mathf.Lerp(CurrentPitchDeg, -VerticalVelocity * 1.4f, 6f * dt);
                CurrentRollDeg = Mathf.Lerp(CurrentRollDeg, -steer * 22f, 6f * dt);

                if (VerticalPosition <= avgSurfaceHeight + targetRideHeight)
                {
                    GlideRemaining = 0f;
                    HandleTouchdown(avgSurfaceHeight, zoneIsWater, hasWater);
                }
            }
            else if (CurrentState == BoardState.Airborne || VerticalPosition > avgSurfaceHeight + targetRideHeight + 0.25f)
            {
                _wasAirborne = true;
                CurrentState = BoardState.Airborne;
                VerticalVelocity -= gravity * dt;
                VerticalPosition += VerticalVelocity * dt;

                // Mild, limited landing assist gently nudges board back toward level
                CurrentPitchDeg = Mathf.MoveTowards(CurrentPitchDeg, surfacePitch, landingAssistRate * dt * 10f);
                CurrentRollDeg = Mathf.Lerp(CurrentRollDeg, -steer * 14f, 4f * dt);

                if (VerticalPosition <= avgSurfaceHeight + targetRideHeight)
                {
                    HandleTouchdown(avgSurfaceHeight, zoneIsWater, hasWater);
                }
            }
            else
            {
                // Surface contact: check if rider missed water in a pond-gap zone
                if (zoneIsWater && !hasWater)
                {
                    OnMissedWater?.Invoke();
                    return;
                }

                if (zoneIsWater)
                {
                    _lastSafePondDistance = TrackDistance;
                    _lastSafePondLateral = LateralOffset;

                    // Planing vs Sinking check
                    if (ForwardSpeed >= minPlaningSpeed)
                    {
                        CurrentState = BoardState.WaterPlane;
                        _sinkDepth = Mathf.MoveTowards(_sinkDepth, 0f, 0.8f * dt);
                    }
                    else
                    {
                        CurrentState = BoardState.Sinking;
                        _sinkDepth = Mathf.Min(maxSinkDepth, _sinkDepth + sinkRate * dt);
                        if (_sinkDepth >= maxSinkDepth)
                        {
                            OnMissedWater?.Invoke();
                            return;
                        }
                    }
                }
                else
                {
                    CurrentState = BoardState.Land;
                    _sinkDepth = 0f;
                }

                // Spring-damper ride height above 4-point average
                float desiredY = avgSurfaceHeight + targetRideHeight - _sinkDepth;
                float displacement = desiredY - VerticalPosition;
                float springForce = displacement * springStiffness - VerticalVelocity * springDamper;
                VerticalVelocity += springForce * dt;
                VerticalPosition += VerticalVelocity * dt;

                // Derive pitch and roll from 4-point samples + subtle carve lean
                CurrentPitchDeg = Mathf.Lerp(CurrentPitchDeg, surfacePitch, 14f * dt);
                CurrentRollDeg = Mathf.Lerp(CurrentRollDeg, surfaceRoll - steer * 10f, 12f * dt);
            }

            WobbleIntensity = Mathf.MoveTowards(WobbleIntensity, 0f, 1.4f * dt);
            UpdateTransformOnSpline();
        }

        private float SampleSurfacePoint(Vector3 worldPos, bool isWater)
        {
            if (isWater && waterSampler != null)
            {
                return waterSampler.SampleHeight(worldPos);
            }
            return worldPos.y;
        }

        private void HandleTouchdown(float surfaceHeight, bool isWater, bool hasWater)
        {
            if (isWater && !hasWater)
            {
                OnMissedWater?.Invoke();
                return;
            }

            float impactSpeed = Mathf.Abs(VerticalVelocity);
            VerticalPosition = surfaceHeight + targetRideHeight;
            VerticalVelocity = 0f;

            bool isLevel = Mathf.Abs(CurrentPitchDeg) <= levelLandingAngleThreshold &&
                           Mathf.Abs(CurrentRollDeg) <= levelLandingAngleThreshold;

            if (!isLevel)
            {
                // Tilted landing loses speed and induces wobble
                ForwardSpeed = Mathf.Max(minPlaningSpeed * 0.85f, ForwardSpeed * 0.78f);
                WobbleIntensity = 1f;
            }

            CurrentState = isWater ? BoardState.WaterPlane : BoardState.Land;
            if (_wasAirborne)
            {
                _wasAirborne = false;
                OnLanded?.Invoke(impactSpeed, isLevel);
            }
        }

        private void UpdateTransformOnSpline()
        {
            trackSpline.Evaluate(TrackDistance, out Vector3 center, out Vector3 fwd, out Vector3 right);
            Vector3 pos = center + right * LateralOffset;
            pos.y = VerticalPosition;

            float wobbleRoll = Mathf.Sin(Time.time * 24f) * WobbleIntensity * 12f;
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion tiltRot = Quaternion.Euler(CurrentPitchDeg, 0f, CurrentRollDeg + wobbleRoll);

            transform.SetPositionAndRotation(pos, baseRot * tiltRot);
        }
    }
}
