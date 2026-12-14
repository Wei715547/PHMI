using UnityEngine;

namespace SpeedGame
{
    public sealed class SpeedSceneSetup : MonoBehaviour
    {
        public GameObject carPrefab;
        public Material groundMaterial;
        public SpeedCarController car;

        void Awake()
        {
            if (!car) Build();
        }

        public void Build()
        {
            if (car || !carPrefab) return;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Driving Ground (500 x 500)";
            ground.transform.position = new Vector3(0, -0.5f, 0);
            ground.transform.localScale = new Vector3(500, 1, 500);
            if (groundMaterial) ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            var root = new GameObject("Player Car");
            var model = Instantiate(carPrefab, root.transform);
            model.name = "Car Model";
            foreach (var child in model.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 0;
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            root.AddComponent<BoxCollider>();
            NormalizeModel(root.transform, model.transform);
            root.AddComponent<Rigidbody>();
            root.transform.position = new Vector3(0, 0.08f, 0);
            car = root.AddComponent<SpeedCarController>();
            var camera = GetComponent<Camera>();
            if (camera)
            {
                var follow = GetComponent<SpeedFollowCamera>();
                if (!follow) follow = gameObject.AddComponent<SpeedFollowCamera>();
                follow.target = root.transform;
                camera.farClipPlane = 800;
                transform.position = new Vector3(0, 4.5f, -8);
                transform.LookAt(root.transform.position + Vector3.up);
            }
        }

        public static void NormalizeModel(Transform root, Transform model)
        {
            model.localPosition = Vector3.zero;
            model.localScale = Vector3.one;
            // This project's car faces -X; driving uses local +Z.
            model.localRotation = Quaternion.Euler(0, 90, 0);
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(root.position, Vector3.zero);
            bool first = true;
            foreach (var renderer in renderers)
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            // Normalize the existing display model to a real-world car length.
            float scale = 4.5f / Mathf.Max(bounds.size.z, 0.01f);
            model.localScale *= scale;
            Vector3 center = bounds.center - root.position;
            model.localPosition = new Vector3(-center.x, -(bounds.min.y - root.position.y), -center.z) * scale;
            var collider = root.GetComponent<BoxCollider>();
            collider.center = new Vector3(0, bounds.size.y * scale * 0.5f, 0);
            collider.size = new Vector3(bounds.size.x * scale, bounds.size.y * scale, 4.5f);
        }
    }
}
