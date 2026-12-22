using UnityEngine;
using TruckBrasil.Vehicle;
using TruckBrasil.Core;

namespace TruckBrasil.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class TruckAudioManager : MonoBehaviour
    {
        [SerializeField] private TruckVehicleController m_truckController;
        private AudioSource m_audioSource;

        private void Awake()
        {
            m_audioSource = GetComponent<AudioSource>();
            m_audioSource.loop = true;
            m_audioSource.playOnAwake = false;
        }

        private void Update()
        {
            if (m_truckController == null || !GamePreferences.AudioEnabled)
            {
                if (m_audioSource.isPlaying) m_audioSource.Stop();
                return;
            }

            TruckTelemetry tel = m_truckController.Telemetry;

            if (tel.EngineRunning)
            {
                if (!m_audioSource.isPlaying) m_audioSource.Play();

                // Modulate pitch and volume based on normalized RPM
                m_audioSource.pitch = Mathf.Lerp(0.8f, 2.0f, tel.RpmNormalized);
                m_audioSource.volume = Mathf.Lerp(0.3f, 1.0f, tel.Throttle);
            }
            else
            {
                if (m_audioSource.isPlaying) m_audioSource.Stop();
            }
        }
    }
}
