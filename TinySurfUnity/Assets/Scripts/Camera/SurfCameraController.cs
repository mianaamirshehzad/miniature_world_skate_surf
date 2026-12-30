using UnityEngine;
using TinySurf.Physics;

namespace TinySurf.CameraSystem
{
    public enum CameraViewMode
    {
        Chase = 0,
        EyeLevel = 1,
        TopDown = 2
    }

    /// <summary>
    /// Smoothly follows the board across Chase, Eye-Level, and Top-Down views,
    /// scaling FOV with forward speed and adding subtle macro camera shake on landing.
    /// </summary>
    public class SurfCameraController : MonoBehaviour
    {
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private Camera targetCamera;

        [Header("Follow Offsets")]
        [SerializeField] private Vector3 chaseOffset = new Vector3(0f, 2.6f, -5.2f);
        [SerializeField] private Vector3 eyeLevelOffset = new Vector3(0f, 1.48f, 0.25f);
        [SerializeField] private Vector3 topDownOffset = new Vector3(0f, 15.5f, -3.5f);

        [Header("Dynamic FOV & Shake")]
        [SerializeField] private float baseFov = 58f;
        [SerializeField] private float maxSpeedFovBoost = 11f;
        [SerializeField] private float followSmooth = 10f;
        [SerializeField] private float shakeDecay = 3.5f;

        public CameraViewMode CurrentMode { get; private set; } = CameraViewMode.Chase;

        private float _shakeAmplitude;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            if (boardPhysics != null)
                boardPhysics.OnLanded += HandleBoardLanded;
        }

        private void OnDisable()
        {
            if (boardPhysics != null)
                boardPhysics.OnLanded -= HandleBoardLanded;
        }

        public void CycleViewMode()
        {
            CurrentMode = (CameraViewMode)(((int)CurrentMode + 1) % 3);
        }

        private void HandleBoardLanded(float impactSpeed, bool isLevel)
        {
            _shakeAmplitude = Mathf.Clamp(impactSpeed * (isLevel ? 0.015f : 0.03f), 0.03f, 0.25f);
        }

        private void LateUpdate()
        {
            if (boardPhysics == null || targetCamera == null) return;

            Transform target = boardPhysics.transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Quaternion yawRot = Quaternion.LookRotation(flatForward, Vector3.up);

            Vector3 desiredPos;
            Vector3 lookTarget;

            switch (CurrentMode)
            {
                case CameraViewMode.EyeLevel:
                    desiredPos = target.position + yawRot * eyeLevelOffset;
                    lookTarget = target.position + flatForward * 14f + Vector3.up * 1.1f;
                    break;
                case CameraViewMode.TopDown:
                    desiredPos = target.position + yawRot * topDownOffset;
                    lookTarget = target.position + flatForward * 5f;
                    break;
                default: // Chase
                    desiredPos = target.position + yawRot * chaseOffset;
                    lookTarget = target.position + flatForward * 8f + Vector3.up * 0.85f;
                    break;
            }

            if (_shakeAmplitude > 0.001f)
            {
                desiredPos += Random.insideUnitSphere * _shakeAmplitude;
                _shakeAmplitude = Mathf.MoveTowards(_shakeAmplitude, 0f, shakeDecay * Time.deltaTime);
            }

            transform.position = Vector3.Lerp(transform.position, desiredPos, followSmooth * Time.deltaTime);
            transform.LookAt(lookTarget, Vector3.up);

            // Slight FOV increase with speed
            float speedNorm = Mathf.Clamp01((boardPhysics.ForwardSpeed - 14f) / 14f);
            float desiredFov = baseFov + speedNorm * maxSpeedFovBoost;
            targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, desiredFov, 5f * Time.deltaTime);
        }
    }
}
