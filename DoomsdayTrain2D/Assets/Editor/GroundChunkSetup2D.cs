using DoomsdayTrain2D.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class GroundChunkSetup2D
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string MainChunkPrefabPath = "Assets/Prefab/Ground/Ground_Grass_Main.prefab";

    [MenuItem("Tools/DoomsdayTrain2D/Setup Ground Chunk Container")]
    private static void SetupGroundChunkContainer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != ScenePath)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        RemoveLegacyGroundLoop();

        GameObject root = GameObject.Find("GroundChunkRoot");
        if (root == null)
        {
            root = new GameObject("GroundChunkRoot");
        }

        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        Transform back = EnsureChunk(root.transform, "Chunk_Back");
        Transform middle = EnsureChunk(root.transform, "Chunk_Middle");
        Transform front = EnsureChunk(root.transform, "Chunk_Front");

        GroundChunkScroller2D scroller = root.GetComponent<GroundChunkScroller2D>();
        if (scroller == null)
        {
            scroller = root.AddComponent<GroundChunkScroller2D>();
        }

        GroundChunkContentController2D content = root.GetComponent<GroundChunkContentController2D>();
        if (content == null)
        {
            content = root.AddComponent<GroundChunkContentController2D>();
        }

        SerializedObject scrollerSo = new(scroller);
        scrollerSo.FindProperty("backChunk").objectReferenceValue = back;
        scrollerSo.FindProperty("middleChunk").objectReferenceValue = middle;
        scrollerSo.FindProperty("frontChunk").objectReferenceValue = front;
        scrollerSo.FindProperty("autoDiscoverChunks").boolValue = true;
        scrollerSo.FindProperty("scrollDirection").vector3Value = new Vector3(0.8660254f, 0.5f, 0f);
        scrollerSo.FindProperty("scrollSpeed").floatValue = 6f;
        scrollerSo.FindProperty("chunkSpacing").floatValue = 100f;
        scrollerSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject contentSo = new(content);
        contentSo.FindProperty("scroller").objectReferenceValue = scroller;
        contentSo.FindProperty("mainChunkPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(MainChunkPrefabPath);
        contentSo.FindProperty("sceneTemplateSource").objectReferenceValue = null;
        contentSo.ApplyModifiedPropertiesWithoutUndo();

        scroller.SnapChunks();

        EditorUtility.SetDirty(root);
        EditorUtility.SetDirty(scroller);
        EditorUtility.SetDirty(content);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void RemoveLegacyGroundLoop()
    {
        GameObject legacyRoot = GameObject.Find("GroundLoop");
        if (legacyRoot != null)
        {
            Object.DestroyImmediate(legacyRoot);
        }

        RemoveIfExists("Ground_Grass_Left");
        RemoveIfExists("Ground_Grass_Center");
        RemoveIfExists("Ground_Grass_Right");
        RemoveIfExists("Ground_Grass_Main");
    }

    private static void RemoveIfExists(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        if (target != null)
        {
            Object.DestroyImmediate(target);
        }
    }

    private static Transform EnsureChunk(Transform parent, string name)
    {
        Transform chunk = parent.Find(name);
        if (chunk == null)
        {
            chunk = new GameObject(name).transform;
            chunk.SetParent(parent, false);
        }

        return chunk;
    }
}
