using Aetherfall.Campaign;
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
        private static readonly Vector2[] RegionCenters =
        {
            new Vector2(-371.6f,-116.7f),
            new Vector2(480.4f,-197.5f),
            new Vector2(-387.6f,432.9f),
            new Vector2(348.2f,507.5f),
            new Vector2(597.7f,130.4f)
        };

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
            var atlas=WorldAtlas.Current;
            if(atlas!=null&&atlas.Places.Count>0)
            {
                Vector2 point=new Vector2(position.x,position.z);
                float nearest=float.PositiveInfinity;
                int chapter=0;
                foreach(var place in atlas.Places)
                {
                    Vector3 site=place.Site.Position;
                    float distance=(new Vector2(site.x,site.z)-point).sqrMagnitude;
                    if(distance>=nearest)continue;
                    nearest=distance;
                    chapter=place.Site.Chapter;
                }
                if(chapter>=1&&chapter<=Profiles.Length)return Profiles[chapter-1];
            }

            Vector2 fallbackPoint=new Vector2(position.x,position.z);
            int nearestRegion=0;
            float nearestCenter=float.PositiveInfinity;
            for(int i=0;i<RegionCenters.Length;i++)
            {
                float distance=(fallbackPoint-RegionCenters[i]).sqrMagnitude;
                if(distance>=nearestCenter)continue;
                nearestCenter=distance;
                nearestRegion=i;
            }
            return Profiles[nearestRegion];
        }
    }
}