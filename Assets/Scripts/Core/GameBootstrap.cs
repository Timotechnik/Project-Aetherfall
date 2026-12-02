using Aetherfall.Campaign;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Core
{
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private Material primitiveMaterial;

        private void Awake()
        {
            if (!GameManager.Instance) new GameObject("GameManager").AddComponent<GameManager>();
            gameObject.AddComponent<GameInput>();
            gameObject.AddComponent<WorldRenderRange>();
            WorldGenerator.PrimitiveMaterial = primitiveMaterial;
            var catalog = CampaignCatalog.Load();
            CampaignTerrain.Build(catalog);
            gameObject.AddComponent<WorldGenerator>().GenerateCompleteWorld();
            var director = gameObject.AddComponent<CampaignDirector>();
            director.Initialize(catalog);
            var settlements=gameObject.AddComponent<SettlementWorld>();
            settlements.Initialize(director);
            var life=gameObject.AddComponent<SettlementLife>();life.Initialize(director,settlements);
            var traffic=gameObject.AddComponent<CivilianTraffic>();traffic.Initialize(director,WorldAtlas.Current);
            gameObject.AddComponent<WorldLifeServices>().Initialize(director,life,traffic);
            gameObject.AddComponent<FieldArchiveWorld>().Initialize();
            gameObject.AddComponent<EnvironmentStoryWorld>().Initialize(director);
            gameObject.AddComponent<RegionalCorridorWorld>().Initialize(WorldAtlas.Current);
            gameObject.AddComponent<GameHUD>();
            gameObject.AddComponent<CampaignJournal>();
            gameObject.AddComponent<GameExpansionBootstrap>();
        }
    }
}
