using System;
using System.Collections.Generic;

namespace GTA.Core
{
    /// <summary>
    /// Minimal service registry so systems talk through interfaces instead of hard scene references.
    /// Services are registered by the Bootstrap scene (persistent) or by test scenes.
    /// </summary>
    public static class ServiceLocator
    {
        static readonly Dictionary<Type, object> Services = new();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Services[typeof(T)] = service;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out var current) && ReferenceEquals(current, service))
                Services.Remove(typeof(T));
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out var s)) { service = (T)s; return true; }
            service = null;
            return false;
        }

        public static T Get<T>() where T : class =>
            TryGet<T>(out var s) ? s : throw new InvalidOperationException($"Service {typeof(T).Name} is not registered.");

        public static void Clear() => Services.Clear();

#if UNITY_EDITOR
        // Supports "Enter Play Mode Options" with domain reload disabled.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();
#endif
    }
}
