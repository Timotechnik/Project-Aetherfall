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
            WorldGenerator.PrimitiveMaterial = primitiveMaterial;
            var catalog = CampaignCatalog.Load();
            CampaignTerrain.Build(catalog);
            gameObject.AddComponent<WorldGenerator>().GenerateCompleteWorld();
            var director = gameObject.AddComponent<CampaignDirector>();
            director.Initialize(catalog);
            var settlements=gameObject.AddComponent<SettlementWorld>();
            settlements.Initialize(director);
            gameObject.AddComponent<SettlementLife>().Initialize(director,settlements);
            gameObject.AddComponent<CivilianTraffic>().Initialize(director,WorldAtlas.Current);
            gameObject.AddComponent<FieldArchiveWorld>().Initialize();
            gameObject.AddComponent<EnvironmentStoryWorld>().Initialize(director);
            gameObject.AddComponent<RegionalCorridorWorld>().Initialize(WorldAtlas.Current);
            gameObject.AddComponent<GameHUD>();
            gameObject.AddComponent<CampaignJournal>();
            gameObject.AddComponent<GameExpansionBootstrap>();
        }
    }
}
