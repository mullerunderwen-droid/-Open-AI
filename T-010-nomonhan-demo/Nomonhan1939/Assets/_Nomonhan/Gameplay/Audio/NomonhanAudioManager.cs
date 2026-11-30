using System;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    /// <summary>
    /// Procedural WWII Battlefield Audio Synthesizer & 3D Spatial Sound Pool for Nomonhan 1939.
    /// Generates authentic rifle cracks, MG bursts, tank/artillery cannon blasts, HE explosions,
    /// armor ricochet pings, hit/kill confirmation ticks, and vehicle engine hum at runtime
    /// with zero external .wav/.ogg asset dependencies.
    /// </summary>
    public sealed class NomonhanAudioManager : MonoBehaviour
    {
        public static NomonhanAudioManager Instance { get; private set; }

        private const int SampleRate = 22050;
        private const int PoolSize = 40;
        public int ExplosionPlayCount { get; private set; }
        public int AircraftGunPlayCount { get; private set; }
        private int _explosionCursor;
        private int _airCursor;

        private AudioSource _voiceSource;
        private float _voiceCooldownUntil;
        private int _voiceUnitId = -1;
        private float _voiceLastHealth;
        private float _lastHurtVoiceTime = -10f;
        private bool _voiceWasReloading;
        private readonly System.Collections.Generic.Dictionary<string, AudioClip> _voices = new System.Collections.Generic.Dictionary<string, AudioClip>();
        public string LastVoiceKey { get; private set; } = "";
        private AudioSource _ui2dSource;
        private AudioSource _engineLoopSource;
        private AudioSource[] _pool3d;
        private int _poolCursor;

        private AudioClip _rifleClip;
        private AudioClip _mgClip;
        private AudioClip _cannonClip;
        private AudioClip _explosionClip;
        private AudioClip _ricochetClip;
        private AudioClip _hitConfirmClip;
        private AudioClip _killConfirmClip;
        private AudioClip _uiClickClip;
        private AudioClip _engineHumClip;

        private float _lastAnyShotTime;
        public Nomonhan.Core.UnitCategory ListenerContextCategory { get; private set; } = Nomonhan.Core.UnitCategory.InfantrySquad;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeAudioSystem();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static NomonhanAudioManager EnsureInstance(Transform parent = null)
        {
            if (Instance != null)
            {
                return Instance;
            }

            GameObject go = new GameObject("Nomonhan_AudioManager");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            return go.AddComponent<NomonhanAudioManager>();
        }

        private void InitializeAudioSystem()
        {
            EnsureListenerOnMainCamera();
            SynthesizeAllClips();

            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.spatialBlend = 0f;
            _voiceSource.volume = 0.8f;
            foreach (var clip in Resources.LoadAll<AudioClip>("UnitVoices")) _voices[clip.name] = clip;
            _ui2dSource = gameObject.AddComponent<AudioSource>();
            _ui2dSource.spatialBlend = 0f;
            _ui2dSource.loop = false;
            _ui2dSource.volume = 0.72f;

            _engineLoopSource = gameObject.AddComponent<AudioSource>();
            _engineLoopSource.spatialBlend = 0f;
            _engineLoopSource.loop = true;
            _engineLoopSource.clip = _engineHumClip;
            _engineLoopSource.volume = 0f;

            _pool3d = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject ch = new GameObject("Audio3D_" + i);
                ch.transform.SetParent(transform, false);
                AudioSource src = ch.AddComponent<AudioSource>();
                src.spatialBlend = 1.0f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 45f;
                src.maxDistance = 1400f;
                src.loop = false;
#if UNITY_5_3_OR_NEWER
                src.priority = i >= 24 && i < 32 ? 24 : i >= 32 ? 48 : 128;
#endif
                _pool3d[i] = src;
            }
        }

        public static void EnsureListenerOnMainCamera()
        {
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
        }

        public void UpdateVehicleEngineHum(bool activeVehicleOrPlane, float speedKmh, bool isAircraft)
        {
            if (_engineLoopSource == null || _engineHumClip == null)
            {
                return;
            }

            if (!activeVehicleOrPlane)
            {
                if (_engineLoopSource.isPlaying)
                {
                    _engineLoopSource.Stop();
                }
                return;
            }

            if (!_engineLoopSource.isPlaying)
            {
                _engineLoopSource.Play();
            }

            float norm = isAircraft ? Mathf.Clamp01(speedKmh / 380f) : Mathf.Clamp01(speedKmh / 55f);
            _engineLoopSource.volume = isAircraft ? 0.14f + norm * 0.10f : 0.10f + norm * 0.14f;
            _engineLoopSource.pitch = isAircraft ? 1.15f + norm * 0.55f : 0.75f + norm * 0.65f;
        }

        public void PlayWeaponShot3D(Vector3 pos, bool isAutomatic, float caliberMm, bool isPlayer)
        {
            if (!isPlayer && Time.unscaledTime - _lastAnyShotTime < 0.025f)
            {
                // Prevent distant AI chorus from saturating all 3D voices in one frame
                return;
            }
            _lastAnyShotTime = Time.unscaledTime;

            AudioClip clip = isAutomatic ? _mgClip : _rifleClip;
            float vol = isPlayer ? (isAutomatic ? 0.52f : 0.68f) : (isAutomatic ? 0.28f : 0.38f);
            if (!isPlayer)
            {
                if (ListenerContextCategory == Nomonhan.Core.UnitCategory.Tank || ListenerContextCategory == Nomonhan.Core.UnitCategory.ArmoredCar)
                    vol *= 0.42f;
                else if (ListenerContextCategory == Nomonhan.Core.UnitCategory.Aircraft)
                    vol *= 0.28f;
            }
            float pitch = isPlayer ? 0.97f : 0.92f;
            if (caliberMm >= 12f)
            {
                pitch *= 0.85f;
            }
            PlayAt3D(clip, pos, vol, pitch + ((Time.frameCount % 7) - 3) * 0.015f);
        }

        public void PlayCannonFire3D(Vector3 pos, float caliberMm, bool isPlayer)
        {
            float vol = isPlayer ? 0.88f : 0.65f;
            float pitch = caliberMm >= 70f ? 0.86f : 1.02f;
            PlayAt3D(_cannonClip, pos, vol, pitch);
        }

        public void PlayAircraftGuns3D(Vector3 pos)
        {
            PlayAt3D(_mgClip, pos, 0.88f, 1.05f, 2);
            AircraftGunPlayCount++;
        }
        public void PlayProjectileImpact3D(Vector3 pos, Nomonhan.Core.AmmoShellType type, float radius)
        {
            if (type == Nomonhan.Core.AmmoShellType.Bullet) return;
            PlayExplosion3D(pos, Mathf.Max(radius, 3f));
        }
        public void PlayAircraftPass3D(Vector3 pos)
        {
            PlayAt3D(_engineHumClip, pos, 0.45f, 1.9f, 2);
        }
        public void PlayExplosion3D(Vector3 pos, float blastRadiusMeters)
        {
            float vol = blastRadiusMeters >= 10f ? 0.92f : 0.68f;
            float pitch = blastRadiusMeters >= 10f ? 0.82f : 1.04f;
            PlayAt3D(_explosionClip, pos, vol, pitch, 1);
            ExplosionPlayCount++;
        }

        public void PlayRicochet3D(Vector3 pos)
        {
            PlayAt3D(_ricochetClip, pos, 0.58f, 0.95f + (Time.frameCount % 5) * 0.04f);
        }

        public void PlayUnitVoice(string action, IPossessableEntity unit, bool urgent = false)
        {
            if (unit == null || !unit.IsPlayerControlled || _voiceSource == null) return;
            string role = unit.Category == Nomonhan.Core.UnitCategory.FieldArtillery ? "artillery" :
                unit.Category == Nomonhan.Core.UnitCategory.InfantrySquad ? "infantry" : "tank";
            string key = role + "_" + action;
            AudioClip clip;
            if ((!urgent && Time.unscaledTime < _voiceCooldownUntil) || !_voices.TryGetValue(key, out clip)) return;
            _voiceSource.Stop();
            _voiceSource.clip = clip;
            _voiceSource.Play();
            LastVoiceKey = key;
            _voiceCooldownUntil = Time.unscaledTime + clip.length + 1.5f;
        }

        private void Update()
        {
            var bm = NomonhanBattleManager.Instance;
            var active = bm != null ? bm.GetActiveEntity() : null;
            if (active == null || !active.IsAlive) return;
            ListenerContextCategory = active.Category;
            if (_voiceUnitId != active.RuntimeUnitId)
            {
                _voiceSource.Stop();
                _voiceCooldownUntil = 0f;
                _voiceUnitId = active.RuntimeUnitId;
                _voiceLastHealth = active.Health;
                _voiceWasReloading = active.IsReloading;
                PlayUnitVoice("ready", active);
            }
            else if (active.Health < _voiceLastHealth && Time.unscaledTime - _lastHurtVoiceTime > 3f)
            {
                _lastHurtVoiceTime = Time.unscaledTime;
                PlayUnitVoice("hurt", active, true);
            }
            else if (active.IsReloading && !_voiceWasReloading) PlayUnitVoice("reload", active);
            _voiceLastHealth = active.Health;
            _voiceWasReloading = active.IsReloading;
        }

        public void PlayHitConfirm2D(bool isKill)
        {
            if (_ui2dSource == null) return;
            _ui2dSource.PlayOneShot(isKill ? _killConfirmClip : _hitConfirmClip, isKill ? 0.85f : 0.62f);
            PlayUnitVoice(isKill ? "kill" : "hit", NomonhanBattleManager.Instance != null ? NomonhanBattleManager.Instance.GetActiveEntity() : null);
        }

        public void PlayUiClick2D()
        {
            if (_ui2dSource == null || _uiClickClip == null) return;
            _ui2dSource.PlayOneShot(_uiClickClip, 0.45f);
        }

        private void PlayAt3D(AudioClip clip, Vector3 pos, float volume, float pitch, int bus = 0)
        {
            if (clip == null || _pool3d == null || _pool3d.Length == 0)
            {
                return;
            }

            EnsureListenerOnMainCamera();
            Camera cam = Camera.main;
            if (cam != null && (cam.transform.position - pos).sqrMagnitude > 1400f * 1400f)
            {
                return;
            }

            // Dedicated banks: 0..23 small arms, 24..31 impacts, 32..39 aircraft.
            int slot;
            if (bus == 1) { slot = 24 + _explosionCursor; _explosionCursor = (_explosionCursor + 1) % 8; }
            else if (bus == 2) { slot = 32 + _airCursor; _airCursor = (_airCursor + 1) % 8; }
            else { slot = _poolCursor; _poolCursor = (_poolCursor + 1) % 24; }
            AudioSource src = _pool3d[slot];
            if (src == null) return;

            src.transform.position = pos;
            src.pitch = Mathf.Clamp(pitch, 0.6f, 1.5f);
            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void SynthesizeAllClips()
        {
            _rifleClip = BuildGunshotClip("SFX_RifleCrack", 0.28f, 180f, 34f, 0.92f, 11);
            _mgClip = BuildGunshotClip("SFX_MachineGun", 0.14f, 240f, 52f, 0.85f, 23);
            _cannonClip = BuildCannonClip("SFX_CannonBlast", 0.72f);
            _explosionClip = BuildExplosionClip("SFX_Explosion", 1.05f);
            _ricochetClip = BuildRicochetClip("SFX_Ricochet", 0.30f);
            _hitConfirmClip = BuildToneConfirmClip("SFX_HitConfirm", 0.08f, 1380f, false);
            _killConfirmClip = BuildToneConfirmClip("SFX_KillConfirm", 0.16f, 1760f, true);
            _uiClickClip = BuildToneConfirmClip("SFX_UiClick", 0.04f, 880f, false);
            _engineHumClip = BuildEngineLoopClip("SFX_EngineHum", 0.50f);
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return ((state & 0xFFFFu) / 32767.5f) - 1.0f;
        }

        private static AudioClip BuildGunshotClip(string name, float durationSec, float punchHz, float decayRate, float noiseWeight, uint seed)
        {
            int count = Mathf.Max(256, Mathf.RoundToInt(durationSec * SampleRate));
            float[] samples = new float[count];
            uint rng = seed * 747796405u + 2891336453u;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * decayRate);
                float crack = Mathf.Exp(-t * 140f) * Mathf.Sin(2f * Mathf.PI * punchHz * t);
                float n = NextNoise(ref rng);
                lp = lp * 0.55f + n * 0.45f;
                float s = (crack * 0.85f + (n * 0.65f + lp * 0.35f) * noiseWeight) * env;
                samples[i] = Mathf.Clamp((float)Math.Tanh(s * 1.4f), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildCannonClip(string name, float durationSec)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            uint rng = 0x19390820u;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float thumpFreq = Mathf.Lerp(115f, 34f, Mathf.Clamp01(t * 4.5f));
                float thump = Mathf.Sin(2f * Mathf.PI * thumpFreq * t) * Mathf.Exp(-t * 9.5f);
                float n = NextNoise(ref rng);
                lp = lp * 0.84f + n * 0.16f;
                float blast = (n * Mathf.Exp(-t * 28f) * 0.6f + lp * Mathf.Exp(-t * 6.5f) * 0.9f);
                samples[i] = Mathf.Clamp((float)Math.Tanh((thump * 0.9f + blast) * 1.6f), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildExplosionClip(string name, float durationSec)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            uint rng = 0x9E3779B9u;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float sub = Mathf.Sin(2f * Mathf.PI * 46f * t) * Mathf.Exp(-t * 5.2f);
                float n = NextNoise(ref rng);
                lp = lp * 0.88f + n * 0.12f;
                float debris = n * Mathf.Exp(-t * 14f) * 0.38f + lp * Mathf.Exp(-t * 3.8f) * 1.1f;
                samples[i] = Mathf.Clamp((float)Math.Tanh((sub + debris) * 1.45f), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildRicochetClip(string name, float durationSec)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(2650f, 920f, Mathf.Clamp01(t / durationSec));
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = Mathf.Exp(-t * 11f);
                samples[i] = Mathf.Clamp(Mathf.Sin(phase) * env * 0.65f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildToneConfirmClip(string name, float durationSec, float baseHz, bool doubleTone)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float freq = doubleTone && t > durationSec * 0.45f ? baseHz * 1.25f : baseHz;
                float env = Mathf.Exp(-t * (doubleTone ? 16f : 38f));
                samples[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.55f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildEngineLoopClip(string name, float durationSec)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            uint rng = 0x55AA3311u;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float piston = Mathf.Sin(2f * Mathf.PI * 44f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 88f * t) * 0.25f;
                lp = lp * 0.90f + NextNoise(ref rng) * 0.10f;
                samples[i] = Mathf.Clamp((piston + lp * 0.35f) * 0.55f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
