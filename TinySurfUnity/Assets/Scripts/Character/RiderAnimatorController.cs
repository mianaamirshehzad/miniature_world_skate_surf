using UnityEngine;
using TinySurf.Input;
using TinySurf.Physics;

namespace TinySurf.Character
{
    /// <summary>
    /// Drives a Mixamo-compatible Humanoid Animator across all required states
    /// (idle balance, carve left/right, crouch, jump, airborne, land, glide, wobble, fall),
    /// applies Foot IK to lock both feet onto the skateboard deck, and leans the torso into turns.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class RiderAnimatorController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private SurfInputHandler inputHandler;
        [SerializeField] private Transform leftFootTarget;
        [SerializeField] private Transform rightFootTarget;
        [SerializeField] private Transform spineLeanBone;

        [Header("IK & Lean Tuning")]
        [SerializeField] private float footIkWeight = 1f;
        [SerializeField] private float maxTorsoLeanDeg = 22f;
        [SerializeField] private float leanSmooth = 10f;

        private Animator _animator;
        private float _currentLean;
        private float _landTriggerTimer;

        // Animator parameter hashes
        private static readonly int HashSteer = Animator.StringToHash("Steer");
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashGliding = Animator.StringToHash("IsGliding");
        private static readonly int HashSinking = Animator.StringToHash("IsSinking");
        private static readonly int HashCrouch = Animator.StringToHash("IsCrouching");
        private static readonly int HashWobble = Animator.StringToHash("Wobble");
        private static readonly int HashJump = Animator.StringToHash("Jump");
        private static readonly int HashLand = Animator.StringToHash("Land");
        private static readonly int HashFall = Animator.StringToHash("Fall");

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            if (boardPhysics != null)
            {
                boardPhysics.OnJumped += HandleJumped;
                boardPhysics.OnLanded += HandleLanded;
                boardPhysics.OnMissedWater += HandleMissedWater;
            }
        }

        private void OnDisable()
        {
            if (boardPhysics != null)
            {
                boardPhysics.OnJumped -= HandleJumped;
                boardPhysics.OnLanded -= HandleLanded;
                boardPhysics.OnMissedWater -= HandleMissedWater;
            }
        }

        private void HandleJumped() => _animator.SetTrigger(HashJump);
        private void HandleLanded(float impactSpeed, bool isLevel)
        {
            _animator.SetTrigger(HashLand);
            _landTriggerTimer = 0.2f;
        }
        private void HandleMissedWater() => _animator.SetTrigger(HashFall);

        private void Update()
        {
            if (boardPhysics == null) return;

            float steer = inputHandler != null ? inputHandler.SteerAxis : 0f;
            bool grounded = boardPhysics.CurrentState == BoardState.Land ||
                            boardPhysics.CurrentState == BoardState.WaterPlane ||
                            boardPhysics.CurrentState == BoardState.Sinking;

            _animator.SetFloat(HashSteer, steer, 0.08f, Time.deltaTime);
            _animator.SetFloat(HashSpeed, boardPhysics.ForwardSpeed);
            _animator.SetBool(HashGrounded, grounded);
            _animator.SetBool(HashGliding, boardPhysics.CurrentState == BoardState.Glide);
            _animator.SetBool(HashSinking, boardPhysics.CurrentState == BoardState.Sinking);
            _animator.SetBool(HashCrouch, _landTriggerTimer > 0f || (inputHandler != null && inputHandler.JumpHeld && grounded));
            _animator.SetFloat(HashWobble, boardPhysics.WobbleIntensity);

            _landTriggerTimer = Mathf.Max(0f, _landTriggerTimer - Time.deltaTime);

            // Body lean into turns
            float targetLean = steer * maxTorsoLeanDeg;
            _currentLean = Mathf.Lerp(_currentLean, targetLean, leanSmooth * Time.deltaTime);
            if (spineLeanBone != null)
            {
                spineLeanBone.localRotation *= Quaternion.Euler(0f, 0f, -_currentLean * 0.35f);
            }
        }

        /// <summary>
        /// Locks both feet to the board deck targets using Unity Humanoid IK (requires IK Pass enabled on Animator layer).
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null) return;

            bool lockFeet = boardPhysics == null || boardPhysics.CurrentState != BoardState.Glide;
            float weight = lockFeet ? footIkWeight : 0.25f;

            if (leftFootTarget != null)
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, weight);
                _animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, weight);
                _animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFootTarget.position);
                _animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftFootTarget.rotation);
            }

            if (rightFootTarget != null)
            {
                _animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, weight);
                _animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, weight);
                _animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFootTarget.position);
                _animator.SetIKRotation(AvatarIKGoal.RightFoot, rightFootTarget.rotation);
            }
        }
    }
}
