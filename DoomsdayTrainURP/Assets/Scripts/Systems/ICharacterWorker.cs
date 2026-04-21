using UnityEngine;

public interface ICharacterWorker
{
    Transform Transform { get; }
    void OnWorkCompleted(Equipment equipment);
}
