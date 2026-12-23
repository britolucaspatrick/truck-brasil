using System;
using TruckBrasil.Input;
using UnityEngine;

namespace TruckBrasil.Core
{
    public static class GamePreferences
    {
        private const string KeyCameraMode = "tb_camera_mode";
        private const string KeySteeringMode = "tb_steering_mode";
        private const string KeyTimeOfDay = "tb_time_of_day";
        private const string KeyAudioEnabled = "tb_audio_enabled";

        public static CameraMode CameraMode
        {
            get => Enum.TryParse(PlayerPrefs.GetString(KeyCameraMode, nameof(CameraMode.Chase)), out CameraMode mode)
                ? mode
                : CameraMode.Chase;
            set
            {
                PlayerPrefs.SetString(KeyCameraMode, value.ToString());
                PlayerPrefs.Save();
            }
        }

        public static SteeringControlMode SteeringMode
        {
            get => Enum.TryParse(PlayerPrefs.GetString(KeySteeringMode, nameof(SteeringControlMode.Buttons)), out SteeringControlMode mode)
                ? mode
                : SteeringControlMode.Buttons;
            set
            {
                PlayerPrefs.SetString(KeySteeringMode, value.ToString());
                PlayerPrefs.Save();
            }
        }

        public static TimeOfDayMode TimeOfDay
        {
            get => Enum.TryParse(PlayerPrefs.GetString(KeyTimeOfDay, nameof(TimeOfDayMode.Day)), out TimeOfDayMode mode)
                ? mode
                : TimeOfDayMode.Day;
            set
            {
                PlayerPrefs.SetString(KeyTimeOfDay, value.ToString());
                PlayerPrefs.Save();
            }
        }

        public static bool AudioEnabled
        {
            get => PlayerPrefs.GetInt(KeyAudioEnabled, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(KeyAudioEnabled, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
