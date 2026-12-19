using Aetherfall.AI;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Audio
{
    internal sealed class MusicDirector : MonoBehaviour
    {
        private enum Mood { Exploration, Tension, Combat }

        private static readonly string[] RegionIds = { "hafen", "brueche", "industrie", "oberstadt", "monolith" };
        private static readonly string[] MoodIds = { "exploration", "tension", "combat" };
        private readonly AudioSource[] layers = new AudioSource[2];
        private int active;
        private string currentKey;
        private float master = .7f;
        private float music = .55f;
        private float duck = 1f;
        private float fade = 1f;
        private float nextThink;
        private string missingKey;
        private const float CrossfadeSeconds = 2.4f;

        internal static MusicDirector Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            master = PlayerPrefs.GetFloat("volume", .7f);
            music = PlayerPrefs.GetFloat("musicVolume", .55f);
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = gameObject.AddComponent<AudioSource>();
                layers[i].playOnAwake = false;
                layers[i].loop = true;
                layers[i].spatialBlend = 0f;
                layers[i].dopplerLevel = 0f;
                layers[i].ignoreListenerPause = true;
                layers[i].priority = 64;
                layers[i].volume = 0f;
            }
        }

        internal void SetVolume(float volume, float musicVolume)
        {
            master = Mathf.Clamp01(volume);
            music = Mathf.Clamp01(musicVolume);
        }

        private void Update()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            float dt = Time.unscaledDeltaTime;
            bool dialogue = CampaignConversation.IsOpen || (DialogueVoice.Instance && DialogueVoice.Instance.Speaking);
            float targetDuck = dialogue ? .18f : Time.timeScale == 0f ? .42f : 1f;
            duck = Mathf.MoveTowards(duck, targetDuck, dt * 3.2f);

            if (Time.unscaledTime >= nextThink)
            {
                nextThink = Time.unscaledTime + .75f;
                Evaluate(player);
            }

            fade = Mathf.MoveTowards(fade, 1f, dt / CrossfadeSeconds);
            bool started = GameManager.Instance && GameManager.Instance.HasStarted;
            float night = Mathf.Clamp01((1f - Mathf.Cos((DynamicWeatherAndZones.WorldHour - 12f) * Mathf.PI / 12f)) * .5f);
            float mix = master * music * duck * (started ? 1f : .55f) * Mathf.Lerp(1f, .82f, night) * .72f;
            layers[active].volume = mix * fade;
            layers[1 - active].volume = mix * (1f - fade);
            if (fade >= 1f && layers[1 - active].isPlaying) layers[1 - active].Stop();
        }

        private void Evaluate(PlayerController player)
        {
            int zone = Mathf.Clamp(DynamicWeatherAndZones.GetZone(player.transform.position), 0, RegionIds.Length - 1);
            Mood mood = ResolveMood(player);
            string key = RegionIds[zone] + "-" + MoodIds[(int)mood];
            if (key == currentKey && layers[active].isPlaying) return;
            Play(zone, mood);
        }

        private Mood ResolveMood(PlayerController player)
        {
            if (CampaignDirector.Instance && CampaignDirector.Instance.BossActive) return Mood.Combat;
            if (Time.time - WeaponSystem.LastShotTime < 6f) return Mood.Combat;
            if (HasNearbyEnemy(player.transform.position, 38f)) return Mood.Combat;
            float health = player.maxHealth > 0f ? player.currentHealth / player.maxHealth : 1f;
            if (health <= .6f) return Mood.Tension;
            if (!string.IsNullOrEmpty(DynamicWeatherAndZones.WeatherLabel) &&
                DynamicWeatherAndZones.WeatherLabel != "Ruhig") return Mood.Tension;
            return Mood.Exploration;
        }

        private static bool HasNearbyEnemy(Vector3 position, float range)
        {
            float squareRange = range * range;
            foreach (var enemy in FindObjectsOfType<EnemyAI>())
                if (enemy && (enemy.transform.position - position).sqrMagnitude <= squareRange) return true;
            return false;
        }

        private void Play(int zone, Mood mood)
        {
            string key = RegionIds[zone] + "-" + MoodIds[(int)mood];
            if (key == currentKey && layers[active].isPlaying) return;
            var clip = Resources.Load<AudioClip>("Music/" + key);
            if (!clip)
            {
                if(missingKey!=key)
                    Debug.LogWarning("Musikdatei fehlt: " + key + ". Zuerst Tools/generate_soundtrack.py ausführen.");
                missingKey=key;
                return;
            }
            missingKey=null;
            currentKey = key;
            bool first = !layers[0].isPlaying && !layers[1].isPlaying;
            int next = 1 - active;
            layers[next].Stop();
            layers[next].clip = clip;
            layers[next].volume = 0f;
            layers[next].Play();
            active = next;
            fade = first ? 1f : 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var layer in layers)
            {
                if (!layer) continue;
                layer.Stop();
                if (layer.clip) Resources.UnloadAsset(layer.clip);
                layer.clip = null;
            }
        }
    }
}
