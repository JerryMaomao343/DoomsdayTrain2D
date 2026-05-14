using DoomsdayTrain2D.Runtime;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UITableBoardPanel2D))]
public sealed class UITableBoardPanel2DEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        if (UnityEngine.GUILayout.Button("Refresh Board"))
        {
            foreach (object targetObject in targets)
            {
                if (targetObject is not UITableBoardPanel2D boardPanel)
                {
                    continue;
                }

                Undo.RecordObject(boardPanel.gameObject, "Refresh UITable Board");
                boardPanel.RefreshBoard();
                EditorUtility.SetDirty(boardPanel);
                EditorUtility.SetDirty(boardPanel.gameObject);
            }
        }
    }
}
