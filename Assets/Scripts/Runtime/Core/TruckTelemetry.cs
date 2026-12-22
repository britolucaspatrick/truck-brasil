using UnityEngine;

namespace TruckBrasil.Core
{
    public enum CameraMode
    {
        Cab,
        Chase,
        Orbit
    }

    public static class CameraModeExtensions
    {
        public static string GetLabel(this CameraMode mode) => mode switch
        {
            CameraMode.Cab => "Cabine",
            CameraMode.Chase => "Perseguição",
            CameraMode.Orbit => "Externa",
            _ => "Cabine"
        };

        public static CameraMode Next(this CameraMode mode) => mode switch
        {
            CameraMode.Cab => CameraMode.Chase,
            CameraMode.Chase => CameraMode.Orbit,
            CameraMode.Orbit => CameraMode.Cab,
            _ => CameraMode.Cab
        };
    }

    public enum TimeOfDayMode
    {
        Day,
        Sunset,
        Night
    }

    public static class TimeOfDayExtensions
    {
        public static string GetLabel(this TimeOfDayMode mode) => mode switch
        {
            TimeOfDayMode.Day => "Dia",
            TimeOfDayMode.Sunset => "Tarde",
            TimeOfDayMode.Night => "Noite",
            _ => "Dia"
        };

        public static TimeOfDayMode Next(this TimeOfDayMode mode) => mode switch
        {
            TimeOfDayMode.Day => TimeOfDayMode.Sunset,
            TimeOfDayMode.Sunset => TimeOfDayMode.Night,
            TimeOfDayMode.Night => TimeOfDayMode.Day,
            _ => TimeOfDayMode.Day
        };
    }

    public struct TruckTelemetry
    {
        public const float MaxDisplayRpm = 2200f;
        public const float MovingSpeedThresholdKmh = 1.0f;

        public float SpeedKmh;
        public float Rpm;
        public int Gear;
        public float Throttle;
        public float Brake;
        public float Steering;
        public bool EngineRunning;
        public float FuelPercent;
        public float AirPressureBar;

        public int DisplaySpeedKmh => Mathf.Abs(Mathf.RoundToInt(SpeedKmh));
        public float RpmNormalized => Mathf.Clamp01(Rpm / MaxDisplayRpm);
        public bool IsMoving => Mathf.Abs(SpeedKmh) >= MovingSpeedThresholdKmh;

        public string GearLabel => Gear switch
        {
            < 0 => "R",
            0 => "N",
            _ => Gear.ToString()
        };
    }
}
