using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    public sealed class MonsterSixVariantsTestModelImporter : AssetPostprocessor
    {
        private const string TestModelFolder =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Models/";

        // Rigid source weights tear these meshes at the joints; FacilityStalker and BigEyes already deform cleanly.
        // Monster_TwistedHead_WeightFix_Rigged.fbx is split and joint-smoothed in Blender and must not be smoothed
        // here: the smoother welds vertices by position, which would rejoin the arm and body surfaces along the cut.
        private static readonly string[] _smoothedModels =
        {
            "Monster_LongNeck.fbx",
            "Monster_LongNeck_WeightFix.fbx",
            "Monster_OfficeGirl.fbx",
            "Monster_SpiderCrab.fbx",
            "Monster_TwistedHead_Rigged.fbx",
        };

        // Bump when the weight fix changes so cached imports are redone instead of reported as inconsistent.
        public override uint GetVersion()
        {
            return 10;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (
                !assetPath.StartsWith(TestModelFolder, StringComparison.Ordinal)
                || !_smoothedModels.Any(name => assetPath.EndsWith(name, StringComparison.Ordinal))
            )
            {
                return;
            }

            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                MonsterSixVariantsWeightSmoother.Apply(renderer);
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(TestModelFolder, System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.importBlendShapes = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            if (
                assetPath.EndsWith("Monster_LongNeck.fbx", System.StringComparison.Ordinal)
                || assetPath.EndsWith(
                    "Monster_LongNeck_WeightFix.fbx",
                    System.StringComparison.Ordinal
                )
                || assetPath.EndsWith(
                    "Monster_FacilityStalker.fbx",
                    System.StringComparison.Ordinal
                )
                || assetPath.EndsWith("Monster_OfficeGirl.fbx", System.StringComparison.Ordinal)
                || assetPath.EndsWith("_Rigged.fbx", System.StringComparison.Ordinal)
            )
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            else if (assetPath.EndsWith("Monster_SpiderCrab.fbx", System.StringComparison.Ordinal))
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            else
            {
                importer.animationType = ModelImporterAnimationType.None;
            }
        }
    }
}
