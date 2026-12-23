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
            m_audioSource.spatialBlend = 0f;

            if (m_truckController == null)
            {
                m_truckController = GetComponent<TruckVehicleController>();
            }

            if (m_audioSource.clip == null)
            {
                m_audioSource.clip = CreateProceduralDieselClip();
            }
        }

        private static AudioClip CreateProceduralDieselClip()
        {
            const int sampleRate = 22050;
            const int lengthSamples = sampleRate * 2;
            float[] data = new float[lengthSamples];

            for (int i = 0; i < lengthSamples; i++)
            {
                float t = (float)i / sampleRate;
                // Warm 6-cylinder diesel fundamental + harmonics
                float fundamental = Mathf.Sin(2f * Mathf.PI * 42f * t) * 0.45f;
                float harmonic2 = Mathf.Sin(2f * Mathf.PI * 84f * t) * 0.28f;
                float harmonic3 = Mathf.Sin(2f * Mathf.PI * 126f * t) * 0.14f;
                float chug = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                data[i] = Mathf.Clamp((fundamental + harmonic2 + harmonic3) * chug * 0.35f, -0.8f, 0.8f);
            }

            AudioClip clip = AudioClip.Create("ProceduralDieselLoop", lengthSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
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

                m_audioSource.pitch = Mathf.Lerp(0.75f, 1.95f, tel.RpmNormalized);
                m_audioSource.volume = Mathf.Lerp(0.18f, 0.55f, Mathf.Clamp01(tel.Throttle * 0.7f + tel.RpmNormalized * 0.3f));
            }
            else
            {
                if (m_audioSource.isPlaying) m_audioSource.Stop();
            }
        }
    }
}
