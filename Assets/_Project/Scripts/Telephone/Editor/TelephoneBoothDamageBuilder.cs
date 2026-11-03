using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FactoryEscape.Telephone.Editor
{
    public static class TelephoneBoothDamageBuilder
    {
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private const string BrokenPath =
            "Assets/_Project/Prefabs/Telephone/TelephoneBoothBroken.prefab";

        [MenuItem("Factory Escape/Telephone/Build Damaged Booth Exterior")]
        public static void Build()
        {
            var booth = PrefabUtility.LoadPrefabContents(BoothPath);
            try
            {
                Configure(booth);
                PrefabUtility.SaveAsPrefabAsset(booth, BoothPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(booth);
            }
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(BoothPath);
                var broken = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                PrefabUtility.UnpackPrefabInstance(
                    broken,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                var visual = broken.GetComponent<TelephoneRepairVisual>();
                var data = new SerializedObject(visual);
                data.FindProperty("_damaged").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
                // The retained art prefab has no call, mission, audio or network behaviour.
                foreach (
                    var script in broken
                        .GetComponentsInChildren<MonoBehaviour>(true)
                        .Where(s => s != visual)
                        .OrderBy(s => s is NetworkObject ? 1 : 0)
                )
                {
                    Object.DestroyImmediate(script);
                }
                foreach (var filter in broken.GetComponentsInChildren<AudioLowPassFilter>(true))
                {
                    Object.DestroyImmediate(filter);
                }
                foreach (
                    var audio in broken
                        .GetComponentsInChildren<AudioBehaviour>(true)
                        .OrderBy(a => a is AudioSource ? 1 : 0)
                )
                {
                    Object.DestroyImmediate(audio);
                }
                foreach (var light in broken.GetComponentsInChildren<Light>(true))
                {
                    light.enabled = false;
                }
                var intact = data.FindProperty("_intactGlass");
                for (int i = 0; i < intact.arraySize; i++)
                {
                    ((Renderer)intact.GetArrayElementAtIndex(i).objectReferenceValue).enabled =
                        false;
                }
                var damaged = data.FindProperty("_damagedGlass");
                for (int i = 0; i < damaged.arraySize; i++)
                {
                    ((GameObject)damaged.GetArrayElementAtIndex(i).objectReferenceValue).SetActive(
                        true
                    );
                }
                broken.name = "TelephoneBoothBroken";
                PrefabUtility.SaveAsPrefabAsset(broken, BrokenPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Configure(GameObject booth)
        {
            var sign = booth
                .GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "SignLightbox");
            var hinge = sign.parent;
            if (hinge.name != "RepairSignHinge")
            {
                hinge = new GameObject("RepairSignHinge").transform;
                hinge.SetParent(sign.parent, false);
                hinge.localPosition = new Vector3(-0.45f, 2.43f, 0.49f);
                sign.SetParent(hinge, true);
            }
            foreach (var child in hinge.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.isStatic = false;
            }
            var visual = booth.GetComponent<TelephoneRepairVisual>();
            if (visual == null)
            {
                visual = booth.AddComponent<TelephoneRepairVisual>();
            }
            var data = new SerializedObject(visual);
            data.FindProperty("_damaged").boolValue = false;
            data.FindProperty("_signPivot").objectReferenceValue = hinge;
            var surfaces = sign.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r =>
                    r.sharedMaterial.HasProperty("baseColorFactor")
                    || r.sharedMaterial.HasProperty("_BaseColor")
                )
                .ToArray();
            var signSurfaces = data.FindProperty("_signSurfaces");
            signSurfaces.arraySize = surfaces.Length;
            for (int i = 0; i < surfaces.Length; i++)
            {
                signSurfaces.GetArrayElementAtIndex(i).objectReferenceValue = surfaces[i];
            }
            var lamps = sign.GetComponentsInChildren<Light>(true);
            var signLights = data.FindProperty("_signLights");
            signLights.arraySize = lamps.Length;
            for (int i = 0; i < lamps.Length; i++)
            {
                signLights.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
            }
            var interior = booth.transform.Find("InteriorLighting");
            var lights = interior.GetComponentsInChildren<Light>(true);
            var interiorLights = data.FindProperty("_interiorLights");
            interiorLights.arraySize = lights.Length;
            for (int i = 0; i < lights.Length; i++)
            {
                interiorLights.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
            }
            var bulbs = interior
                .GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterial.GetColor("_EmissionColor").maxColorComponent > 0f)
                .ToArray();
            var interiorBulbs = data.FindProperty("_interiorBulbs");
            interiorBulbs.arraySize = bulbs.Length;
            for (int i = 0; i < bulbs.Length; i++)
            {
                interiorBulbs.GetArrayElementAtIndex(i).objectReferenceValue = bulbs[i];
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            TelephoneGlassDamageBuilder.Configure(booth);
        }
    }
}
