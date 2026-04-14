using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TrainObservationAudioSystem))]
public sealed class TrainObservationAudioSystemEditor : Editor
{
    private SerializedProperty trainControllerProperty;
    private SerializedProperty sourceRefreshIntervalProperty;
    private SerializedProperty volumeLerpSpeedProperty;
    private SerializedProperty lowPassLerpSpeedProperty;
    private SerializedProperty observedExteriorVolumeMultiplierProperty;
    private SerializedProperty observedExteriorLowPassCutoffProperty;
    private SerializedProperty defaultExteriorLowPassCutoffProperty;
    private SerializedProperty audioSourceSettingsProperty;

    private void OnEnable()
    {
        trainControllerProperty = serializedObject.FindProperty("trainController");
        sourceRefreshIntervalProperty = serializedObject.FindProperty("sourceRefreshInterval");
        volumeLerpSpeedProperty = serializedObject.FindProperty("volumeLerpSpeed");
        lowPassLerpSpeedProperty = serializedObject.FindProperty("lowPassLerpSpeed");
        observedExteriorVolumeMultiplierProperty = serializedObject.FindProperty("observedExteriorVolumeMultiplier");
        observedExteriorLowPassCutoffProperty = serializedObject.FindProperty("observedExteriorLowPassCutoff");
        defaultExteriorLowPassCutoffProperty = serializedObject.FindProperty("defaultExteriorLowPassCutoff");
        audioSourceSettingsProperty = serializedObject.FindProperty("audioSourceSettings");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(trainControllerProperty);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Refresh", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(sourceRefreshIntervalProperty);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Transition", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(volumeLerpSpeedProperty);
        EditorGUILayout.PropertyField(lowPassLerpSpeedProperty);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Observe Exterior", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(observedExteriorVolumeMultiplierProperty);
        EditorGUILayout.PropertyField(observedExteriorLowPassCutoffProperty);
        EditorGUILayout.PropertyField(defaultExteriorLowPassCutoffProperty);

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh Audio Sources"))
        {
            foreach (Object targetObject in targets)
            {
                TrainObservationAudioSystem system = (TrainObservationAudioSystem)targetObject;
                Undo.RecordObject(system, "Refresh Audio Source Settings");
                system.RefreshAudioSourceSettings();
                EditorUtility.SetDirty(system);
            }

            serializedObject.Update();
        }

        if (GUILayout.Button("Reset Multipliers"))
        {
            foreach (Object targetObject in targets)
            {
                TrainObservationAudioSystem system = (TrainObservationAudioSystem)targetObject;
                Undo.RecordObject(system, "Reset Audio Multipliers");
                system.ResetAllAudioSourceMultipliers();
                EditorUtility.SetDirty(system);
            }

            serializedObject.Update();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Audio Source Multipliers", EditorStyles.boldLabel);

        if (audioSourceSettingsProperty.arraySize == 0)
        {
            EditorGUILayout.HelpBox("No tracked audio sources yet. Click 'Refresh Audio Sources' to populate the list from the current scene.", MessageType.Info);
        }
        else
        {
            for (int i = 0; i < audioSourceSettingsProperty.arraySize; i++)
            {
                SerializedProperty element = audioSourceSettingsProperty.GetArrayElementAtIndex(i);
                SerializedProperty displayName = element.FindPropertyRelative("displayName");
                SerializedProperty category = element.FindPropertyRelative("category");
                SerializedProperty path = element.FindPropertyRelative("path");
                SerializedProperty volumeMultiplier = element.FindPropertyRelative("volumeMultiplier");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.LabelField(displayName.stringValue, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(category.stringValue, EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(path.stringValue, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Slider(volumeMultiplier, 0.1f, 10f, new GUIContent("Volume Multiplier"));
                EditorGUILayout.EndVertical();
            }
        }

        serializedObject.ApplyModifiedProperties();
    }
}
