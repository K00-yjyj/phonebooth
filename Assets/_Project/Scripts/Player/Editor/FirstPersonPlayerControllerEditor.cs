using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Player.Editor
{
    [CustomEditor(typeof(FirstPersonPlayerController))]
    public sealed class FirstPersonPlayerControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Runtime stamina values are available in Play mode.",
                    MessageType.Info
                );
                return;
            }

            FirstPersonPlayerController controller = (FirstPersonPlayerController)target;

            EditorGUILayout.LabelField("Runtime Stamina", EditorStyles.boldLabel);

            Rect progressRect = EditorGUILayout.GetControlRect();
            EditorGUI.ProgressBar(
                progressRect,
                controller.StaminaRatio,
                $"{controller.CurrentStamina:F1} / {controller.MaximumStamina:F1}"
            );

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.FloatField("Current Stamina", controller.CurrentStamina);
                EditorGUILayout.FloatField("Maximum Stamina", controller.MaximumStamina);
                EditorGUILayout.FloatField("Stamina Ratio", controller.StaminaRatio);
                EditorGUILayout.Toggle("Is Sprinting", controller.IsSprinting);
            }
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }
    }
}
