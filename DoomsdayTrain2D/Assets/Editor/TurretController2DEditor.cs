using DoomsdayTrain2D.Runtime;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TurretController2D))]
public sealed class TurretController2DEditor : Editor
{
    private SerializedProperty firePointProperty;
    private SerializedProperty muzzleProfileProperty;
    private SerializedProperty turretRendererProperty;
    private int frameIndex;

    private void OnEnable()
    {
        firePointProperty = serializedObject.FindProperty("firePoint");
        muzzleProfileProperty = serializedObject.FindProperty("muzzleProfile");
        turretRendererProperty = serializedObject.FindProperty("turretRenderer");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawDefaultInspector();

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Prefab Muzzle Calibration", EditorStyles.boldLabel);

        TurretMuzzleProfile2D profile = muzzleProfileProperty.objectReferenceValue as TurretMuzzleProfile2D;
        SpriteRenderer turretRenderer = turretRendererProperty.objectReferenceValue as SpriteRenderer;
        Transform firePoint = firePointProperty.objectReferenceValue as Transform;

        if (profile == null || profile.FrameCount == 0)
        {
            EditorGUILayout.HelpBox("Assign a TurretMuzzleProfile2D first.", MessageType.Warning);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        if (turretRenderer == null || firePoint == null)
        {
            EditorGUILayout.HelpBox("Assign Turret Renderer and Fire Point first.", MessageType.Warning);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        frameIndex = EditorGUILayout.IntSlider("Frame", frameIndex, 0, profile.FrameCount - 1);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Previous"))
            {
                frameIndex = Mathf.Max(0, frameIndex - 1);
                LoadFrame(profile, turretRenderer, firePoint);
            }

            if (GUILayout.Button("Next"))
            {
                frameIndex = Mathf.Min(profile.FrameCount - 1, frameIndex + 1);
                LoadFrame(profile, turretRenderer, firePoint);
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Load Frame"))
            {
                LoadFrame(profile, turretRenderer, firePoint);
            }

            if (GUILayout.Button("Save FirePoint To Frame"))
            {
                SaveFrame(profile, turretRenderer, firePoint);
            }
        }

        if (GUILayout.Button("Save FirePoint And Go Next"))
        {
            SaveFrame(profile, turretRenderer, firePoint);
            frameIndex = Mathf.Min(profile.FrameCount - 1, frameIndex + 1);
            LoadFrame(profile, turretRenderer, firePoint);
        }

        TurretMuzzleProfile2D.Frame frame = profile.GetFrame(frameIndex);
        EditorGUILayout.LabelField("Saved Muzzle", frame.muzzleLocalPosition.ToString("F3"));
        EditorGUILayout.LabelField("Saved Fire Angle", frame.fireAngle.ToString("F1"));
        EditorGUILayout.HelpBox("Simple workflow: open Turret.prefab, choose a frame, Load Frame, drag the cyan handle in Scene view onto the barrel, then Save FirePoint To Frame.", MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        serializedObject.Update();

        TurretMuzzleProfile2D profile = muzzleProfileProperty.objectReferenceValue as TurretMuzzleProfile2D;
        Transform firePoint = firePointProperty.objectReferenceValue as Transform;
        if (profile == null || profile.FrameCount == 0 || firePoint == null)
        {
            serializedObject.ApplyModifiedProperties();
            return;
        }

        TurretMuzzleProfile2D.Frame frame = profile.GetFrame(frameIndex);
        float fireAngle = frame.fireAngle;
        Vector3 start = firePoint.position;
        Vector3 end = start + new Vector3(Mathf.Cos(fireAngle * Mathf.Deg2Rad), Mathf.Sin(fireAngle * Mathf.Deg2Rad), 0f) * 0.8f;
        float handleSize = HandleUtility.GetHandleSize(start) * 0.12f;

        EditorGUI.BeginChangeCheck();
        Handles.color = Color.cyan;
        var fmh_112_13_639130578368980801 = Quaternion.identity; Vector3 newPosition = Handles.FreeMoveHandle(
            start,
            handleSize,
            Vector3.zero,
            Handles.SphereHandleCap);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(firePoint, "Move Turret FirePoint");
            firePoint.position = newPosition;
            EditorUtility.SetDirty(firePoint);
            Repaint();
        }

        start = firePoint.position;
        end = start + new Vector3(Mathf.Cos(fireAngle * Mathf.Deg2Rad), Mathf.Sin(fireAngle * Mathf.Deg2Rad), 0f) * 0.8f;

        Handles.color = Color.yellow;
        Handles.DrawLine(start, end);
        EditorGUI.BeginChangeCheck();
        var fmh_133_13_639130578369001055 = Quaternion.identity; Vector3 newDirectionEnd = Handles.FreeMoveHandle(
            end,
            handleSize * 0.75f,
            Vector3.zero,
            Handles.CircleHandleCap);
        if (EditorGUI.EndChangeCheck())
        {
            Vector2 direction = newDirectionEnd - start;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Undo.RecordObject(profile, "Rotate Turret Fire Direction");
                frame.fireAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                profile.SetFrame(frameIndex, frame);
                firePoint.rotation = Quaternion.Euler(0f, 0f, frame.fireAngle);
                EditorUtility.SetDirty(profile);
                EditorUtility.SetDirty(firePoint);
                Repaint();
            }
        }

        Handles.color = Color.cyan;
        Handles.DrawWireDisc(start, Vector3.forward, handleSize);
        Handles.Label(start + Vector3.up * handleSize * 1.5f, "FirePoint");

        serializedObject.ApplyModifiedProperties();
    }

    private void LoadFrame(TurretMuzzleProfile2D profile, SpriteRenderer turretRenderer, Transform firePoint)
    {
        TurretController2D turret = (TurretController2D)target;
        TurretMuzzleProfile2D.Frame frame = profile.GetFrame(frameIndex);

        Undo.RecordObject(turretRenderer, "Load Turret Calibration Frame");
        Undo.RecordObject(firePoint, "Load Turret Calibration Frame");

        if (frame.sprite != null)
        {
            turretRenderer.sprite = frame.sprite;
            EditorUtility.SetDirty(turretRenderer);
        }

        firePoint.position = turret.transform.TransformPoint(frame.muzzleLocalPosition);
        firePoint.rotation = Quaternion.Euler(0f, 0f, frame.fireAngle);
        EditorUtility.SetDirty(firePoint);
        SceneView.RepaintAll();
    }

    private void SaveFrame(TurretMuzzleProfile2D profile, SpriteRenderer turretRenderer, Transform firePoint)
    {
        TurretController2D turret = (TurretController2D)target;
        TurretMuzzleProfile2D.Frame frame = profile.GetFrame(frameIndex);

        Undo.RecordObject(profile, "Save Turret Muzzle Frame");
        frame.sprite = turretRenderer.sprite != null ? turretRenderer.sprite : frame.sprite;
        frame.muzzleLocalPosition = turret.transform.InverseTransformPoint(firePoint.position);
        frame.fireAngle = firePoint.eulerAngles.z;
        profile.SetFrame(frameIndex, frame);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
    }
}
