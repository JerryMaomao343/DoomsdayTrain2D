using UnityEngine;
using UnityEditor;

internal static class AttachJokerWaveToEnginePower
{
    [MenuItem("Tools/Attach Joker Wave To Engine Power")]
    private static void Attach()
    {
        var obj = GameObject.Find("NumberText");
        if (obj == null)
        {
            Debug.LogError("NumberText not found.");
            return;
        }

        if (obj.GetComponent<DoomsdayTrain2D.Runtime.UITextJokerWave2D>() == null)
        {
            Undo.AddComponent<DoomsdayTrain2D.Runtime.UITextJokerWave2D>(obj);
            Debug.Log("Attached UITextJokerWave2D to NumberText.");
        }
        else
        {
            Debug.Log("UITextJokerWave2D already present on NumberText.");
        }
    }
}
