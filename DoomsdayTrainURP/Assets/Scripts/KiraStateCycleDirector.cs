using UnityEngine;

public class KiraStateCycleDirector : MonoBehaviour
{
    [SerializeField] private CharacterActionController kiraActionController;

    void Awake()
    {
        if (kiraActionController == null)
            kiraActionController = FindObjectOfType<CharacterActionController>(true);
    }
}
