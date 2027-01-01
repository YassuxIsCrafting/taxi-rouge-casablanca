using GTA.Core;
using UnityEngine;

namespace GTA.Vehicles
{
    /// <summary>
    /// Engine sound (pitch follows speed and throttle), horn and crash thuds for a car. Silent when the car is
    /// parked and nobody drives it, and when the listener is more than 70 m away (cheap with 30+ cars around).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleAudio : MonoBehaviour
    {
        VehicleController _car;
        AudioSource _engine, _horn, _fx;
        Vector3 _lastPos;
        float _speed, _throttle, _hornUntil;
        static Transform _listener;

        public bool EngineAudible => _engine != null && _engine.isPlaying;
        public bool HornOn => _horn != null && _horn.isPlaying;

        void Awake()
        {
            _car = GetComponent<VehicleController>();
            _engine = Source(ProceduralAudio.Engine, true, 0.5f);
            _horn = Source(ProceduralAudio.Horn, true, 0.8f);
            _fx = Source(null, false, 1f);
            _lastPos = transform.position;
        }

        AudioSource Source(AudioClip clip, bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = loop; s.volume = volume; s.playOnAwake = false;
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4f; s.maxDistance = 70f; s.dopplerLevel = 0.3f;
            return s;
        }

        public void SetThrottle(float t) => _throttle = Mathf.Abs(t);
        public void Horn(bool on) { if (on) _hornUntil = Time.time + 0.05f; }
        public void Honk(float seconds) => _hornUntil = Time.time + seconds;

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            _speed = Mathf.Lerp(_speed, (transform.position - _lastPos).magnitude / dt, 0.2f);
            _lastPos = transform.position;
            if (_listener == null) { var l = FindAnyObjectByType<AudioListener>(); if (l != null) _listener = l.transform; }
            bool near = _listener == null || (_listener.position - transform.position).sqrMagnitude < 75f * 75f;
            bool running = near && (_car.HasDriver || _speed > 0.3f);

            if (running && !_engine.isPlaying) _engine.Play();
            else if (!running && _engine.isPlaying) _engine.Stop();
            if (running)
            {
                bool race = _car.MaxSpeed > 60f;                                   // higher note, more gears
                float k = Mathf.Clamp01(_speed / (race ? _car.MaxSpeed * 0.75f : 30f));
                float gear = Mathf.Repeat(k * (race ? 6f : 4f), 1f);                       // fake gear changes
                _engine.pitch = (race ? 1.05f : 0.7f) + gear * 0.6f + k * 0.5f + (_car.HasDriver ? _throttle * 0.15f : 0f);
                _engine.volume = (_car.HasDriver ? 0.55f : 0.3f) * (0.6f + 0.4f * Mathf.Max(k, _throttle));
            }
            bool horn = Time.time < _hornUntil && near;
            if (horn && !_horn.isPlaying) _horn.Play(); else if (!horn && _horn.isPlaying) _horn.Stop();
            if (!_car.HasDriver) _throttle = 0f;
        }

        void OnCollisionEnter(Collision c)
        {
            float v = c.relativeVelocity.magnitude;
            if (v < 3f || _fx == null) return;
            _fx.pitch = Random.Range(0.85f, 1.15f);
            _fx.PlayOneShot(ProceduralAudio.Impact, Mathf.Clamp01(v / 15f));
        }
    }
}
