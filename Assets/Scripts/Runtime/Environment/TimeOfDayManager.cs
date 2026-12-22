using UnityEngine;
using TruckBrasil.Core;

namespace TruckBrasil.Environment
{
    public class TimeOfDayManager : MonoBehaviour
    {
        [SerializeField] private Light m_directionalLight;
        [SerializeField] private Material m_skyboxMaterial;

        [Header("Lighting Settings")]
        [SerializeField] private Color m_dayColor = new Color(1f, 0.95f, 0.85f);
        [SerializeField] private Color m_sunsetColor = new Color(1f, 0.6f, 0.3f);
        [SerializeField] private Color m_nightColor = new Color(0.1f, 0.15f, 0.3f);

        private TimeOfDayMode m_currentTimeMode = TimeOfDayMode.Day;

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
            m_currentTimeMode = GamePreferences.TimeOfDay;
            ApplyLighting();
        }

        private void ApplyLighting()
        {
            if (m_directionalLight == null) return;

            switch (m_currentTimeMode)
            {
                case TimeOfDayMode.Day:
                    m_directionalLight.color = m_dayColor;
                    m_directionalLight.intensity = 1.2f;
                    m_directionalLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                    RenderSettings.ambientIntensity = 1.0f;
                    break;
                case TimeOfDayMode.Sunset:
                    m_directionalLight.color = m_sunsetColor;
                    m_directionalLight.intensity = 0.8f;
                    m_directionalLight.transform.rotation = Quaternion.Euler(15f, -40f, 0f);
                    RenderSettings.ambientIntensity = 0.7f;
                    break;
                case TimeOfDayMode.Night:
                    m_directionalLight.color = m_nightColor;
                    m_directionalLight.intensity = 0.2f;
                    m_directionalLight.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);
                    RenderSettings.ambientIntensity = 0.2f;
                    break;
            }
        }
    }
}
