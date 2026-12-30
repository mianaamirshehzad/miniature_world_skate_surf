using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TinySurf.Physics;
using TinySurf.World;

namespace TinySurf.Environment
{
    [System.Serializable]
    public struct ZoneAtmosphere
    {
        public TrackZoneType zoneType;
        public Color sunColor;
        public float sunIntensity;
        public Color fogColor;
        public float fogDensity;
        public float postExposure;
        public float bloomIntensity;
        public float dofFocusDistance;
        public float dofAperture;
    }

    /// <summary>
    /// Smoothly interpolates overcast lighting, fog, bloom, shallow macro Depth of Field,
    /// and tunnel exposure across spline zones without any hard cuts.
    /// </summary>
    public class ZoneLightingController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TrackSpline trackSpline;
        [SerializeField] private SurfBoardPhysics boardPhysics;
        [SerializeField] private Light directionalSun;
        [SerializeField] private Volume postProcessVolume;

        [Header("Zone Atmospheres")]
        [SerializeField] private ZoneAtmosphere[] atmospheres = new ZoneAtmosphere[]
        {
            new ZoneAtmosphere { zoneType = TrackZoneType.ManicuredGrass, sunColor = new Color(0.98f, 0.97f, 0.94f), sunIntensity = 1.15f, fogColor = new Color(0.81f, 0.88f, 0.84f), fogDensity = 0.012f, postExposure = 0.15f, bloomIntensity = 0.35f, dofFocusDistance = 6.5f, dofAperture = 2.8f },
            new ZoneAtmosphere { zoneType = TrackZoneType.WildGarden,     sunColor = new Color(1.00f, 0.95f, 0.88f), sunIntensity = 1.25f, fogColor = new Color(0.80f, 0.89f, 0.85f), fogDensity = 0.014f, postExposure = 0.20f, bloomIntensity = 0.45f, dofFocusDistance = 5.8f, dofAperture = 2.4f },
            new ZoneAtmosphere { zoneType = TrackZoneType.BrickTunnel,    sunColor = new Color(0.82f, 0.85f, 0.90f), sunIntensity = 0.35f, fogColor = new Color(0.18f, 0.20f, 0.19f), fogDensity = 0.032f, postExposure = -0.55f, bloomIntensity = 0.65f, dofFocusDistance = 5.2f, dofAperture = 2.0f },
            new ZoneAtmosphere { zoneType = TrackZoneType.PondsAndRiver,  sunColor = new Color(1.00f, 0.93f, 0.80f), sunIntensity = 1.35f, fogColor = new Color(0.76f, 0.86f, 0.82f), fogDensity = 0.011f, postExposure = 0.25f, bloomIntensity = 0.50f, dofFocusDistance = 6.8f, dofAperture = 2.6f }
        };

        private ColorAdjustments _colorAdjustments;
        private Bloom _bloom;
        private DepthOfField _dof;

        private void Awake()
        {
            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
                postProcessVolume.profile.TryGet(out _colorAdjustments);
                postProcessVolume.profile.TryGet(out _bloom);
                postProcessVolume.profile.TryGet(out _dof);
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        private void Update()
        {
            if (trackSpline == null || boardPhysics == null) return;

            trackSpline.GetZoneAtDistance(boardPhysics.TrackDistance, out var active, out var next, out float blend);
            ZoneAtmosphere a = GetAtmosphere(active.zoneType);
            ZoneAtmosphere b = GetAtmosphere(next.zoneType);

            if (directionalSun != null)
            {
                directionalSun.color = Color.Lerp(a.sunColor, b.sunColor, blend);
                directionalSun.intensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, blend);
            }

            RenderSettings.fogColor = Color.Lerp(a.fogColor, b.fogColor, blend);
            RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, blend);

            if (_colorAdjustments != null)
                _colorAdjustments.postExposure.value = Mathf.Lerp(a.postExposure, b.postExposure, blend);

            if (_bloom != null)
                _bloom.intensity.value = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, blend);

            if (_dof != null)
            {
                _dof.focusDistance.value = Mathf.Lerp(a.dofFocusDistance, b.dofFocusDistance, blend);
                _dof.aperture.value = Mathf.Lerp(a.dofAperture, b.dofAperture, blend);
            }
        }

        private ZoneAtmosphere GetAtmosphere(TrackZoneType type)
        {
            for (int i = 0; i < atmospheres.Length; i++)
            {
                if (atmospheres[i].zoneType == type) return atmospheres[i];
            }
            return atmospheres[0];
        }
    }
}
