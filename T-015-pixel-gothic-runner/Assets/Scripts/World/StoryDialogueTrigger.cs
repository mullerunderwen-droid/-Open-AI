using System.Collections.Generic;
using UnityEngine;
using GothicRunner.UI;

namespace GothicRunner.World
{
    /// <summary>
    /// World trigger that plays a one-shot pixel-art lore / branch-crossroads dialogue when the player enters.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class StoryDialogueTrigger : MonoBehaviour
    {
        public string dialogueId;
        public List<StoryDialogueLine> lines = new List<StoryDialogueLine>();
        private bool _triggered;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggered || !other.CompareTag("Player")) return;
            if (lines == null || lines.Count == 0) return;
            _triggered = true;

            var ui = FindFirstObjectByType<StoryDialogueUI>();
            if (ui != null)
                ui.PlayDialogue(dialogueId, lines, false, null);
        }
    }
}
