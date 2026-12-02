using UnityEngine;

namespace Aetherfall.Audio
{
    public class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }
        [Range(0f, 1f)] public float masterVolume = 0.7f;

        private AudioSource sfxSource;
        private AudioSource ambientSource;
        private const int sampleRate = 44100;
        private readonly AudioClip[] shots = new AudioClip[5];
        private AudioClip pull;
        private AudioClip launch;
        private AudioClip logPickup;
        private AudioClip bossAlert;
        private AudioClip ambient;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (AudioClip clip in shots) if (clip) Destroy(clip);
            foreach (AudioClip clip in new[] { pull, launch, logPickup, bossAlert })
                if (clip) Destroy(clip);
            if (ambient) Destroy(ambient);
        }

        private void Awake()
        {
            if (Instance != null) { Destroy(this); return; }
            Instance = this;

            sfxSource = gameObject.AddComponent<AudioSource>();
            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.loop = true;
            ambientSource.volume = 0.18f * masterVolume;
            ambient = GenerateAmbientDrone(4f);
            ambientSource.clip = ambient;
            ambientSource.Play();
        }

        public void SetVolume(float vol)
        {
            masterVolume = Mathf.Clamp01(vol);
            if (ambientSource != null) ambientSource.volume = 0.18f * masterVolume;
        }

        public void PlayGunshot(int weaponIndex)
        {
            float freq = weaponIndex == 2 ? 120f : (weaponIndex == 4 ? 75f : 220f);
            float dur = weaponIndex == 4 ? 0.55f : 0.18f;
            sfxSource.PlayOneShot(shots[weaponIndex] ??= GenerateNoiseBurst(dur, freq, true), 0.6f * masterVolume);
        }

        public void PlayKineticPulse(bool throwObject)
        {
            AudioClip clip = throwObject
                ? (launch ??= GenerateSweep(0.28f, 180f, 540f))
                : (pull ??= GenerateSweep(0.28f, 420f, 140f));
            sfxSource.PlayOneShot(clip, 0.5f * masterVolume);
        }

        public void PlayLogPickup() =>
            sfxSource.PlayOneShot(logPickup ??= GenerateSweep(0.35f, 520f, 880f), 0.45f * masterVolume);

        public void PlayBossAlert() =>
            sfxSource.PlayOneShot(bossAlert ??= GenerateSweep(0.9f, 95f, 45f), 0.8f * masterVolume);

        private AudioClip GenerateNoiseBurst(float duration, float cutoffFreq, bool decay)
        {
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random();
            float lastVal = 0f;
            float alpha = Mathf.Clamp01(cutoffFreq / (sampleRate * 0.5f));

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = decay ? Mathf.Pow(1f - t, 2.2f) : 1f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lastVal = lastVal + alpha * (white - lastVal);
                data[i] = Mathf.Clamp(lastVal * env * 1.8f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("SFX_Burst", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateSweep(float duration, float fStart, float fEnd)
        {
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)

            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.6f;
            }
            AudioClip clip = AudioClip.Create("SFX_Sweep", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateAmbientDrone(float duration)
        {
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float w1 = Mathf.Sin(2f * Mathf.PI * 55f * t);
                float w2 = Mathf.Sin(2f * Mathf.PI * 82.4f * t) * 0.5f;
                float lfo = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                data[i] = (w1 + w2) * 0.25f * lfo;
            }
            AudioClip clip = AudioClip.Create("AMB_Drone", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
