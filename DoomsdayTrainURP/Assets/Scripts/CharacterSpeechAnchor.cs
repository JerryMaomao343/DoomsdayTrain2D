using UnityEngine;

[DisallowMultipleComponent]
public class CharacterSpeechAnchor : MonoBehaviour
{
    private static readonly Vector3 DefaultHeadOffset = new Vector3(0f, 0.28f, 0f);

    [SerializeField] private Transform headTarget;
    [SerializeField] private Vector3 headOffset = new Vector3(0f, 0.28f, 0f);

    public Transform HeadTarget => headTarget;
    public Vector3 HeadOffset => headOffset;

    public static bool TryResolve(Transform source, out Transform resolvedTarget, out Vector3 resolvedOffset)
    {
        resolvedTarget = null;
        resolvedOffset = DefaultHeadOffset;

        if (source == null)
            return false;

        CharacterSpeechAnchor explicitAnchor = source.GetComponent<CharacterSpeechAnchor>();
        if (explicitAnchor != null)
        {
            resolvedTarget = explicitAnchor.headTarget != null
                ? explicitAnchor.headTarget
                : FindDefaultHeadTarget(source);
            resolvedOffset = explicitAnchor.headOffset;
            return resolvedTarget != null;
        }

        resolvedTarget = FindDefaultHeadTarget(source);
        return resolvedTarget != null;
    }

    private static Transform FindDefaultHeadTarget(Transform source)
    {
        if (source == null)
            return null;

        if (IsHeadBone(source.name))
            return source;

        Transform[] transforms = source.GetComponentsInChildren<Transform>(true);
        Transform head = FindByName(transforms, "mixamorig:Head");
        if (head != null)
            return head;

        Transform headTop = FindByName(transforms, "mixamorig:HeadTop_End");
        if (headTop != null)
            return headTop;

        return source;
    }

    private static Transform FindByName(Transform[] transforms, string targetName)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];
            if (candidate != null && candidate.name == targetName)
                return candidate;
        }

        return null;
    }

    private static bool IsHeadBone(string boneName)
    {
        return boneName == "mixamorig:Head" || boneName == "mixamorig:HeadTop_End";
    }
}
