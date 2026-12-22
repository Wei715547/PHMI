using UnityEngine;

// Heights are measured along the local surface normal, relative to standing on grass.
internal sealed class MallowJump
{
    const float Crouch = 1f / 30f;
    const float Recovery = .16f;
    const float DropGravity = 12f;
    readonly Transform actor, root, leftFoot, rightFoot, leftArm, rightArm;
    readonly Vector3 restScale;
    float origin, peak, duration, time, recovery, cameraBase;
    public float Height { get; private set; }
    public bool Airborne { get; private set; }
    public float Velocity
    {
        get
        {
            if (!Airborne || time < 0) return 0;
            if (peak == 0) return -DropGravity * time;
            return 4 * peak / duration * (1 - 2 * time / duration);
        }
    }

    public MallowJump(Transform actor)
    {
        this.actor = actor;
        foreach (var bone in actor.GetComponentsInChildren<Transform>())
        {
            switch (bone.name)
            {
                case "Root": root = bone; break;
                case "Foot.L": leftFoot = bone; break;
                case "Foot.R": rightFoot = bone; break;
                case "Arm.L": leftArm = bone; break;
                case "Arm.R": rightArm = bone; break;
            }
        }
        restScale = root.localScale;
    }

    public void Launch(float height, float seconds)
    {
        if (Airborne || height <= 0) return;
        origin = Height;
        peak = height;
        duration = Mathf.Max(.1f, seconds);
        time = -Crouch;
        recovery = 0;
        Airborne = true;
    }

    public void Reset()
    {
        root.localScale = restScale;
        Airborne = false;
        Height = recovery = cameraBase = 0;
    }

    // Evaluate the same parabola at any frame rate. Allow t > 1 when jumping off a rock.
    public void Advance(float dt)
    {
        if (recovery > 0)
        {
            recovery = Mathf.Max(0, recovery - dt);
            if (recovery == 0) root.localScale = restScale;
        }
        if (!Airborne) return;
        time += dt;
        if (time <= 0) return;
        if (peak == 0)
        {
            Height = origin - .5f * DropGravity * time * time;
            return;
        }
        float t = time / duration;
        Height = origin + 4 * peak * t * (1 - t);
    }

    public void ResolveGround(float floor, float dt)
    {
        // Follow gentle slopes, but fall freely after leaving the edge of a stone.
        if (!Airborne && Height - floor > .05f)
        {
            // Walked off an edge. Start a fall with zero upward speed.
            Airborne = true;
            origin = Height;
            peak = time = recovery = 0;
        }
        if (Airborne && Velocity < 0 && Height <= floor + .00001f)
        {
            Airborne = false;
            recovery = Recovery;
        }
        if (!Airborne) Height = floor;
        else if (time <= 0 && peak > 0) Height = origin = Mathf.Max(Height, floor);
        // Ease the camera to a new landing level without snapping up on contact.
        cameraBase = Mathf.Lerp(cameraBase, Airborne ? origin : floor, 1 - Mathf.Exp(-16 * dt));
    }

    public float CameraHeight(float follow) => Mathf.Lerp(cameraBase, Height, follow);

    // Applied after the animation graph, before the weapon takes its grip from the arm.
    public void Pose()
    {
        if (!Airborne && recovery <= 0) return;
        float tuck = 0, stretch = 0;
        if (Airborne && peak > 0)
        {
            float t = Mathf.Clamp01(time / duration);
            float prepare = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(time + .01f) / .05f);
            stretch = -.105f * prepare + .07f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .38f));
            tuck = Mathf.SmoothStep(0, 1, t / .38f) * Mathf.SmoothStep(0, 1, (1 - t) / .35f);
        }
        else if (!Airborne)
        {
            float t = 1 - recovery / Recovery;
            stretch = -.16f * Mathf.Sin(2 * Mathf.PI * t) * (1 - t);
        }
        float width = 1 / Mathf.Sqrt(1 + stretch);
        // The imported clips can omit constant scale keys. Never compound the last frame's pose.
        root.localScale = Vector3.Scale(restScale, new Vector3(width, 1 + stretch, width));
        if (tuck <= 0) return;
        var lift = (actor.up * .012f + actor.forward * .046f) * tuck;
        var curl = Quaternion.AngleAxis(-28 * tuck, actor.right);
        leftFoot.position += lift;
        rightFoot.position += lift;
        leftFoot.rotation = curl * leftFoot.rotation;
        rightFoot.rotation = curl * rightFoot.rotation;
        leftArm.rotation = Quaternion.AngleAxis(-34 * tuck, actor.forward) * leftArm.rotation;
        rightArm.rotation = Quaternion.AngleAxis(34 * tuck, actor.forward) * rightArm.rotation;
    }
}
