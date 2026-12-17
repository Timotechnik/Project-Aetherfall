using UnityEngine;

namespace Aetherfall.Core
{
    // Mark scenery whose position/existence is reconstructed on death, reload or
    // objective change. Children can be used during play but never as save floors.
    public sealed class TransientCheckpointSurface : MonoBehaviour { }
}
