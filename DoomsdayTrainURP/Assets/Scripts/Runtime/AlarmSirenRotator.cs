using UnityEngine;

public class AlarmSirenRotator : MonoBehaviour
{
    [SerializeField] private Transform sirenModel;
    [SerializeField] private float rotationSpeed = 180f;

    private void Update()
    {
        if (sirenModel == null || Mathf.Approximately(rotationSpeed, 0f))
        {
            return;
        }

        float angle = rotationSpeed * Time.deltaTime;
        sirenModel.Rotate(Vector3.up, angle, Space.World);
    }
}
