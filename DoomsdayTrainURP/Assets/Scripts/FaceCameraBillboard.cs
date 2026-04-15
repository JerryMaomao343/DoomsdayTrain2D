using UnityEngine;

[DisallowMultipleComponent]
public sealed class FaceCameraBillboard : MonoBehaviour
{
    [SerializeField] private bool reverseForward = true;

    private Camera targetCamera;

    private void LateUpdate()
    {
        Camera cameraToUse = ResolveCamera();
        if (cameraToUse == null)
            return;

        Vector3 forward = reverseForward
            ? transform.position - cameraToUse.transform.position
            : cameraToUse.transform.position - transform.position;

        if (forward.sqrMagnitude <= 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    private Camera ResolveCamera()
    {
        if (targetCamera != null && targetCamera.isActiveAndEnabled)
            return targetCamera;

        TrainController trainController = TrainController.Instance;
        if (trainController != null)
        {
            CameraTrainFollow cameraFollow = trainController.GetCamera();
            if (cameraFollow != null)
            {
                Camera renderCamera = cameraFollow.GetRenderCamera();
                if (renderCamera != null && renderCamera.isActiveAndEnabled)
                {
                    targetCamera = renderCamera;
                    return targetCamera;
                }
            }
        }

        if (Camera.main != null && Camera.main.isActiveAndEnabled)
        {
            targetCamera = Camera.main;
            return targetCamera;
        }

        Camera[] cameras = Camera.allCameras;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].isActiveAndEnabled)
            {
                targetCamera = cameras[i];
                return targetCamera;
            }
        }

        return null;
    }
}
