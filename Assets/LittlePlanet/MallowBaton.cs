using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class MallowBaton : MonoBehaviour
{
    Mesh mesh, star;
    Material finish;

    void OnEnable()
    {
        mesh = Build();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        finish = GetComponent<MeshRenderer>().sharedMaterial;
    }

    void OnDisable()
    {
        if (!mesh) return;
        GetComponent<MeshFilter>().sharedMesh = null;
        if (star) Destroy(star);
        if (Application.IsPlaying(gameObject)) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    // Small four-point glints identify the pickup and mark the moment of impact.
    internal void Glint(Camera view, Vector3 point, float radius, float angle)
    {
        if (radius < .002f) return;
        if (!star)
        {
            star = new Mesh { name = "Baton sparkle", hideFlags = HideFlags.HideAndDontSave };
            var v = new Vector3[9];
            var c = new Color[9];
            var indices = new int[24];
            c[0] = new Color(2,2,1);
            for (int i=0; i<8; i++)
            {
                v[i+1] = Quaternion.Euler(0,0,45*i) * Vector3.up * (i%2 == 0 ? 1 : .29f);
                c[i+1] = new Color(2f,.91f,.08f);
                indices[3*i+1] = 1 + (i+1)%8;
                indices[3*i+2] = 1 + i;
            }
            star.vertices = v;
            star.colors = c;
            star.triangles = indices;
            star.RecalculateNormals();
        }
        var rotation = view.transform.rotation * Quaternion.Euler(0,0,angle);
        Graphics.DrawMesh(star, Matrix4x4.TRS(point,rotation,Vector3.one*radius),finish,gameObject.layer,view);
    }

    // The grip is at local zero. The fork opens along +Y in the XY plane.
    public static Mesh Build()
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var indices = new List<int>();
        var blue = new Color(.022f, .31f, .95f);
        var ivory = new Color(.98f, .97f, .93f);

        // Each section is (x, y, radius). Zero-radius endpoints are single
        // vertices so the tip and end cap have no degenerate triangles.
        void Tube(Color color, int sides, Vector3[] path, float x = 0, float y = 0, float yaw = 0)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            int previous = vertices.Count;
            for (int i = 0; i < path.Length; i++)
            {
                var p = path[i];
                var center = new Vector3(x, y, 0) + rotation * new Vector3(p.x, p.y, 0);
                int first = vertices.Count;
                if (p.z == 0)
                {
                    vertices.Add(center);
                    colors.Add(color);
                }
                else
                {
                    Vector2 before = (Vector2)p - (Vector2)path[i - 1];
                    Vector2 after = (Vector2)path[i + 1] - (Vector2)p;
                    var tangent = before.normalized + after.normalized;
                    var side = new Vector3(-tangent.y, tangent.x, 0).normalized;
                    for (int j = 0; j < sides; j++)
                    {
                        float a = 2 * Mathf.PI * j / sides;
                        var radial = side * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a);
                        vertices.Add(center + rotation * radial * p.z);
                        colors.Add(color);
                    }
                }
                if (i == 0) continue;
                for (int j = 0; j < sides; j++)
                {
                    int next = (j + 1) % sides;
                    if (i > 1)
                    {
                        indices.Add(previous + j);
                        indices.Add(previous + next);
                        indices.Add(p.z == 0 ? first : first + j);
                    }
                    if (p.z > 0)
                    {
                        indices.Add(i == 1 ? previous : previous + next);
                        indices.Add(first + next);
                        indices.Add(first + j);
                    }
                }
                previous = first;
            }
        }

        Tube(ivory, 16, new[] {
            new Vector3(0, -.220f, 0), new Vector3(0, -.220f, .014f),
            new Vector3(0, -.219f, .017f), new Vector3(0, -.216f, .018f),
            new Vector3(0, -.114f, .018f), new Vector3(0, -.110f, .020f),
            new Vector3(0, -.103f, .020f), new Vector3(0, -.101f, .018f),
            new Vector3(0, -.101f, 0)
        });
        Tube(blue, 16, new[] {
            new Vector3(0, -.106f, 0), new Vector3(0, -.106f, .0165f),
            new Vector3(0, -.095f, .0165f), new Vector3(0, .342f, .0165f),
            new Vector3(0, .354f, .018f), new Vector3(0, .372f, .026f),
            new Vector3(0, .382f, 0)
        });

        // Sweep both prongs as a continuous U with a rounded shoulder and flared tips.
        var half = new List<Vector3>();
        for (int i = 0; i <= 7; i++)
        {
            float a = i * Mathf.PI / 14;
            half.Add(new Vector3(.073f * Mathf.Sin(a), .448f - .064f * Mathf.Cos(a),
                                 .026f + .004f * Mathf.Cos(a)));
        }
        half.Add(new Vector3(.072f, .488f, .025f));
        half.Add(new Vector3(.073f, .526f, .023f));
        half.Add(new Vector3(.076f, .548f, .022f));
        half.Add(new Vector3(.083f, .568f, .020f));
        half.Add(new Vector3(.095f, .585f, .015f));
        half.Add(new Vector3(.110f, .600f, .008f));
        half.Add(new Vector3(.120f, .610f, 0));
        var fork = new List<Vector3>();
        for (int i = half.Count - 1; i > 0; i--)
            fork.Add(new Vector3(-half[i].x, half[i].y, half[i].z));
        fork.AddRange(half);
        Tube(blue, 16, fork.ToArray());

        var tooth = new[] {
            new Vector3(.013f, 0, 0), new Vector3(.018f, 0, .013f),
            new Vector3(.026f, .001f, .015f), new Vector3(.034f, .003f, .012f),
            new Vector3(.045f, .008f, .005f), new Vector3(.049f, .012f, 0)
        };
        for (int i = 0; i < 3; i++)
        {
            float y = .442f + i * .044f;
            // Opposing rows turn slightly out of plane to keep a readable side profile.
            Tube(ivory, 10, tooth,  .073f, y, 24);
            Tube(ivory, 10, tooth,  .073f, y, 204);
            Tube(ivory, 10, tooth, -.073f, y, 156);
            Tube(ivory, 10, tooth, -.073f, y, -24);
        }

        var mesh = new Mesh { name = "Mallow Baton", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
