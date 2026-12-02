using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.World
{
    public class MissionTrigger : MonoBehaviour
    {
        public int requiredAct = 1;

        private void Update()
        {
            var progress = GameManager.Instance.CurrentSave;
            bool used = requiredAct < progress.currentAct ||
                requiredAct == StoryData.Missions.Count && progress.bossEncounterStarted;
            var material = GetComponent<Renderer>().material;
            material.color = used ? Color.cyan : requiredAct == progress.currentAct ? Color.magenta : Color.gray;
            if (used) GetComponent<Collider>().enabled = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) GameManager.Instance.ActivateMission(requiredAct);
        }
    }
}
