using System;
using System.Collections.Generic;

namespace GTA.Core
{
    /// <summary>Typed, decoupled publish/subscribe channel (e.g. CrimeCommitted, MoneyChanged, SectorLoaded).</summary>
    public static class EventBus
    {
        static readonly Dictionary<Type, Delegate> Handlers = new();

        public static void Subscribe<T>(Action<T> handler)
        {
            Handlers.TryGetValue(typeof(T), out var existing);
            Handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public static void Unsubscribe<T>(Action<T> handler)
        {
            if (!Handlers.TryGetValue(typeof(T), out var existing)) return;
            var result = Delegate.Remove(existing, handler);
            if (result == null) Handlers.Remove(typeof(T)); else Handlers[typeof(T)] = result;
        }

        public static void Publish<T>(T evt)
        {
            if (Handlers.TryGetValue(typeof(T), out var d)) ((Action<T>)d)?.Invoke(evt);
        }

        public static void Clear() => Handlers.Clear();

#if UNITY_EDITOR
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();
#endif
    }
}
