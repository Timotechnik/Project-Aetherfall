using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Aetherfall.Demo
{
    [DefaultExecutionOrder(-100)]
    public class DemoNavigation : MonoBehaviour
    {
        public BoxCollider floor;
        public BoxCollider[] cover;
        public NavMeshAgent[] agents;
        private NavMeshData data;
        private NavMeshDataInstance instance;

        private void Start()
        {
            var sources = new List<NavMeshBuildSource> { SourceFor(floor) };
            foreach (BoxCollider obstacle in cover) sources.Add(SourceFor(obstacle));

            data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
                new Bounds(floor.bounds.center + Vector3.up * 2f, floor.bounds.size + Vector3.up * 12f), Vector3.zero, Quaternion.identity);
            if (!data) return;
            instance = NavMesh.AddNavMeshData(data);
            foreach (NavMeshAgent agent in agents)
            {
                if (!NavMesh.SamplePosition(agent.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                    continue;
                agent.transform.position = hit.position;
                agent.enabled = true;
            }
        }

        private static NavMeshBuildSource SourceFor(BoxCollider collider)
        {
            return new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                area = 0,
                size = collider.size,
                transform = collider.transform.localToWorldMatrix * Matrix4x4.Translate(collider.center)
            };
        }

        private void OnDestroy()
        {
            if (instance.valid) instance.Remove();
            if (data) Destroy(data);
        }
    }
}
