using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public sealed class GroundReliefImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            bool relief = assetPath.StartsWith("Assets/Resources/GroundRelief/") &&
                assetPath.EndsWith("_relief.obj");
            bool soil = assetPath.StartsWith("Assets/Resources/SoilAggregates/") &&
                assetPath.EndsWith(".obj");
            if (!relief && !soil) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.importTangents = soil ? ModelImporterTangents.None : ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }
    }
}
