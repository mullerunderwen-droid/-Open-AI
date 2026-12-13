using UnityEngine;
using UnityEngine.Rendering.Universal;
using GothicRunner.Core;

namespace GothicRunner.World
{
    public class ZoneAtmosphereController : MonoBehaviour
    {
        public Light2D globalLight;
        private Color _targetColor = new Color(0.75f, 0.68f, 0.56f, 1f);
        private float _targetIntensity = 0.72f;

        private void OnEnable() => GameEvents.OnZoneEntered += HandleZone;
        private void OnDisable() => GameEvents.OnZoneEntered -= HandleZone;

        private void HandleZone(ZoneType zone, string displayName)
        {
            switch (zone)
            {
                case ZoneType.Camp:
                    _targetColor = new Color(0.86f, 0.74f, 0.58f, 1f);
                    _targetIntensity = 0.74f;
                    break;
                case ZoneType.Courtyard:
                    _targetColor = new Color(0.62f, 0.70f, 0.78f, 1f);
                    _targetIntensity = 0.66f;
                    break;
                case ZoneType.BelltowerBranch:
                    _targetColor = new Color(0.54f, 0.78f, 0.76f, 1f);
                    _targetIntensity = 0.68f;
                    break;
                case ZoneType.Catacomb:
                    _targetColor = new Color(0.46f, 0.64f, 0.58f, 1f);
                    _targetIntensity = 0.54f;
                    break;
                case ZoneType.BossArena:
                    _targetColor = new Color(0.78f, 0.42f, 0.48f, 1f);
                    _targetIntensity = 0.62f;
                    break;
            }
        }

        private void Update()
        {
            if (globalLight == null) return;
            globalLight.color = Color.Lerp(globalLight.color, _targetColor, Time.deltaTime * 2.5f);
            globalLight.intensity = Mathf.Lerp(globalLight.intensity, _targetIntensity, Time.deltaTime * 2.5f);
        }
    }
}
