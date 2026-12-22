using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public sealed class PlanetMeadow : MonoBehaviour
{
    public Material meadow;
    public Material scenery;
    [Range(2000, 40000)] public int tufts = 20000;
    [Range(0, 1000)] public int flowers = 260;
    [Range(0, 0.25f)] public float windStrength = .105f;
    [Range(0, 3)] public float windSpeed = 1;
    public float spinDegrees = 3;

    Mesh grass, daisy, landscape;
    PlanetGroves groves;
    sealed class Batch
    {
        public readonly Matrix4x4[] matrices;
        public Bounds roots;
        public Batch(int count) { matrices = new Matrix4x4[count]; }
    }

    Batch[] blades, blooms;

    int grassCount, flowerCount;
    MaterialPropertyBlock properties;

    void OnEnable()
    {
        groves = new PlanetGroves();
        landscape = groves.Build();
        grass = BuildMesh(false);
        daisy = BuildMesh(true);
        properties = new MaterialPropertyBlock();
        blades = blooms = null;
    }

    void OnDisable()
    {
        if (Application.isPlaying) { Destroy(grass); Destroy(daisy); Destroy(landscape); }
        else { DestroyImmediate(grass); DestroyImmediate(daisy); DestroyImmediate(landscape); }
    }

    [System.NonSerialized] public Transform walker;
    internal Vector4? ragdollContact;
    internal Vector4 targetContact;
    GameObject surface;
    int surfaceUsers;
    internal Vector3 Slide(Vector3 normal, Vector3 delta, float footHeight) => groves.Slide(normal, delta, footHeight);
    internal float RockHeight(Vector3 normal) => groves?.RockHeight(normal) ?? 0f;

    // Both cats can be in physics mode at the same time.
    internal void AcquirePhysicsSurface()
    {
        if (++surfaceUsers > 1) return;
        surface = new GameObject("Ragdoll surface") { layer = gameObject.layer };
        surface.transform.SetParent(transform, false);
        surface.AddComponent<SphereCollider>().radius = 3f;
        groves.AddColliders(surface);
    }

    internal void ReleasePhysicsSurface()
    {
        if (--surfaceUsers > 0) return;
        surface.SetActive(false);
        Destroy(surface);
        surface = null;
    }

    internal Vector3 StandDirection(Vector3 worldNormal)
    {
        var local = transform.InverseTransformDirection(worldNormal).normalized;
        return transform.TransformDirection(groves.StandDirection(local));
    }

    void Update()
    {
        if (!walker && Application.IsPlaying(gameObject))
            transform.Rotate(Vector3.up, spinDegrees * Time.deltaTime);
        Draw(Time.time);
    }

    public void Draw(float time)
    {
        if (!meadow || !SystemInfo.supportsInstancing) return;
        // Keep placement in local space and rotate the whole globe in the shader.
        if (blades == null || grassCount != tufts) blades = Scatter(grassCount = tufts);
        if (blooms == null || flowerCount != flowers) blooms = Scatter(flowerCount = flowers, true);
        Vector4 feet = walker ? walker.position : Vector3.zero;
        feet.w = 0;
        properties.SetVector("_Walker", ragdollContact ?? feet);
        properties.SetVector("_TargetContact", targetContact);
        properties.SetMatrix("_Globe", transform.localToWorldMatrix);
        properties.SetFloat("_Strength", windStrength);
        properties.SetFloat("_WindTime", time * windSpeed);
        // Scenery writes depth before Mallow's stripes. Grass and flowers draw after the coat.
        Graphics.DrawMesh(landscape, transform.localToWorldMatrix, scenery ? scenery : meadow, gameObject.layer,
            null, 0, properties, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
        Submit(grass, blades);
        Submit(daisy, blooms);
    }

    void Submit(Mesh mesh, Batch[] batches)
    {
        var globe = transform.localToWorldMatrix;
        var draw = new RenderParams(meadow)
        {
            layer = gameObject.layer,
            matProps = properties,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            lightProbeUsage = LightProbeUsage.Off
        };
        foreach (var batch in batches)
        {
            // The instance matrices are globe-local. Match the shader's _Globe
            // transform before frustum culling, including blade height and wind.
            var e = batch.roots.extents + Vector3.one * .4f;
            var extent = Abs(globe.MultiplyVector(Vector3.right * e.x))
                       + Abs(globe.MultiplyVector(Vector3.up * e.y))
                       + Abs(globe.MultiplyVector(Vector3.forward * e.z))
                       + Vector3.one * (windStrength * 1.6f);
            draw.worldBounds = new Bounds(globe.MultiplyPoint3x4(batch.roots.center), 2 * extent);
            Graphics.RenderMeshInstanced(draw, mesh, 0, batch.matrices);
        }
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    Batch[] Scatter(int count, bool jitter = false)
    {
        var random = new System.Random(123 + count);
        float Rand() => (float)random.NextDouble();
        var batches = new Batch[(count + 1022) / 1023];
        for (int i = 0; i < count; i++)
        {
            if (i % 1023 == 0) batches[i / 1023] = new Batch(Mathf.Min(1023, count - i));
            float y = 1 - 2 * (i + .5f) / count;
            float r = Mathf.Sqrt(1 - y*y);
            float a = i * 2.39996323f;
            var n = new Vector3(r*Mathf.Cos(a), y, r*Mathf.Sin(a));
            if (jitter) n = (n + new Vector3(Rand()-.5f, Rand()-.5f, Rand()-.5f)*.14f).normalized;
            var rot = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, Rand()*360, 0);
            var batch = batches[i / 1023];
            var root = n * 2.987f;
            if (i % 1023 == 0) batch.roots = new Bounds(root, Vector3.zero);
            else batch.roots.Encapsulate(root);
            batch.matrices[i % 1023] = Matrix4x4.TRS(root, rot,
                new Vector3(1, (.77f + Rand()*.46f)*groves.Exposure(n), 1));
        }
        return batches;
    }

    static Mesh BuildMesh(bool flower)
    {
        var vertices = new List<Vector3>();
        var data = new List<Vector2>();
        var indices = new List<int>();
        void Add(Vector3 p, float bend, float kind)
        {
            vertices.Add(p);
            data.Add(new Vector2(bend, kind));
        }
        var random = new System.Random(87);
        float Rand() => (float)random.NextDouble();
        for (int i = 0; i < (flower ? 2 : 10); i++)
        {
            var q = Quaternion.Euler(0, flower ? 90*i : Rand()*360, 0);
            var root = flower ? Vector3.zero : Quaternion.Euler(0, i*137.5f, 0)*Vector3.right*.016f*Mathf.Sqrt(i);
            float h = flower ? .28f : .12f + Rand()*.105f;
            var w = q * Vector3.right * (flower ? .011f : .012f);
            var lean = flower ? Vector3.zero : q * Vector3.forward * (.03f + Rand()*.055f);
            var mid = root + Vector3.up*h*.6f + lean*.28f;
            int j = vertices.Count;
            Add(root-w,0,0); Add(root+w,0,0);
            Add(mid-w*.75f,.6f,0); Add(mid+w*.75f,.6f,0);
            Add(root+Vector3.up*h+lean,1,0);
            if (flower)
            {
                Add(Vector3.up*h-w*.58f,1,0);
                Add(Vector3.up*h+w*.58f,1,0);
                indices.AddRange(new[]{j+2,j+5,j+6,j+2,j+3,j+6});
            }
            indices.AddRange(new[]{j,j+1,j+2,j+2,j+1,j+3,j+2,j+3,j+4});
        }
        if (flower)
        {
            var center = Vector3.up*.278f;
            for (int i=0; i<6; i++)
            {
                var q = Quaternion.Euler(0,60*i,0);
                var tip = center + q*new Vector3(0,.019f,.056f);
                var side = q*Vector3.right*.021f;
                int j = vertices.Count;
                Add(center,1,1); Add(tip-side,1,1); Add(tip+q*Vector3.forward*.018f,1,1); Add(tip+side,1,1);
                Add(center+Vector3.up*.024f,1,2);
                Add(center+q*Vector3.forward*.024f,1,2);
                Add(center+Quaternion.Euler(0,60,0)*q*Vector3.forward*.024f,1,2);
                indices.AddRange(new[]{j,j+1,j+2,j,j+2,j+3,j+4,j+5,j+6});
            }
        }
        var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,data);
        mesh.SetTriangles(indices,0);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one*1.2f);
        return mesh;
    }
}
