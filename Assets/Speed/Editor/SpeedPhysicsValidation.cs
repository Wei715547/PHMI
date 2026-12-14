using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedGame.Editor
{
    public static class SpeedPhysicsValidation
    {
        [MenuItem("Tools/Speed/Validate Driving Physics %&t")]
        public static void Validate()
        {
            if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "Speed")
            {
                Debug.LogWarning("Run Speed before validating driving physics.");
                return;
            }
            var car = UnityEngine.Object.FindObjectOfType<SpeedCarController>();
            if (!car) throw new InvalidOperationException("Missing player car.");
            var body = car.GetComponent<Rigidbody>();
            var position = body.position;
            var rotation = body.rotation;
            var velocity = body.velocity;
            var angularVelocity = body.angularVelocity;
            var mode = Physics.simulationMode;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var throttle = typeof(SpeedCarController).GetField("throttle", flags);
            var steer = typeof(SpeedCarController).GetField("steer", flags);
            var brake = typeof(SpeedCarController).GetField("handbrake", flags);
            var step = typeof(SpeedCarController).GetMethod("FixedUpdate", flags);
            void Simulate(float gas, float turn, bool stop, int frames)
            {
                throttle.SetValue(car, gas);
                steer.SetValue(car, turn);
                brake.SetValue(car, stop);
                for (int i = 0; i < frames; i++)
                {
                    step.Invoke(car, null);
                    Physics.Simulate(Time.fixedDeltaTime);
                }
            }
            void Require(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException(message);
            }
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                body.position = new Vector3(0, 0.08f, 0);
                body.rotation = Quaternion.identity;
                body.velocity = body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                Simulate(0, 0, false, 50);
                Require(Mathf.Abs(body.position.y) < 0.1f, "Car must rest on ground.");
                Simulate(1, 0, false, 100);
                Require(body.velocity.z > 10 && body.position.z > 5, "W must accelerate forward.");
                float forward = body.velocity.z;
                Simulate(0, 1, false, 30);
                Require(body.angularVelocity.y > 0.2f, "D must turn right while moving.");
                Simulate(0, 0, true, 150);
                Require(body.velocity.magnitude < 0.2f, "Space must stop the car.");
                Simulate(-1, 0, false, 150);
                Require(Vector3.Dot(body.velocity, car.transform.forward) < -3, "S must reverse after stopping.");
                Simulate(-1, 1, false, 30);
                Require(body.angularVelocity.y < -0.2f, "Reverse steering must reverse yaw.");
                body.position = new Vector3(0, 10, 0);
                body.velocity = body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                Simulate(1, 1, false, 10);
                Require(new Vector2(body.velocity.x, body.velocity.z).magnitude < 0.01f, "No engine acceleration in the air.");
                Debug.Log("Speed physics validation PASS: ground contact, W acceleration (" + forward.ToString("F1") + " m/s), steering, braking, reverse, reverse steering, airborne control.");
            }
            finally
            {
                body.position = position;
                body.rotation = rotation;
                body.velocity = velocity;
                body.angularVelocity = angularVelocity;
                throttle.SetValue(car, 0f);
                steer.SetValue(car, 0f);
                brake.SetValue(car, false);
                Physics.simulationMode = mode;
                Physics.SyncTransforms();
            }
        }
    }
}
