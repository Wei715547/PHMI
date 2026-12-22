using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// One stationary sparring partner and one pickup, both anchored to the moving globe.
internal sealed class BatonPractice
{
    const float Clearance = .52f;
    const float WindUp = .15f, FollowThrough = .34f, Duration = .56f;
    readonly PlanetWalker owner;
    readonly PlanetMeadow planet;
    readonly Transform player, weapon, target, body, arm;
    readonly Vector3 pickupPosition, home;
    readonly Quaternion pickupRotation, homeRotation, armBind;
    readonly TrailRenderer trail;
    readonly SkinnedMeshRenderer targetSkin;
    readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
    readonly PlayableGraph idleGraph;
    PlanetRagdoll ragdoll;
    float elapsed, downTime, equipTime;
    Vector3 impactPoint;
    Pose pickupPose;
    public bool Equipped { get; private set; }
    public bool Swinging { get; private set; }
    public bool Fallen => ragdoll != null;

    public BatonPractice(PlanetWalker owner, Transform player, PlanetMeadow planet)
    {
        this.owner = owner;
        this.player = player;
        this.planet = planet;
        weapon = owner.baton.transform;
        target = owner.trainingTarget;
        pickupPosition = weapon.localPosition;
        pickupRotation = weapon.localRotation;
        home = target.localPosition;
        homeRotation = target.localRotation;
        trail = weapon.GetComponentInChildren<TrailRenderer>();
        foreach (var bone in player.GetComponentsInChildren<Transform>())
        {
            if (bone.name == "Arm.L") arm = bone;
            if (bone.name == "Body") body = bone;
        }
        armBind = Quaternion.Inverse(player.rotation) * arm.rotation;
        targetSkin = target.GetComponentInChildren<SkinnedMeshRenderer>();
        var animator = target.GetComponent<Animator>();
        if (!animator) animator = target.gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        idleGraph = PlayableGraph.Create("Practice target");
        var idle = AnimationClipPlayable.Create(idleGraph, owner.idle);
        AnimationPlayableOutput.Create(idleGraph, "Idle", animator).SetSourcePlayable(idle);
        idleGraph.Play();
    }

    public void TryPickup()
    {
        if (Equipped) return;
        var ground = planet.transform.TransformPoint(pickupPosition.normalized * 3.014f);
        if ((player.position - ground).sqrMagnitude > .53f * .53f) return;
        Equipped = true;
        pickupPose = new Pose(weapon.position, weapon.rotation);
        trail.Clear();
    }

    // Reserve the target's standing spot so the player cannot intersect it at recovery.
    public Vector3 Slide(Vector3 up, Vector3 delta)
    {
        var offset = 3f * (up - planet.transform.TransformDirection(home.normalized));
        float distance = offset.magnitude;
        if (distance > Clearance + delta.magnitude) return delta;
        var outward = Vector3.ProjectOnPlane(offset, up).normalized;
        float inward = -Vector3.Dot(delta, outward);
        if (inward > 0) delta += outward * Mathf.Clamp(Clearance + inward - distance, 0, inward);
        return delta;
    }

    public Vector3 StandingSpace(Vector3 normal)
    {
        normal = planet.StandDirection(normal);
        var anchor = planet.transform.TransformDirection(home.normalized);
        if ((normal - anchor).magnitude * 3 >= Clearance) return normal;
        var tangent = Vector3.ProjectOnPlane(normal, anchor).normalized;
        if (tangent == Vector3.zero) tangent = planet.transform.TransformDirection(homeRotation * Vector3.forward);
        var axis = Vector3.Cross(anchor,tangent);
        for (int i=0; i<12; i++)
        {
            var candidate = Quaternion.AngleAxis(i*30,anchor) * Quaternion.AngleAxis(11,axis) * anchor;
            if (Vector3.Angle(candidate,planet.StandDirection(candidate)) < .1f) return candidate;
        }
        return normal;
    }

    public void Attack()
    {
        if (!Equipped || Swinging) return;
        equipTime = .16f;
        Swinging = true;
        elapsed = 0;
        trail.Clear();
    }

    public void CancelAttack()
    {
        Swinging = false;
        trail.emitting = false;
        trail.Clear();
    }

    // Sweep left to right. Shoulder, torso and grip share one attack clock.
    void StrikePose(float time, Quaternion bodyBase)
    {
        float ready = Mathf.SmoothStep(0,1,time/WindUp);
        float sweep = Mathf.SmoothStep(0,1,Mathf.InverseLerp(WindUp,FollowThrough,time));
        float power = ready * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(FollowThrough,Duration,time)));
        float twist = Mathf.Lerp(-24,56,sweep) * power;
        float lift = Mathf.Lerp(16,-7,sweep) * power;
        body.rotation = Quaternion.AngleAxis(twist,player.up) * bodyBase;
        arm.rotation = player.rotation * Quaternion.Euler(0,twist+28*sweep*power,-lift) * armBind;
        float yaw = Mathf.Lerp(-53, Mathf.Lerp(-107,80,sweep),power);
        float elevation = Mathf.Lerp(43, Mathf.Lerp(25,-8,sweep),power);
        var grip = arm.position + arm.rotation * (Quaternion.Inverse(armBind) * new Vector3(-.072f,0,.014f));
        weapon.SetPositionAndRotation(grip, player.rotation * Quaternion.Euler(90-elevation,yaw,0));
    }

    public void PoseWeapon(float dt, bool busy)
    {
        if (!Equipped)
        {
            weapon.localPosition = pickupPosition + pickupPosition.normalized * (.026f*Mathf.Sin(Time.time*2.7f));
            weapon.localRotation = pickupRotation * Quaternion.Euler(0,Mathf.Sin(Time.time*1.9f)*24,0);
            for (int i=0; i<3; i++)
            {
                float t = Mathf.Repeat(Time.time*.85f + i/3f, 1);
                var position = weapon.position + weapon.up * (.05f + t*.49f)
                               + weapon.right * (i == 1 ? -.15f : .14f);
                owner.baton.Glint(owner.view, position, .047f*Mathf.Sin(t*Mathf.PI), t*40-20);
            }
            return;
        }
        equipTime = Mathf.Min(.16f,equipTime + dt);
        if (busy)
        {
            // Carry it on the back while waving or tumbling.
            weapon.SetPositionAndRotation(player.position + player.rotation * new Vector3(-.11f,.185f,-.185f),
                player.rotation * Quaternion.Euler(-10,0,-42));
            return;
        }
        var bodyBase = body.rotation;
        if (!Swinging)
        {
            StrikePose(0,bodyBase);
            if (equipTime < .16f)
            {
                float t = Mathf.SmoothStep(0,1,equipTime/.16f);
                weapon.SetPositionAndRotation(
                    Vector3.Lerp(pickupPose.position,weapon.position,t) + player.up*(.08f*Mathf.Sin(t*Mathf.PI)),
                    Quaternion.Slerp(pickupPose.rotation,weapon.rotation,t));
            }
            return;
        }

        var previous = elapsed;
        elapsed = Mathf.Min(Duration, elapsed + dt);
        // Subdivide just the contact interval so even a slow frame cannot skip a hit.
        float start = Mathf.Max(previous,WindUp);
        float end = Mathf.Min(elapsed,FollowThrough);
        if (!Fallen && end >= start)
        {
            int samples = Mathf.Max(1,Mathf.CeilToInt((end - start)*120));
            for (int i=0; i<=samples; i++)
            {
                StrikePose(Mathf.Lerp(start,end,(float)i/samples),bodyBase);
                if (Touches(.36f,.21f) || Touches(.14f,.14f))
                {
                    KnockDown();
                    break;
                }
            }
        }
        StrikePose(elapsed,bodyBase);
        trail.emitting = elapsed >= WindUp && elapsed < FollowThrough;
        if (elapsed >= Duration) Swinging = false;
    }

    bool Touches(float height, float radius)
    {
        var center = target.position + target.up * height;
        var offset = center - weapon.position;
        float along = Mathf.Clamp(Vector3.Dot(offset,weapon.up),.02f,.59f);
        float width = along > .36f ? .10f : .025f;
        return (offset - weapon.up * along).sqrMagnitude <= (width+radius)*(width+radius);
    }

    void KnockDown()
    {
        downTime = 0;
        impactPoint = target.position + target.up*.31f;
        idleGraph.Stop();
        ragdoll = new PlanetRagdoll(target, planet, target.position - player.position);
        Flash(1);
    }

    void Flash(float amount)
    {
        tint.SetFloat("_Impact", amount);
        targetSkin.SetPropertyBlock(tint);
    }

    public void Simulate(float gravity)
    {
        ragdoll?.Simulate(planet.transform.position, Vector3.zero, gravity, 0);
    }

    public void UpdateTarget(float dt)
    {
        Vector3 center = planet.transform.position;
        if (Fallen)
        {
            if (downTime < .13f) Flash(Mathf.Clamp01(1 - (downTime + dt)/.13f));
            downTime += dt;
            if (downTime < .28f)
            {
                float t = downTime / .28f;
                var camera = owner.view;
                for (int i=0; i<7; i++)
                {
                    var ray = camera.transform.rotation * Quaternion.Euler(0,0,360f*i/7+12) * Vector3.up;
                    var sparkle = impactPoint + ray * (.14f + .29f*t) - camera.transform.forward*.18f;
                    owner.baton.Glint(camera,sparkle,(i%2==0 ? .076f : .045f)*(1-t),i*15+50*t);
                }
            }
            if (!ragdoll.Rising)
            {
                ragdoll.Pose();
                if (downTime >= owner.knockdownTime)
                    ragdoll.BeginRise(planet.transform.TransformPoint(home), planet.transform.rotation * homeRotation);
            }
            else if (ragdoll.StandUp(dt))
            {
                ragdoll.Dispose();
                ragdoll = null;
                idleGraph.Play();
                idleGraph.Evaluate(0);
            }
        }
        Vector3 focus = Fallen ? (ragdoll.Rising ? ragdoll.RisingFocus : ragdoll.Center) : target.position;
        Vector3 point = center + (focus-center).normalized*3;
        planet.targetContact = new Vector4(point.x, point.y, point.z, Fallen ? .1f * ragdoll.Flattening : 0);
    }

    public void Dispose()
    {
        ragdoll?.Dispose();
        if (idleGraph.IsValid()) idleGraph.Destroy();
        if (target)
        {
            target.SetLocalPositionAndRotation(home,homeRotation);
            Flash(0);
        }
        if (weapon) weapon.SetLocalPositionAndRotation(pickupPosition,pickupRotation);
        if (planet) planet.targetContact = Vector4.zero;
    }
}
