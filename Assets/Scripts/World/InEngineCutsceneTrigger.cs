using System.Collections;
using UnityEngine;

namespace Aetherfall.World
{
    public class InEngineCutsceneTrigger : MonoBehaviour
    {
        public string cutsceneName = "Intro_Crash";
        public float durationSeconds = 8f;
        public AudioSource voiceoverSource;
        public Animator environmentAnimator;
        private bool hasPlayed = false;

        private void OnTriggerEnter(Collider other)
        {
            if (!hasPlayed && other.CompareTag("Player") && Core.GameManager.Instance &&
                Core.GameManager.Instance.CurrentState == Core.GameState.ExploringHub)
            {
                hasPlayed = true;
                StartCoroutine(PlayCutsceneRoutine());
            }
        }

        private IEnumerator PlayCutsceneRoutine()
        {
            // Kamera bleibt frei steuerbar (Half-Life-Stil), nur State wird gesetzt
            Core.GameManager.Instance?.SetState(Core.GameState.InEngineCutscene);
            if (voiceoverSource != null) voiceoverSource.Play();
            if (environmentAnimator != null) environmentAnimator.SetTrigger("StartSequence");

            yield return new WaitForSeconds(durationSeconds);

            if (Core.GameManager.Instance && Core.GameManager.Instance.CurrentState == Core.GameState.InEngineCutscene)
                Core.GameManager.Instance.SetState(Core.GameState.ExploringHub);
        }
    }
}
