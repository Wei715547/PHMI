using System.Collections.Generic;
using UnityEngine;

// Local directions and sizes keep each grove attached to the rotating globe.
internal sealed class PlanetGroves
{
    readonly List<Vector3> points = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<Vector2> flags = new List<Vector2>();
    readonly List<Vector4> footprints = new List<Vector4>();
    enum Kind { Pine, Maple, Rocks, Cottage }
    readonly List<(Kind kind, Matrix4x4 pose)> obstacles = new List<(Kind, Matrix4x4)>();
    readonly List<(Vector3 normal, float radius, float height)> stones = new List<(Vector3, float, float)>();
    readonly System.Random random = new System.Random(472);
    Matrix4x4 frame;
    float Sample() => (float)random.NextDouble();

    public Mesh Build()
    {
        Grove(-.62f, .67f, -.45f, 1.03f, true);
        Grove(.77f, .36f, -.54f, .93f, false);
        Grove(-.45f, -.42f, -.79f, .69f, false);
        Grove(.43f, -.8f, -.42f, .71f, true);
        Grove(.17f, .99f, .1f, .62f, false);
        Grove(-.95f, -.21f, .22f, .81f, false);
        Grove(.86f, -.37f, .34f, .89f, true);
        Grove(-.31f, .46f, .83f, .92f, true);
        Grove(.53f, .53f, .72f, .72f, false);
        Grove(-.19f, -.74f, .66f, 1f, false);
        Stones(.28f, -.26f, -.94f);
        Stones(-.8f, .08f, -.6f);
        Stones(.16f, .64f, -.75f);
        Stones(.31f, -.12f, .94f);
        Cottage();
        var mesh = new Mesh { name = "Pocket groves", hideFlags = HideFlags.HideAndDontSave,
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetUVs(0, flags);
        var triangles = new int[points.Count];
        for (int i = 0; i < triangles.Length; ++i) triangles[i] = i;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    // Compress the grass under each canopy. The shader uses the same scale for soft occlusion.
    public float Exposure(Vector3 normal)
    {
        float value = 1;
        foreach (var f in footprints)
        {
            float d = (normal - (Vector3)f).sqrMagnitude * f.w;
            if (d < 1) value = Mathf.Min(value, .24f + .76f * d * (2-d));
        }
        return value;
    }

    // A rounded cap per stone keeps the feet close to the sloping sides.
    public float RockHeight(Vector3 normal)
    {
        float height = 0;
        foreach (var stone in stones)
        {
            float d2 = (normal - stone.normal).sqrMagnitude * 9;
            if (d2 <= stone.radius * stone.radius)
                height = Mathf.Max(height, stone.height - .44f * d2 / stone.radius);
        }
        return height;
    }

    public Vector3 Slide(Vector3 normal, Vector3 delta, float footHeight)
    {
        void Block(Vector3 center, float clearance)
        {
            var offset = (normal - center)*3;
            float distance = offset.magnitude;
            if (distance > clearance + delta.magnitude) return;
            var outward = Vector3.ProjectOnPlane(offset,normal).normalized;
            float inward = -Vector3.Dot(delta,outward);
            if (inward > 0) delta += outward*Mathf.Clamp(clearance+inward-distance,0,inward);
        }
        for (int i = 0; i < footprints.Count; ++i)
        {
            if (obstacles[i].kind == Kind.Rocks) continue;
            var f = footprints[i];
            float radius = 3/Mathf.Sqrt(f.w);
            Block(f, radius > .92f ? .82f : Mathf.Min(.48f, radius*.65f+.12f));
        }
        foreach (var stone in stones)
        {
            float gap = stone.height - footHeight;
            // Clear the top before entering. Once on the cap, allow walking up its slope.
            if (gap > .001f && (normal - stone.normal).sqrMagnitude * 9 > stone.radius * stone.radius)
                Block(stone.normal, stone.radius + Mathf.Min(.09f, gap));
        }
        return delta;
    }

    // Store the placement matrices during mesh generation. Only instantiate the
    // simplified shapes when physics is active, without rerunning the generator.
    public void AddColliders(GameObject surface)
    {
        foreach (var (kind, pose) in obstacles)
        {
            var obj = new GameObject(kind.ToString()) { layer = surface.layer };
            obj.transform.SetParent(surface.transform, false);
            obj.transform.localPosition = pose.GetColumn(3);
            obj.transform.localRotation = pose.rotation;
            obj.transform.localScale = pose.lossyScale;
            if (kind == Kind.Cottage)
            {
                var walls = obj.AddComponent<BoxCollider>();
                walls.center = new Vector3(0, .32f, .02f);
                walls.size = new Vector3(.86f, .69f, .84f);
                var roof = new GameObject("Roof") { layer = surface.layer };
                roof.transform.SetParent(obj.transform, false);
                roof.transform.localPosition = Vector3.up * .57f;
                roof.transform.localRotation = Quaternion.Euler(0, 0, 45);
                roof.AddComponent<BoxCollider>().size = new Vector3(.77f, .77f, 1.02f);
            }
            else if (kind == Kind.Rocks)
            {
                // A rounded cluster keeps tiny limbs from catching between stones.
                var rocks = obj.AddComponent<CapsuleCollider>();
                rocks.direction = 0;
                rocks.center = new Vector3(.035f, .085f, .045f);
                rocks.radius = .24f;
                rocks.height = .74f;
            }
            else
            {
                var trunk = obj.AddComponent<CapsuleCollider>();
                trunk.center = Vector3.up * .39f;
                trunk.radius = .10f;
                trunk.height = 1f;
                bool maple = kind == Kind.Maple;
                var crown = obj.AddComponent<CapsuleCollider>();
                crown.center = Vector3.up * (maple ? 1.13f : .94f);
                crown.radius = maple ? .51f : .28f;
                crown.height = maple ? 1.08f : .98f;
            }
        }
    }

    bool CanStand(Vector3 normal)
    {
        for (int i = 0; i < footprints.Count; ++i)
        {
            var (kind, pose) = obstacles[i];
            float size = pose.lossyScale.x;
            float clearance = kind == Kind.Cottage ? .98f :
                kind == Kind.Rocks ? .43f * size + .19f : .38f * size + .23f;
            if ((normal - (Vector3)footprints[i]).sqrMagnitude * 9 < clearance * clearance)
                return false;
        }
        return true;
    }

    // Search outward on the sphere so a ragdoll resting against a wall or on
    // a canopy recovers on nearby grass, even when several footprints overlap.
    public Vector3 StandDirection(Vector3 normal)
    {
        if (normal == Vector3.zero) normal = Vector3.up;
        if (CanStand(normal)) return normal;
        var axis = Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right;
        var tangent = Vector3.Cross(normal, axis).normalized;
        var side = Vector3.Cross(normal, tangent);
        for (float arc = .015f; arc < Mathf.PI; arc += .015f)
        {
            var center = normal * Mathf.Cos(arc);
            float r = Mathf.Sin(arc);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI / 24;
                var point = center + r * (tangent * Mathf.Cos(a) + side * Mathf.Sin(a));
                if (CanStand(point)) return point.normalized;
            }
        }
        return normal;
    }

    void Place(Vector3 dir, float size, float radius)
    {
        dir.Normalize();
        var rotation = Quaternion.FromToRotation(Vector3.up,dir) * Quaternion.Euler(0,360*Sample(),0);
        frame = Matrix4x4.TRS(dir*2.99f, rotation, Vector3.one*size);
        footprints.Add(new Vector4(dir.x,dir.y,dir.z,9/(radius*radius)));
    }

    void Grove(float x, float y, float z, float size, bool amber)
    {
        var n = new Vector3(x,y,z).normalized;
        var right = Vector3.Cross(n,Vector3.up).normalized;
        Place(n,size,.91f*size);
        if (amber) Maple(); else Pine();
        Place(n+right*.19f*size,size*.68f,.55f*size);
        Pine();
        Place(n-right*.16f*size+Vector3.Cross(right,n)*.09f,size*.54f,.44f*size);
        Pine();
        Place(n-Vector3.Cross(right,n)*.15f*size,size,.43f*size);
        Rocks();
    }

    void Stones(float x,float y,float z)
    {
        Place(new Vector3(x,y,z),.85f,.52f);
        Rocks();
    }

    void Rocks()
    {
        obstacles.Add((Kind.Rocks, frame));
        float scale = frame.lossyScale.x;
        void Stone(Vector3 center, float rx, float ry, float rz, Color tint, int sides)
        {
            Solid(center, rx, ry, rz, tint, sides);
            var top = frame.MultiplyPoint3x4(center + Vector3.up * ry);
            stones.Add((top.normalized, .85f * scale * Mathf.Max(rx, rz), top.magnitude - 3f));
        }
        var slate = new Color(.32f,.42f,.49f);
        Stone(new Vector3(0,.095f,0),.29f,.29f,.23f,slate,7);
        Stone(new Vector3(.25f,.06f,.13f),.18f,.18f,.17f,slate*1.4f,6);
        Stone(new Vector3(-.21f,.07f,.15f),.13f,.15f,.16f,slate*.76f,6);
    }

    void Pine()
    {
        obstacles.Add((Kind.Pine, frame));
        Solid(Vector3.up*.28f,.081f,.42f,.081f,new Color(.28f,.109f,.043f),7);
        var green = Color.Lerp(new Color(.019f,.29f,.22f),new Color(.19f,.51f,.105f),Sample());
        for (int i=0;i<3;i++)
        {
            float radius = .41f-.076f*i;
            Solid(Vector3.up*(.68f+.26f*i),radius,.37f,radius,green*(.74f+.31f*i),10,true);
        }
    }

    void Maple()
    {
        obstacles.Add((Kind.Maple, frame));
        Solid(Vector3.up*.46f,.104f,.61f,.104f,new Color(.32f,.105f,.038f),8);
        for (int i=0;i<6;i++)
        {
            var offset = Quaternion.Euler(0,72*i,0)*Vector3.forward*.285f;
            if (i==5) offset = Vector3.up*.32f;
            var leaf = Color.Lerp(new Color(.97f,.118f,.028f),new Color(1,.57f,.044f),i*.18f);
            Solid(Vector3.up*(.94f+.11f*Sample())+offset,.37f,.395f,.36f,leaf,9);
        }
    }

    void Cottage()
    {
        var up = new Vector3(-.31f,.48f,-.83f).normalized;
        Place(up,1,.93f);
        var front = Vector3.ProjectOnPlane(Vector3.back,up).normalized;
        frame = Matrix4x4.TRS(up*2.96f, Quaternion.LookRotation(front,up)*Quaternion.Euler(0,28,0),Vector3.one);
        obstacles.Add((Kind.Cottage, frame));
        var wood = new Color(.21f,.065f,.026f);
        var cream = new Color(1,.81f,.49f);
        var tile = new Color(.74f,.059f,.019f);
        var glow = new Color(2.5f,1.45f,.23f);
        void Box(float x,float y,float z,float w,float h,float d,Color color,float roll=0)
        {
            var box = frame*Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.Euler(0,0,roll),new Vector3(w,h,d));
            void Face(Vector3 axis,Vector3 right,Vector3 top)
            {
                Vector3 P(float a,float b) => box.MultiplyPoint3x4((axis+a*right+b*top)*.5f);
                Triangle(P(-1,-1),P(1,-1),P(1,1),color);
                Triangle(P(-1,-1),P(1,1),P(-1,1),color);
            }
            var r=Vector3.right;
            var u=Vector3.up;
            var f=Vector3.forward;
            Face(f,r,u); Face(-f,-r,u);
            Face(r,-f,u); Face(-r,f,u);
            Face(u,r,-f); Face(-u,r,f);
        }
        Box(0,.32f,0,.83f,.67f,.76f,cream);
        Box(0,.607f,0,.56f,.56f,.755f,cream,45);
        Box(0,.18f,0,.86f,.2f,.79f,wood);
        Box(0,.395f,.4f,.23f,.49f,.055f,wood);
        Box(0,.49f,.432f,.115f,.118f,.018f,glow);
        Box(0,.135f,.5f,.37f,.12f,.23f,new Color(.39f,.35f,.32f));
        for(int side=-1;side<=1;side+=2)
        {
            Box(.253f*side,.802f,0,.79f,.105f,1.02f,tile,-45*side);
            Box(.253f*side,.762f,.51f,.79f,.062f,.045f,wood,-45*side);
            Box(.26f*side,.47f,.39f,.18f,.2f,.03f,wood);
            Box(.26f*side,.47f,.41f,.13f,.15f,.021f,glow);
            Box(.42f*side,.46f,0,.048f,.23f,.32f,wood);
            Box(.45f*side,.46f,0,.023f,.17f,.24f,glow);
            Box(.47f*side,.46f,0,.023f,.17f,.026f,wood);
        }
        Box(0,1.083f,0,.115f,.109f,1.06f,tile*.73f,45);
        Box(-.246f,.97f,-.18f,.153f,.46f,.16f,cream);
        Box(-.246f,1.2f,-.18f,.19f,.08f,.2f,wood);
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c, Color tint)
    {
        points.Add(a); points.Add(b); points.Add(c);
        for (int i=0;i<3;i++) { colors.Add(tint); flags.Add(new Vector2(0,3)); }
    }

    // Irregular rings share positions. Duplicate triangle corners for flat facets.
    void Solid(Vector3 center,float rx,float ry,float rz,Color tint,int sides,bool cone=false)
    {
        Vector3 Point(float x,float y,float z) =>
            frame.MultiplyPoint3x4(center+new Vector3(rx*x,ry*y,rz*z));
        var last = new Vector3[sides];
        for (int i=0;i<sides;i++) last[i]=Point(0,-1,0);
        int rings = cone ? 2 : 4;
        for (int k=0;k<=rings;k++)
        {
            var ring = new Vector3[sides];
            for (int i=0;i<sides;i++)
            {
                float angle = (i+k*.36f)*2*Mathf.PI/sides;
                float y = cone ? (k==0 ? -.74f : -.49f) : -.78f+.52f*k;
                float r = (cone ? (k==0 ? .79f : 1) : Mathf.Sqrt(1-y*y))*(.88f+.22f*Sample());
                ring[i] = k==rings ? Point(0,1,0) :
                    Point(r*Mathf.Cos(angle),y+.14f*(Sample()-.5f),r*Mathf.Sin(angle));
            }
            for (int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                if(k>0) Triangle(last[i],ring[i],last[j],tint);
                if(k<rings) Triangle(last[j],ring[i],ring[j],tint);
            }
            last=ring;
        }
    }
}
