using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Player;

namespace GothicRunner.World
{
    public class CheckpointShrine : MonoBehaviour
    {
        private bool _activated;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            var ph = other.GetComponent<PlayerHealth>();
            ph?.SetCheckpoint(transform.position + Vector3.up * 0.4f);
            ph?.Heal(40);
            if (!_activated)
            {
                _activated = true;
                GameEvents.RaiseBannerMessage("圣坛已激活：存档点已更新并恢复生命");
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
            }
        }
    }
}
