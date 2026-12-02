using UnityEngine;

namespace Aetherfall.AI
{
    public sealed class EnemyCombatProfile
    {
        public string Region { get; private set; }
        public int Difficulty { get; private set; }
        public float DetectionRange { get; private set; }
        public float PreferredRange { get; private set; }
        public float CoverSearchRadius { get; private set; }
        public float TelegraphSeconds { get; private set; }
        public float ExposureSeconds { get; private set; }
        public float RetreatHealthFraction { get; private set; }
        public float PatrolRadius { get; private set; }
        public bool PrefersMelee { get; private set; }
        public Color Accent { get; private set; }

        public EnemyCombatProfile(string region, int difficulty, float detectionRange,
            float preferredRange, float coverSearchRadius, float telegraphSeconds,
            float exposureSeconds, float retreatHealthFraction, float patrolRadius,
            bool prefersMelee, Color accent)
        {
            Region = region;
            Difficulty = Mathf.Clamp(difficulty, 1, 5);
            DetectionRange = detectionRange;
            PreferredRange = preferredRange;
            CoverSearchRadius = coverSearchRadius;
            TelegraphSeconds = telegraphSeconds;
            ExposureSeconds = exposureSeconds;
            RetreatHealthFraction = retreatHealthFraction;
            PatrolRadius = patrolRadius;
            PrefersMelee = prefersMelee;
            Accent = accent;
        }
    }

    public static class EnemyCombatProfiles
    {
        private static readonly EnemyCombatProfile[] Profiles =
        {
            new EnemyCombatProfile("Hafen", 1, 30f, 14f, 7f, 0.95f, 1.3f, 0.18f, 7f, false,
                new Color(0.25f, 0.72f, 0.88f)),
            new EnemyCombatProfile("Kristallbrueche", 2, 34f, 17f, 9f, 0.85f, 1.1f, 0.2f, 9f, false,
                new Color(0.62f, 0.85f, 0.95f)),
            new EnemyCombatProfile("Industrie", 3, 38f, 20f, 11f, 0.75f, 0.95f, 0.24f, 11f, false,
                new Color(0.95f, 0.62f, 0.25f)),
            new EnemyCombatProfile("Oberstadt", 4, 40f, 6f, 12f, 0.68f, 0.85f, 0.26f, 12f, true,
                new Color(0.86f, 0.35f, 0.75f)),
            new EnemyCombatProfile("Monolith", 5, 44f, 4f, 14f, 0.6f, 0.75f, 0.3f, 14f, true,
                new Color(0.75f, 0.2f, 0.95f))
        };

        public static EnemyCombatProfile For(Vector3 position)
        {
            if (position.z < -450f) return Profiles[0];
            if (position.z < -100f) return Profiles[1];
            if (position.z < 250f) return Profiles[2];
            if (position.z < 600f) return Profiles[3];
            return Profiles[4];
        }
    }
}
