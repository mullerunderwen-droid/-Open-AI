using System;
using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.AI;

namespace GothicRunner.Audio
{
    [Serializable]
    public struct BgmEntry
    {
        public BgmTrack track;
        public AudioClip clip;
    }

    [Serializable]
    public struct SfxEntry
    {
        public SfxId id;
        public AudioClip clip;
    }

    public class AudioManager : MonoBehaviour
    {
        [SerializeField] private float bgmVolume = 0.62f;
        [SerializeField] private float sfxVolume = 0.78f;
        [SerializeField] private float crossfadeSeconds = 1.15f;
        [SerializeField] private List<BgmEntry> bgmEntries = new List<BgmEntry>();
        [SerializeField] private List<SfxEntry> sfxEntries = new List<SfxEntry>();

        private AudioSource _bgmA;
        private AudioSource _bgmB;
        private AudioSource _sfxSource;
        private bool _usingA = true;
        private float _fadeTimer;
        private bool _fading;
        private bool _isMuted;
        private BgmTrack _currentTrack = (BgmTrack)(-1);

        public bool IsMuted => _isMuted;
        public BgmTrack CurrentTrack => _currentTrack;
        public bool IsBgmPlaying =>
            (_bgmA != null && _bgmA.isPlaying && _bgmA.clip != null && _bgmA.volume > 0.05f) ||
            (_bgmB != null && _bgmB.isPlaying && _bgmB.clip != null && _bgmB.volume > 0.05f);

        private readonly Dictionary<BgmTrack, AudioClip> _bgmMap = new Dictionary<BgmTrack, AudioClip>();
        private readonly Dictionary<SfxId, AudioClip> _sfxMap = new Dictionary<SfxId, AudioClip>();

        private void Awake()
        {
            if (FindFirstObjectByType<AudioListener>() == null)
            {
                var target = Camera.main != null ? Camera.main.gameObject : gameObject;
                target.AddComponent<AudioListener>();
            }
            AudioListener.pause = false;
            AudioListener.volume = 1f;

            _bgmA = gameObject.AddComponent<AudioSource>();
            _bgmB = gameObject.AddComponent<AudioSource>();
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _bgmA.loop = true;
            _bgmB.loop = true;
            _bgmA.playOnAwake = false;
            _bgmB.playOnAwake = false;
            _sfxSource.playOnAwake = false;
            _bgmA.spatialBlend = 0f;
            _bgmB.spatialBlend = 0f;
            _sfxSource.spatialBlend = 0f;
            _bgmA.ignoreListenerPause = true;
            _bgmB.ignoreListenerPause = true;
            _sfxSource.ignoreListenerPause = true;

            RebuildMaps();
        }

        public void ToggleMute()
        {
            _isMuted = !_isMuted;
            float targetVol = _isMuted ? 0f : bgmVolume;
            if (_bgmA != null && _bgmA.isPlaying) _bgmA.volume = _usingA ? targetVol : 0f;
            if (_bgmB != null && _bgmB.isPlaying) _bgmB.volume = !_usingA ? targetVol : 0f;
            if (_sfxSource != null) _sfxSource.mute = _isMuted;
        }

        public void SetLibrary(List<BgmEntry> bgms, List<SfxEntry> sfxs)
        {
            bgmEntries = bgms;
            sfxEntries = sfxs;
            RebuildMaps();
        }

        private void RebuildMaps()
        {
            _bgmMap.Clear();
            foreach (var e in bgmEntries)
                if (e.clip != null) _bgmMap[e.track] = e.clip;

            _sfxMap.Clear();
            foreach (var e in sfxEntries)
                if (e.clip != null) _sfxMap[e.id] = e.clip;
        }

        private void OnEnable()
        {
            GameEvents.OnBgmRequested += PlayBgm;
            GameEvents.OnSfxRequested += PlaySfx;
        }

        private void OnDisable()
        {
            GameEvents.OnBgmRequested -= PlayBgm;
            GameEvents.OnSfxRequested -= PlaySfx;
        }

        private void Start()
        {
            PlayBgm(BgmTrack.CampTitle);
        }

        public void PlayBgm(BgmTrack track)
        {
            if (track == _currentTrack) return;
            if (!_bgmMap.TryGetValue(track, out var clip) || clip == null) return;

            _currentTrack = track;
            AudioSource incoming = _usingA ? _bgmB : _bgmA;
            AudioSource outgoing = _usingA ? _bgmA : _bgmB;
            _usingA = !_usingA;

            incoming.clip = clip;
            incoming.volume = 0f;
            if (!incoming.isPlaying) incoming.Play();

            if (!outgoing.isPlaying)
            {
                incoming.volume = _isMuted ? 0f : bgmVolume;
                _fading = false;
            }
            else
            {
                _fadeTimer = 0f;
                _fading = true;
            }
        }

        public void PlaySfx(SfxId id)
        {
            if (_isMuted) return;
            if (_sfxMap.TryGetValue(id, out var clip) && clip != null)
                _sfxSource.PlayOneShot(clip, sfxVolume);
        }

        private void Update()
        {
            CombatEncounterTracker.Tick(Time.deltaTime);

            if (!_fading) return;
            _fadeTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_fadeTimer / Mathf.Max(0.1f, crossfadeSeconds));

            float targetBgmVol = _isMuted ? 0f : bgmVolume;
            AudioSource active = _usingA ? _bgmA : _bgmB;
            AudioSource prev = _usingA ? _bgmB : _bgmA;
            active.volume = Mathf.Lerp(0f, targetBgmVol, t);
            prev.volume = Mathf.Lerp(targetBgmVol, 0f, t);

            if (t >= 1f)
            {
                _fading = false;
                prev.Stop();
            }
        }
    }
}
