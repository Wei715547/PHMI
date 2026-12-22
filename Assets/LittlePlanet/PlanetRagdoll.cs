using System.Collections.Generic;
using UnityEngine;

// Simulate at world scale. The imported FBX bones have a scale of 19 and
// animated squash/stretch, so putting dynamic bodies directly on them is unstable.
internal sealed class PlanetRagdoll
{
    sealed class Link
    {
        public Transform bone;
        public Rigidbody body;
        public Collider shape;
        public Quaternion bindWorld, bindLocal, fallen;
    }

    readonly Transform actor;
    readonly GameObject rig;
    readonly PlanetMeadow planet;
    readonly List<Link> links = new List<Link>();
    readonly Rigidbody torso, head;
    const float HipHeight = .14f;
    const float RiseTime = .55f;
    float rise, fall;
    Vector3 startFocus;
    public Vector3 RisingFocus { get; private set; }
    public float Flattening => Rising ? 1 - Mathf.SmoothStep(0, 1, rise) : Mathf.Clamp01(fall * 3);
    Vector3 startHip, endFeet;
    Quaternion startRotation, endRotation;
    public bool Rising { get; private set; }

    public Vector3 Center => Vector3.Lerp(torso.transform.position, head.transform.TransformPoint(head.centerOfMass), .48f);

    public PlanetRagdoll(Transform actor, PlanetMeadow planet, Vector3 hitDirection = default, float radialSpeed = 0)
    {
        this.actor = actor;
        rig = new GameObject("Mallow physics");
        this.planet = planet;
        planet.AcquirePhysicsSurface();
        var bones = new Dictionary<string, Transform>();
        foreach (var bone in actor.GetComponentsInChildren<Transform>())
            bones[bone.name] = bone;

        // Joint pivots follow the skeleton, while collider centers follow the mesh.
        torso = Add(actor, null, Vector3.zero, .138f, .8f, 0, 0);
        head = Add(bones["Head"], torso, Vector3.up*.154f, .209f, .95f, 32, .24f);
        foreach (var side in new[] { ".L", ".R" })
        {
            float sign = side == ".L" ? -1 : 1;
            Add(bones["Arm"+side], torso, new Vector3(.052f*sign,0,.012f), .04f, .10f, 60, .012f);
            Add(bones["Foot"+side], torso, new Vector3(0,-.031f,.012f), .032f, .10f, 40, .012f);
            Add(bones["Ear"+side], head, new Vector3(.006f*sign,.042f,0), .037f, .055f, 26, .035f);
        }
        var tail = Add(bones["Tail"], torso, Vector3.back*.033f, .027f, .07f, 44, .025f);
        Add(bones["Tail.tip"], tail, Vector3.back*.036f, .023f, .05f, 52, .012f);

        // The round head, cheeks and ears overlap intentionally.
        for (int i = 0; i < links.Count; i++)
            for (int j = 0; j < i; j++)
                Physics.IgnoreCollision(links[i].shape, links[j].shape);
        Physics.SyncTransforms();

        // Tip over even when the player is standing perfectly still.
        var spin = -actor.right * 2.9f + actor.forward * 4.8f;
        Vector3 kick = actor.up * radialSpeed;
        if (hitDirection.sqrMagnitude > .001f)
        {
            var away = Vector3.ProjectOnPlane(hitDirection, actor.up).normalized;
            spin = Vector3.Cross(actor.up, away) * 5.4f;
            kick = away * .68f + actor.up * .77f;
        }
        foreach (var link in links)
        {
            link.body.angularVelocity = spin;
            link.body.velocity = kick + Vector3.Cross(spin, link.body.worldCenterOfMass - torso.position);
        }
    }

    Rigidbody Add(Transform bone, Rigidbody parent, Vector3 offset, float radius,
                  float mass, float limit, float spring)
    {
        var part = new GameObject(bone.name) { layer = actor.gameObject.layer };
        part.transform.SetParent(rig.transform, false);
        var pivot = parent ? bone.position : actor.position + actor.up * HipHeight;
        part.transform.SetPositionAndRotation(pivot, actor.rotation);
        var shape = part.AddComponent<SphereCollider>();
        shape.center = offset;
        shape.radius = radius;
        shape.contactOffset = .002f;
        var rb = part.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.mass = mass;
        rb.drag = .9f;
        rb.angularDrag = 1.1f;
        rb.maxAngularVelocity = 14;
        rb.maxDepenetrationVelocity = 1.5f;
        rb.solverIterations = 14;
        rb.solverVelocityIterations = 5;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        if (parent)
        {
            var joint = part.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent;
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = parent.transform.InverseTransformPoint(pivot);
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
            joint.lowAngularXLimit = new SoftJointLimit { limit = -limit };
            joint.highAngularXLimit = joint.angularYLimit = joint.angularZLimit = new SoftJointLimit { limit = limit };
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive {
                positionSpring = spring,
                positionDamper = Mathf.Sqrt(spring * mass * (radius*radius + offset.sqrMagnitude)) * .75f,
                maximumForce = spring * 3
            };
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .015f;
        }
        links.Add(new Link {
            bone = bone, shape = shape, body = rb,
            bindWorld = Quaternion.Inverse(actor.rotation) * bone.rotation,
            bindLocal = bone.localRotation
        });
        return rb;
    }

    public void Simulate(Vector3 center, Vector3 push, float gravity, float thrust)
    {
        if (Rising) return;
        fall += Time.fixedDeltaTime;
        var up = (torso.position - center).normalized;
        var tangent = Vector3.ProjectOnPlane(push, up);
        // Limit tangential speed so the character stays in contact on a small globe.
        var speed = Vector3.Dot(torso.velocity, tangent.normalized);
        var drive = tangent * (thrust * Mathf.Clamp01((1.85f - speed) * 2));
        foreach (var link in links)
        {
            var rb = link.body;
            var down = (center - rb.worldCenterOfMass).normalized;
            rb.AddForce(down * gravity + drive, ForceMode.Acceleration);
        }
        var torque = Vector3.Cross(up, drive) * 4.5f;
        torso.AddTorque(torque, ForceMode.Acceleration);
        head.AddTorque(torque, ForceMode.Acceleration);
    }

    public void Pose()
    {
        var hips = torso.transform;
        actor.SetPositionAndRotation(hips.position - hips.up*HipHeight, hips.rotation);
        // Parent bones precede their children. Keep bind lengths even during impacts.
        for (int i=1; i<links.Count; i++)
        {
            var link = links[i];
            link.bone.rotation = link.body.transform.rotation * link.bindWorld;
        }
    }

    public void BeginRise(Vector3 feet, Quaternion facing)
    {
        Pose();
        Rising = true;
        startFocus = Center;
        startHip = torso.transform.position;
        startRotation = actor.rotation;
        endFeet = feet;
        endRotation = facing;
        foreach (var link in links) link.fallen = link.bone.localRotation;
        rig.SetActive(false);
        planet.ReleasePhysicsSurface();
    }

    public bool StandUp(float dt)
    {
        rise = Mathf.Min(1, rise + dt / RiseTime);
        float t = Mathf.SmoothStep(0, 1, rise);
        var up = endRotation * Vector3.up;
        RisingFocus = Vector3.Lerp(startFocus, endFeet + up * .30f, t);
        var rotation = Quaternion.Slerp(startRotation, endRotation, t);
        var hips = Vector3.Lerp(startHip, endFeet + up * HipHeight, t);
        hips += up * (.19f * Mathf.Sin(Mathf.PI * t));
        actor.SetPositionAndRotation(hips - rotation * Vector3.up * HipHeight, rotation);
        for (int i=1; i<links.Count; i++)
        {
            var link = links[i];
            link.bone.localRotation = Quaternion.Slerp(link.fallen, link.bindLocal, t);
        }
        return rise >= 1;
    }

    public void Dispose()
    {
        if (!Rising && planet) planet.ReleasePhysicsSurface();
        Object.Destroy(rig);
    }
}
