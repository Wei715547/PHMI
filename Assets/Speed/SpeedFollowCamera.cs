using UnityEngine;

namespace SpeedGame
{
    public sealed class SpeedFollowCamera : MonoBehaviour
    {
        public Transform target;
        [SerializeField] Vector3 offset = new Vector3(0, 4.5f, -8);
        [SerializeField] float smoothness = 7;
        bool initialized;
        bool cockpit;
        Camera view;
        float chaseClip, chaseFov;
        Vector3 eye;
        [SerializeField] Vector3 eyeFromWheel = new Vector3(0, 0.33f, -0.47f);

        void Start()
        {
            view = GetComponent<Camera>();
            chaseClip = view.nearClipPlane;
            chaseFov = view.fieldOfView;
            eye = new Vector3(-0.36f, 1.16f, 0.08f);
            if (!target) return;
            foreach (var part in target.GetComponentsInChildren<MeshFilter>())
            {
                if (part.name != "SteeringWheel" || !part.sharedMesh) continue;
                // The interior meshes share a pivot, so use the wheel's mesh center.
                Vector3 wheel = part.transform.TransformPoint(part.sharedMesh.bounds.center);
                eye = target.InverseTransformPoint(wheel) + eyeFromWheel;
                break;
            }
        }

        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.C)) return;
            cockpit = !cockpit;
            initialized = false;
            view.nearClipPlane = cockpit ? 0.035f : chaseClip;
            view.fieldOfView = cockpit ? 76 : chaseFov;
        }

        void LateUpdate()
        {
            if (!target) return;
            if (cockpit)
            {
                transform.SetPositionAndRotation(target.TransformPoint(eye),
                    target.rotation * Quaternion.Euler(6, 0, 0));
                return;
            }
            Vector3 desired = target.TransformPoint(offset);
            float blend = 1 - Mathf.Exp(-smoothness * Time.deltaTime);
            if (!initialized || Vector3.Distance(transform.position, desired) > 40)
            {
                transform.position = desired;
                initialized = true;
            }
            else transform.position = Vector3.Lerp(transform.position, desired, blend);
            transform.LookAt(target.position + Vector3.up + target.forward * 3);
        }
    }
}
