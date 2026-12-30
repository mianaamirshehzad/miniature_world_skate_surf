using UnityEngine;
using TinySurf.Physics;

namespace TinySurf.Character
{
    /// <summary>
    /// Animates skateboard wheels with speed, updates wood wetness darkening
    /// when riding on water/wet surfaces, and toggles the hang-glider wing.
    /// </summary>
    public class SkateboardVisuals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private Renderer deckRenderer;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private GameObject hangGliderWing;

        [Header("Tuning")]
        [SerializeField] private float wheelRadius = 0.06f;
        [SerializeField] private float wetUpSpeed = 3.5f;
        [SerializeField] private float dryDownSpeed = 0.35f;

        private static readonly int WetnessId = Shader.PropertyToID("_Wetness");
        private MaterialPropertyBlock _mpb;
        private float _wetness;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (boardPhysics == null) return;

            // 1. Spin wheels proportionally to forward speed when on land or planing
            float spinDegPerSec = (boardPhysics.ForwardSpeed / Mathf.Max(0.01f, 2f * Mathf.PI * wheelRadius)) * 360f;
            if (wheels != null)
            {
                float deltaAngle = spinDegPerSec * Time.deltaTime;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null)
                        wheels[i].Rotate(Vector3.right, deltaAngle, Space.Self);
                }
            }

            // 2. Darken wood deck when wet, dry slowly on dry land/air
            bool gettingWet = boardPhysics.IsWetSurface && boardPhysics.CurrentState != BoardState.Airborne && boardPhysics.CurrentState != BoardState.Glide;
            _wetness = Mathf.MoveTowards(_wetness, gettingWet ? 1f : 0f, (gettingWet ? wetUpSpeed : dryDownSpeed) * Time.deltaTime);

            if (deckRenderer != null)
            {
                deckRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(WetnessId, _wetness);
                deckRenderer.SetPropertyBlock(_mpb);
            }

            // 3. Toggle hang-glider wing during Glide state
            if (hangGliderWing != null)
            {
                bool shouldShow = boardPhysics.CurrentState == BoardState.Glide;
                if (hangGliderWing.activeSelf != shouldShow)
                    hangGliderWing.SetActive(shouldShow);
            }
        }
    }
}
