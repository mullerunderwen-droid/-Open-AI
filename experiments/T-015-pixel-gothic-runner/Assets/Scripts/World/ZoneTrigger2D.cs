using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.World
{
    public class ZoneTrigger2D : MonoBehaviour
    {
        public ZoneType zoneType;
        public string zoneDisplayName;
        public BgmTrack defaultBgm = BgmTrack.Exploration;
        private bool _announced;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            GameEvents.RaiseZoneEntered(zoneType, zoneDisplayName);
            if (!_announced)
            {
                _announced = true;
                GameEvents.RaiseBannerMessage($"进入区域：{zoneDisplayName}");
            }
            if (zoneType != ZoneType.BossArena)
                GameEvents.RaiseBgmRequested(defaultBgm);
        }
    }
}
