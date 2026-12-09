using System;
using UnityEngine;

namespace GothicRunner.Core
{
    /// <summary>
    /// Deterministic sprite-array animator with exact per-frame callbacks (zero AnimatorController boilerplate).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteSheetAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;

        private Sprite[] _frames;
        private float _fps = 10f;
        private bool _loop = true;
        private Action<int> _onFrame;
        private Action _onComplete;
        private float _timer;
        private int _index;
        private bool _playing;

        public SpriteRenderer Renderer => targetRenderer != null ? targetRenderer : (targetRenderer = GetComponent<SpriteRenderer>());
        public int CurrentFrameIndex => _index;
        public bool IsPlaying => _playing;

        private void Awake()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<SpriteRenderer>();
        }

        public void Play(Sprite[] frames, float fps, bool loop, Action<int> onFrameCallback = null, Action onComplete = null, bool forceRestart = false)
        {
            if (frames == null || frames.Length == 0)
                return;

            if (!forceRestart && _playing && _frames == frames && Mathf.Approximately(_fps, fps) && _loop == loop)
                return;

            _frames = frames;
            _fps = Mathf.Max(1f, fps);
            _loop = loop;
            _onFrame = onFrameCallback;
            _onComplete = onComplete;
            _timer = 0f;
            _index = 0;
            _playing = true;

            ApplyFrame(0);
        }

        public void Stop()
        {
            _playing = false;
        }

        private void Update()
        {
            if (!_playing || _frames == null || _frames.Length == 0)
                return;

            _timer += Time.deltaTime;
            float frameDuration = 1f / _fps;
            while (_timer >= frameDuration)
            {
                _timer -= frameDuration;
                _index++;
                if (_index >= _frames.Length)
                {
                    if (_loop)
                    {
                        _index = 0;
                    }
                    else
                    {
                        _index = _frames.Length - 1;
                        _playing = false;
                        _onComplete?.Invoke();
                        return;
                    }
                }
                ApplyFrame(_index);
            }
        }

        private void ApplyFrame(int idx)
        {
            if (Renderer != null && _frames[idx] != null)
                Renderer.sprite = _frames[idx];
            _onFrame?.Invoke(idx);
        }
    }
}
