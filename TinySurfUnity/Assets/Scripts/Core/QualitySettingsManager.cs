using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TinySurf.Environment;

namespace TinySurf.Core
{
    public enum TinySurfQualityTier
    {
        Low = 0,    // Mid/low-range mobile & constrained WebGL
        Medium = 1, // Default 60 fps mobile/WebGL
        High = 2    // Desktop WebGL & flagship phones
    }

    /// <summary>
    /// Enforces 60 fps target across mid-range phones and desktop browsers by scaling
    /// grass density, water shader LOD, and URP post-processing (Bloom / Depth of Field).
    /// </summary>
    public class QualitySettingsManager : MonoBehaviour
    {
        [SerializeField] private EnvironmentScatterer scatterer;
        [SerializeField] private Material waterMaterial;
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private TinySurfQualityTier defaultTier = TinySurfQualityTier.Medium;

        private DepthOfField _dof;
        private Bloom _bloom;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
                postProcessVolume.profile.TryGet(out _dof);
                postProcessVolume.profile.TryGet(out _bloom);
            }
            ApplyQualityTier(defaultTier);
        }

        public void ApplyQualityTier(TinySurfQualityTier tier)
        {
            switch (tier)
            {
                case TinySurfQualityTier.Low:
                    QualitySettings.SetQualityLevel(0, true);
                    if (scatterer != null) scatterer.SetDensityMultiplier(0.35f);
                    if (waterMaterial != null) waterMaterial.SetFloat("_NormalStrength", 0.2f);
                    if (_dof != null) _dof.active = false;
                    if (_bloom != null) _bloom.active = false;
                    break;

                case TinySurfQualityTier.Medium:
                    QualitySettings.SetQualityLevel(1, true);
                    if (scatterer != null) scatterer.SetDensityMultiplier(0.7f);
                    if (waterMaterial != null) waterMaterial.SetFloat("_NormalStrength", 0.38f);
                    if (_dof != null) _dof.active = true;
                    if (_bloom != null) _bloom.active = true;
                    break;

                case TinySurfQualityTier.High:
                    QualitySettings.SetQualityLevel(2, true);
                    if (scatterer != null) scatterer.SetDensityMultiplier(1.0f);
                    if (waterMaterial != null) waterMaterial.SetFloat("_NormalStrength", 0.5f);
                    if (_dof != null) _dof.active = true;
                    if (_bloom != null) _bloom.active = true;
                    break;
            }
        }
    }
}
