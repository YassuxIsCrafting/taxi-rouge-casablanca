using UnityEngine;

namespace GTA.Core
{
    public enum CrimeKind { Carjacking, PedestrianHit, CarRammed, PoliceRammed }

    /// <summary>Published on the EventBus by whoever suffers it; the police checks that the player's car did it.</summary>
    public readonly struct CrimeCommitted
    {
        public readonly CrimeKind kind;
        public readonly GameObject car;       // the car that did it (or was stolen)
        public CrimeCommitted(CrimeKind kind, GameObject car) { this.kind = kind; this.car = car; }
    }
}
