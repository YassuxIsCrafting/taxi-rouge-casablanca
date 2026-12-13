using GTA.Interaction;
using UnityEngine;

namespace GTA.Vehicles
{
    public enum VehicleCategory { Car, Motorbike, Truck, Bus, Taxi, Police, Emergency }

    /// <summary>Contract shared by player-driven and AI (traffic/police) vehicles. Physics implementation comes later.</summary>
    public interface IVehicle : IInteractable
    {
        VehicleCategory Category { get; }
        Transform DriverSeat { get; }
        bool HasDriver { get; }
        void SetInputs(float throttle, float steering, float brake, bool handbrake);
    }
}
