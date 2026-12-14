using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedGame.Editor
{
    public static class SpeedSceneBuilder
    {
        [MenuItem("Tools/Speed/Build Driving Scene %&g")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "Speed") { Debug.LogWarning("Open the Speed scene first."); return; }
            var setup = Object.FindObjectOfType<SpeedSceneSetup>();
            if (!setup) return;
            if (!setup.groundMaterial)
            {
                const string path = "Assets/Speed/DrivingGround.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.SetColor("_BaseColor", new Color(0.24f, 0.28f, 0.3f));
                    material.SetFloat("_Smoothness", 0.1f);
                    AssetDatabase.CreateAsset(material, path);
                }
                setup.groundMaterial = material;
            }
            setup.Build();
            if (setup.car)
            {
                SpeedSceneSetup.NormalizeModel(setup.car.transform, setup.car.transform.Find("Car Model"));
                var settings = new SerializedObject(setup.car);
                settings.FindProperty("rollingResistance").floatValue = 0.12f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            const string gridPath = "Assets/Speed/DrivingGrid.asset";
            var grid = AssetDatabase.LoadAssetAtPath<Texture2D>(gridPath);
            if (!grid)
            {
                grid = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Driving Grid", wrapMode = TextureWrapMode.Repeat };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        grid.SetPixel(x, y, x < 1 || y < 1 ? new Color(0.65f, 0.7f, 0.72f) : Color.white);
                grid.Apply();
                AssetDatabase.CreateAsset(grid, gridPath);
            }
            setup.groundMaterial.SetTexture("_BaseMap", grid);
            setup.groundMaterial.SetTextureScale("_BaseMap", new Vector2(100, 100));
            EditorUtility.SetDirty(setup.groundMaterial);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Speed driving scene built and saved.");
        }
    }
}
