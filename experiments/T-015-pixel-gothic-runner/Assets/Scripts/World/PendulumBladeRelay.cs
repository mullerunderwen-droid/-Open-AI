using UnityEngine;

namespace GothicRunner.World
{
    /// <summary>
    /// Relays trigger hits on the swinging pendulum blade child collider to PendulumBladeHazard2D.
    /// </summary>
    public class PendulumBladeRelay : MonoBehaviour
    {
        public PendulumBladeHazard2D owner;

        private void OnTriggerEnter2D(Collider2D other)
        {
            owner?.HandleBladeTrigger(other);
        }
    }
}
