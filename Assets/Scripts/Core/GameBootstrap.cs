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
            if (GameManager.Instance.HasSavedCampaign &&
                !CampaignSaveValidator.IsValid(GameManager.Instance.CurrentSave))
                GameManager.Instance.QuarantineSavedCampaign();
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
            RestoreCheckpoint();
        }

        private static void RestoreCheckpoint()
        {
            // Validate after the mission, settlements, landmarks and relay towers
            // have reconstructed their colliders, not just against the base terrain.
            var player = PlayerController.Instance;
            var game = GameManager.Instance;
            if (!player || !game) return;
            Vector3 requested = game.CurrentSave.playerPosition;
            WildLandscapeStreamer.Instance?.EnsureSolidsNear(requested);
            Physics.SyncTransforms();
            if (!CheckpointPlacement.TryResolve(requested, out var position))
                throw new System.InvalidOperationException("Kein kollisionsfreier Einstieg in Sektor 09 gefunden.");
            player.ReturnToWorld(position);
            game.CurrentSave.playerPosition = position;
            if (game.HasSavedCampaign && game.HasStarted &&
                (new Vector2(position.x-requested.x, position.z-requested.z).sqrMagnitude > .25f ||
                 Mathf.Abs(position.y-requested.y) > 2f))
                game.ShowStoryBanner("Kontrollpunkt nicht mehr zugänglich. Sicherer Wiedereinstieg in der Nähe.", 6f);
        }
    }
}
