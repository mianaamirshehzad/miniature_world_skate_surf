using UnityEngine;

namespace TinySurf.World
{
    /// <summary>
    /// Analytical water surface sampler shared between CPU physics (4-point board sampling)
    /// and GPU water shader uniforms so wave height/roll match visuals 1:1.
    /// </summary>
    public class WaterSurfaceSampler : MonoBehaviour
    {
        [Header("Wave Parameters (Synced with TinySurf_Water.shader)")]
        [SerializeField] private float baseWaterLevel = 0f;
        [SerializeField] private float waveAmplitude = 0.08f;
        [SerializeField] private float waveFrequency = 1.6f;
        [SerializeField] private float waveSpeed = 2.1f;

        [Header("River Current")]
        [Tooltip("Forward current boost in m/s applied to water flow (never affects lateral steering).")]
        [SerializeField] private float riverCurrentSpeed = 2.2f;

        [Header("Pond Gaps (Optional Dry/Hazard Zones between Ponds)")]
        [SerializeField] private Vector2[] pondGapRanges; // x = startDist, y = endDist where water is absent

        private static readonly int ShaderWaveTimeId = Shader.PropertyToID("_WaveTime");
        private static readonly int ShaderWaveAmpId = Shader.PropertyToID("_WaveAmplitude");
        private static readonly int ShaderWaveFreqId = Shader.PropertyToID("_WaveFrequency");

        public float RiverCurrentSpeed => riverCurrentSpeed;

        private void Update()
        {
            // Push global shader uniforms so GPU ripples match CPU 4-point physics sampling
            Shader.SetGlobalFloat(ShaderWaveTimeId, Time.time * waveSpeed);
            Shader.SetGlobalFloat(ShaderWaveAmpId, waveAmplitude);
            Shader.SetGlobalFloat(ShaderWaveFreqId, waveFrequency);
        }

        /// <summary>
        /// Returns true if rideable water exists at this world position and track distance.
        /// </summary>
        public bool HasWaterAt(float trackDistance, float lateralOffset, float trackHalfWidth)
        {
            if (Mathf.Abs(lateralOffset) > trackHalfWidth + 0.5f) return false;

            if (pondGapRanges != null)
            {
                for (int i = 0; i < pondGapRanges.Length; i++)
                {
                    if (trackDistance >= pondGapRanges[i].x && trackDistance <= pondGapRanges[i].y)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Evaluates deterministic wave height at any world XZ coordinate.
        /// Affects board height and roll only, never steering.
        /// </summary>
        public float SampleHeight(Vector3 worldPos)
        {
            float t = Time.time * waveSpeed;
            float w1 = Mathf.Sin(worldPos.x * waveFrequency * 1.3f + worldPos.z * waveFrequency * 0.8f + t);
            float w2 = Mathf.Sin(worldPos.z * waveFrequency * 2.1f - t * 1.4f) * 0.6f;
            float w3 = Mathf.Cos(worldPos.x * waveFrequency * 3.1f + worldPos.z * waveFrequency * 2.4f + t * 1.8f) * 0.3f;
            return baseWaterLevel + (w1 + w2 + w3) * (waveAmplitude * 0.55f);
        }
    }
}
