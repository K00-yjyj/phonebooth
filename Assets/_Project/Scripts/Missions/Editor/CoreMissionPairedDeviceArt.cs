using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Missions.Editor
{
    public static partial class CoreMissionArtBuilder
    {
        internal static void AddPairedValveCabinet(Transform parent)
        {
            var previous = (_root, _beveledBox, _rust, _junction, _steel, _rubber);
            var cabinet = new GameObject("Paired valve service cabinet");
            cabinet.transform.SetParent(parent, false);
            cabinet.transform.localRotation = Quaternion.Euler(0, 180, 0);
            try
            {
                _root = cabinet.transform;
                _beveledBox = AssetDatabase.LoadAssetAtPath<Mesh>(
                    Models + "/Device beveled unit box.asset"
                );
                _rust = AssetDatabase.LoadAssetAtPath<Material>(
                    Materials + "/Feedback rust steel.mat"
                );
                _junction = AssetDatabase.LoadAssetAtPath<Material>(
                    Materials + "/Feedback grey painted steel.mat"
                );
                _steel = AssetDatabase.LoadAssetAtPath<Material>(
                    Materials + "/Feedback worn brass.mat"
                );
                _rubber = AssetDatabase.LoadAssetAtPath<Material>(
                    Materials + "/Feedback control rubber.mat"
                );
                Junction(V(.55f, .57f, .16f), new Vector2(.42f, .80f));
                Box("Cable entry hood", V(.55f, 1.02f, .10f), V(.40f, .10f, .12f), _junction);
                foreach (float x in new[] { .44f, .66f })
                {
                    Rod("Cabinet conduit", V(x, .94f, .08f), V(x, 1.19f, .08f), .025f, _rust);
                }
                BakeStaticGeometry("PairedValveCabinet");
            }
            finally
            {
                (_root, _beveledBox, _rust, _junction, _steel, _rubber) = previous;
            }
        }
    }
}
