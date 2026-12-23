using System;
using UnityEngine;
using TruckBrasil.Core;
using TruckBrasil.Vehicle;

namespace TruckBrasil.Environment
{
    /// <summary>
    /// Sistema de Fretes, Pedágio TAG e Abastecimento em Postos ao longo dos 4.650 km da BR-101.
    /// </summary>
    public class BR101FreightManager : MonoBehaviour
    {
        private static readonly string[] CargoNames =
        {
            "CARGA DE CAFE", "PECAS AUTOMOTIVAS", "ELETRONICOS", "FRUTAS DO NORDESTE",
            "MADEIRA CERTIFICADA", "ALIMENTOS REFRIGERADOS", "MATERIAIS DE CONSTRUCAO"
        };

        private BR101ChunkStreamer m_streamer;
        private TruckVehicleController m_truck;

        public int BalanceReais { get; private set; } = 2500;
        public string ActiveCargoName { get; private set; } = "CARGA DE CAFE";
        public string DestinationCity { get; private set; } = "Natal (RN)";
        public double DestinationRealKm { get; private set; } = 85.0;
        public int CurrentRewardReais { get; private set; } = 1200;
        public string LastNotification { get; private set; } = string.Empty;
        private float m_notificationTimer;
        private int m_cargoCounter;

        public string ActiveBannerText
        {
            get
            {
                if (m_notificationTimer > 0f && !string.IsNullOrEmpty(LastNotification))
                {
                    return LastNotification;
                }
                double remKm = m_streamer != null ? Math.Max(0.0, DestinationRealKm - m_streamer.CurrentRealKm) : 0.0;
                return $"R$ {BalanceReais:N0}  |  {ActiveCargoName} -> {DestinationCity} ({remKm:0} KM)";
            }
        }

        private void Start()
        {
            m_streamer = FindFirstObjectByType<BR101ChunkStreamer>();
            m_truck = FindFirstObjectByType<TruckVehicleController>();

            if (m_streamer != null)
            {
                m_streamer.OnTollPassed += HandleTollPassed;
                m_streamer.OnFuelStationEntered += HandleFuelStation;
            }

            AssignNextContract();
        }

        private void OnDestroy()
        {
            if (m_streamer != null)
            {
                m_streamer.OnTollPassed -= HandleTollPassed;
                m_streamer.OnFuelStationEntered -= HandleFuelStation;
            }
        }

        private void Update()
        {
            if (m_notificationTimer > 0f)
            {
                m_notificationTimer -= Time.deltaTime;
            }

            if (m_streamer != null && m_streamer.CurrentRealKm >= DestinationRealKm - 5.0)
            {
                BalanceReais += CurrentRewardReais;
                ShowNotification($"ENTREGA CONCLUIDA EM {DestinationCity.ToUpperInvariant()}! +R$ {CurrentRewardReais:N0}");
                AssignNextContract();
            }
        }

        public void AssignNextContract()
        {
            double curKm = m_streamer != null ? m_streamer.CurrentRealKm : 0.0;
            var cities = BR101Data.IsLoaded ? BR101Data.Dataset.cities : null;

            ActiveCargoName = CargoNames[m_cargoCounter % CargoNames.Length];
            m_cargoCounter++;

            if (cities != null && cities.Length > 0)
            {
                for (int i = 0; i < cities.Length; i++)
                {
                    if (cities[i].realKm > curKm + 45.0)
                    {
                        DestinationCity = $"{cities[i].name} ({cities[i].state})";
                        DestinationRealKm = cities[i].realKm;
                        double distKm = DestinationRealKm - curKm;
                        CurrentRewardReais = Mathf.RoundToInt((float)(600.0 + distKm * 6.5));
                        return;
                    }
                }
            }

            DestinationCity = "Sao Jose do Norte (RS)";
            DestinationRealKm = BR101Data.TotalRealKm;
            CurrentRewardReais = 3500;
        }

        private void HandleTollPassed(int chunk)
        {
            const int tollFee = 18;
            BalanceReais = Mathf.Max(0, BalanceReais - tollFee);
            ShowNotification($"PEDAGIO TAG ELETRONICA: -R$ {tollFee}  |  SALDO: R$ {BalanceReais:N0}");
        }

        private void HandleFuelStation()
        {
            if (m_truck == null) m_truck = FindFirstObjectByType<TruckVehicleController>();
            if (m_truck != null)
            {
                m_truck.RefuelFull();
                ShowNotification("POSTO BR-101: DIESEL ABASTECIDO 100%!");
            }
        }

        private void ShowNotification(string msg)
        {
            LastNotification = msg;
            m_notificationTimer = 4.5f;
        }
    }
}
