using System.Collections.Generic;
using UnityEngine;

namespace SpeedGame
{
    public sealed class SpeedStadium : MonoBehaviour
    {
        const float Radius = 48, HalfStraight = 60;
        const int Straight = 40, Bend = 64, Half = Straight + Bend;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] faces = new List<int>[8];
        readonly Material[] paints = new Material[8];
        Mesh stadium;

        // Start on the right straight at x = 0, heading towards +Z.
        static Vector3 Point(int index, float lateral, float height)
        {
            int i = index % Half;
            float sign = index < Half ? 1 : -1;
            float r = Radius + lateral;
            float angle = Mathf.Max(0, i - Straight) * Mathf.PI / Bend;
            float z = i < Straight ? HalfStraight * (2f * i / Straight - 1)
                : HalfStraight + r * Mathf.Sin(angle);
            return new Vector3(sign * r * Mathf.Cos(angle) - Radius, height, sign * z);
        }

        void Quad(int color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            var t = faces[color];
            t.Add(n); t.Add(n + 1); t.Add(n + 2);
            t.Add(n); t.Add(n + 2); t.Add(n + 3);
        }

        void Band(int i, int color, float x, float y, float endX, float endY)
        {
            int next = (i + 1) % (2 * Half);
            Quad(color, Point(i, x, y), Point(next, x, y),
                Point(next, endX, endY), Point(i, endX, endY));
        }

        void Start()
        {
            string[] colors = { "388353", "B84832", "FFF6E1", "919BA6", "18365D", "338ED0", "EDAC37", "263342" };
            var source = GetComponent<Renderer>().sharedMaterial;
            for (int j = 0; j < paints.Length; j++)
            {
                faces[j] = new List<int>();
                ColorUtility.TryParseHtmlString("#" + colors[j], out var color);
                paints[j] = new Material(source);
                paints[j].SetTexture("_BaseMap", null);
                paints[j].SetColor("_BaseColor", color);
            }

            var arena = new GameObject("Oval Track and Grandstands");
            arena.transform.SetParent(transform, true);
            for (int i = 0; i < 2 * Half; i++)
            {
                Band(i, 0, -Radius, .01f, -9, .01f);
                Band(i, 1, -9, .015f, 9, .015f);
                Band(i, 0, 9, .01f, 14, .01f);
                for (int lane = -7; lane <= 7; lane += 2)
                    Band(i, 2, lane - .045f, .03f, lane + .045f, .03f);
                Band(i, i % 2 == 0 ? 2 : 1, -9, .03f, -8.65f, .03f);
                Band(i, i % 2 == 0 ? 1 : 2, 8.65f, .03f, 9, .03f);

                Band(i, 7, 14, 0, 14, 1.1f);
                Band(i, 2, 14, 1.1f, 15, 1.1f);
                Vector3 a = Point(i, 14.25f, .55f);
                Vector3 b = Point((i + 1) % (2 * Half), 14.25f, .55f);
                var wall = new GameObject("Barrier");
                wall.transform.SetParent(arena.transform, false);
                wall.transform.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
                wall.AddComponent<BoxCollider>().size = new Vector3(.5f, 1.1f, (b - a).magnitude + .08f);

                for (int row = 0; row < 14; row++)
                {
                    float x = 15 + row * 1.15f, y = 1.1f + row * .62f;
                    int seat = i % 13 == 0 ? 3 : (i / 13 + row / 5) % 3 + 4;
                    Band(i, seat, x, y, x, y + .62f);
                    Band(i, seat, x, y + .62f, x + 1.15f, y + .62f);
                }
                Band(i, 7, 31.1f, 9.78f, 31.1f, 10.6f);
                Band(i, 2, 31.1f, 10.6f, 31.5f, 10.6f);
                Band(i, 3, 31.5f, 10.6f, 31.5f, 0);
            }
            for (int k = 0; k < 32; k++)
                for (int j = 0; j < 2; j++)
                {
                    Vector3 p = new Vector3(k * .5f - 8, .04f, 5 + j * .5f);
                    Vector3 f = Vector3.forward * .5f, r = Vector3.right * .5f;
                    Quad((k + j) % 2 == 0 ? 2 : 7, p, p + f, p + f + r, p + r);
                }
            stadium = new Mesh { name = "Stadium" };
            stadium.SetVertices(vertices);
            stadium.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) stadium.SetTriangles(faces[i], i);
            stadium.RecalculateNormals();
            arena.AddComponent<MeshFilter>().sharedMesh = stadium;
            arena.AddComponent<MeshRenderer>().sharedMaterials = paints;
        }

        void OnDestroy()
        {
            if (stadium) Destroy(stadium);
            foreach (var paint in paints) if (paint) Destroy(paint);
        }
    }
}
