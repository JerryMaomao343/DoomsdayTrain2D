using DoomsdayTrain2D.Runtime;
using UnityEditor;
using UnityEngine;

public sealed class TurretMuzzleProfileEditorWindow : EditorWindow
{
    private TurretController2D selectedTurret;

    [MenuItem("Tools/Doomsday Train/Turret Muzzle Profile")]
    private static void Open()
    {
        GetWindow<TurretMuzzleProfileEditorWindow>("Turret Muzzle");
    }

    private void OnGUI()
    {
        selectedTurret = EditorGUILayout.ObjectField("Turret", selectedTurret, typeof(TurretController2D), true) as TurretController2D;
        EditorGUILayout.HelpBox("Muzzle calibration now lives in the TurretController2D Inspector. Select or open the Turret prefab, then use the Prefab Muzzle Calibration section.", MessageType.Info);

        using (new EditorGUI.DisabledScope(selectedTurret == null))
        {
            if (GUILayout.Button("Select Turret"))
            {
                Selection.activeObject = selectedTurret;
                EditorGUIUtility.PingObject(selectedTurret);
            }
        }
    }
}
