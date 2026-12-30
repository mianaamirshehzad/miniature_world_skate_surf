using UnityEngine;

namespace TinySurf.Input
{
    /// <summary>
    /// Unified input handler supporting Keyboard (A/D, Arrow keys, Space)
    /// and Mobile Touch buttons (Left, Right, Jump) with zero allocations.
    /// </summary>
    public class SurfInputHandler : MonoBehaviour
    {
        public float SteerAxis { get; private set; }
        public bool JumpPressedThisFrame { get; private set; }
        public bool JumpHeld { get; private set; }

        private bool _touchLeftHeld;
        private bool _touchRightHeld;
        private bool _touchJumpQueued;
        private bool _touchJumpHeld;

        private void Update()
        {
            float kbSteer = 0f;
            if (UnityEngine.Input.GetKey(KeyCode.A) || UnityEngine.Input.GetKey(KeyCode.LeftArrow)) kbSteer -= 1f;
            if (UnityEngine.Input.GetKey(KeyCode.D) || UnityEngine.Input.GetKey(KeyCode.RightArrow)) kbSteer += 1f;

            float touchSteer = (_touchRightHeld ? 1f : 0f) - (_touchLeftHeld ? 1f : 0f);
            SteerAxis = Mathf.Clamp(kbSteer + touchSteer, -1f, 1f);

            bool kbJumpDown = UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.W);
            bool kbJumpHold = UnityEngine.Input.GetKey(KeyCode.Space) || UnityEngine.Input.GetKey(KeyCode.UpArrow) || UnityEngine.Input.GetKey(KeyCode.W);

            JumpPressedThisFrame = kbJumpDown || _touchJumpQueued;
            JumpHeld = kbJumpHold || _touchJumpHeld;
            _touchJumpQueued = false;
        }

        // Bind these methods to EventTrigger / UI Button PointerDown & PointerUp in Canvas
        public void SetTouchLeft(bool held) => _touchLeftHeld = held;
        public void SetTouchRight(bool held) => _touchRightHeld = held;

        public void SetTouchJump(bool held)
        {
            if (held && !_touchJumpHeld) _touchJumpQueued = true;
            _touchJumpHeld = held;
        }
    }
}
