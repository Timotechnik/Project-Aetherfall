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
            gameObject.AddComponent<WorldGenerator>().GenerateCompleteWorld();
            gameObject.AddComponent<GameHUD>();
            gameObject.AddComponent<GameExpansionBootstrap>();
        }
    }
}
