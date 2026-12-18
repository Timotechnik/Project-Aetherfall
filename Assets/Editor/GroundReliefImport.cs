using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public sealed class GroundReliefImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/GroundRelief/") ||
                !assetPath.EndsWith("_relief.obj")) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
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
