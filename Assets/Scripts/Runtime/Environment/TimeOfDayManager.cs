using UnityEngine;
using UnityEngine.Rendering;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Environment
{
    public class TimeOfDayManager : MonoBehaviour
    {
        [SerializeField] private Light m_directionalLight;
        [SerializeField] private Material m_skyboxMaterial;
        [SerializeField] private Material m_daySkyboxMaterial;
        [SerializeField] private Material m_sunsetSkyboxMaterial;
        [SerializeField] private Material m_nightSkyboxMaterial;

        [Header("Lighting Settings")]
        [SerializeField] private Color m_dayColor = new Color(1f, 0.96f, 0.88f);
        [SerializeField] private Color m_sunsetColor = new Color(1f, 0.56f, 0.28f);
        [SerializeField] private Color m_nightColor = new Color(0.28f, 0.38f, 0.65f);

        private TimeOfDayMode m_currentTimeMode = TimeOfDayMode.Day;
        private TruckVehicleController m_truck;

        public TimeOfDayMode CurrentMode => m_currentTimeMode;

        public void SetTimeOfDay(TimeOfDayMode mode)
        {
            m_currentTimeMode = mode;
            GamePreferences.TimeOfDay = mode;
            ApplyLighting();
        }

        public void CycleTimeOfDay()
        {
            m_currentTimeMode = m_currentTimeMode.Next();
            SetTimeOfDay(m_currentTimeMode);
        }

        private void Start()
        {
            if (m_directionalLight == null)
            {
                m_directionalLight = GetComponent<Light>();
            }
            m_truck = FindFirstObjectByType<TruckVehicleController>();
            m_currentTimeMode = GamePreferences.TimeOfDay;
            ApplyLighting();
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.T))
            {
                CycleTimeOfDay();
            }
        }

        private void ApplyLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            Material targetSkybox = m_skyboxMaterial;
            bool headlightsOn = false;

            switch (m_currentTimeMode)
            {
                case TimeOfDayMode.Day:
                    if (m_directionalLight != null)
                    {
                        m_directionalLight.color = m_dayColor;
                        m_directionalLight.intensity = 1.65f;
                        m_directionalLight.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                    }
                    RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.92f);
                    RenderSettings.ambientEquatorColor = new Color(0.45f, 0.52f, 0.58f);
                    RenderSettings.ambientGroundColor = new Color(0.20f, 0.24f, 0.18f);
                    RenderSettings.fogColor = new Color(0.68f, 0.79f, 0.90f);
                    RenderSettings.fogDensity = 0.0028f;
                    if (m_daySkyboxMaterial != null) targetSkybox = m_daySkyboxMaterial;
                    headlightsOn = false;
                    break;

                case TimeOfDayMode.Sunset:
                    if (m_directionalLight != null)
                    {
                        m_directionalLight.color = m_sunsetColor;
                        m_directionalLight.intensity = 1.25f;
                        m_directionalLight.transform.rotation = Quaternion.Euler(14f, -45f, 0f);
                    }
                    RenderSettings.ambientSkyColor = new Color(0.75f, 0.44f, 0.34f);
                    RenderSettings.ambientEquatorColor = new Color(0.62f, 0.38f, 0.28f);
                    RenderSettings.ambientGroundColor = new Color(0.18f, 0.14f, 0.14f);
                    RenderSettings.fogColor = new Color(0.76f, 0.48f, 0.34f);
                    RenderSettings.fogDensity = 0.0036f;
                    if (m_sunsetSkyboxMaterial != null) targetSkybox = m_sunsetSkyboxMaterial;
                    headlightsOn = true;
                    break;

                case TimeOfDayMode.Night:
                    if (m_directionalLight != null)
                    {
                        m_directionalLight.color = m_nightColor;
                        m_directionalLight.intensity = 0.35f;
                        m_directionalLight.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
                    }
                    RenderSettings.ambientSkyColor = new Color(0.08f, 0.11f, 0.22f);
                    RenderSettings.ambientEquatorColor = new Color(0.06f, 0.08f, 0.14f);
                    RenderSettings.ambientGroundColor = new Color(0.03f, 0.04f, 0.05f);
                    RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.13f);
                    RenderSettings.fogDensity = 0.0055f;
                    if (m_nightSkyboxMaterial != null) targetSkybox = m_nightSkyboxMaterial;
                    headlightsOn = true;
                    break;
            }

            if (targetSkybox != null)
            {
                RenderSettings.skybox = targetSkybox;
                DynamicGI.UpdateEnvironment();
            }

            if (m_truck == null)
            {
                m_truck = FindFirstObjectByType<TruckVehicleController>();
            }
            if (m_truck != null)
            {
                m_truck.SetHeadlightsEnabled(headlightsOn);
            }
        }
    }
}
