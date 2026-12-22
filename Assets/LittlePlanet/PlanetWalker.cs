using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(PlanetMeadow))]
public sealed class PlanetWalker : MonoBehaviour
{
    public Camera view;
    public Renderer sky;
    MaterialPropertyBlock skyProperties;
    public GameObject model;
    public Material coat;
    public AnimationClip idle, walk, hello;
    [Min(.1f)] public float speed = .67f;
    [Header("Jump")]
    [Min(0f)] public float jumpHeight = .24f;
    [Range(.1f, 1.5f)] public float jumpDuration = .4f;
    [Range(0f, 1f)] public float jumpCameraFollow = .25f;
    [Header("Camera")]
    [Range(.1f, 6f)] public float mouseSensitivity = 2.2f;
    [Range(1f, 3f)] public float cameraDistance = 1.95f;
    [Header("Ragdoll")]
    [Range(2f, 15f)] public float radialGravity = 6f;
    [Range(1f, 14f)] public float rollForce = 7f;
    [Header("Baton practice")]
    public MallowBaton baton;
    public Transform trainingTarget;
    [Min(.25f)] public float knockdownTime = 1.6f;
    BatonPractice practice;
    PlanetRagdoll doll;
    Vector2 rollInput;
    Vector3 cameraFocus;
    MallowJump hop;

    const float Radius = 3f;
    PlanetMeadow planet;
    Transform actor;
    SkinnedMeshRenderer skin;
    Material occluded;
    Material[] normalMaterials, closeMaterials;
    Quaternion frame;
    float pitch = 30f;
    bool mouseCaptured;
    Vector3 overviewPosition;
    Quaternion overviewRotation;
    float overviewFov, nearPlane, blend;
    bool close;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable greeting;
    bool greetingActive;
    Quaternion greetingFacing;

    void SetDaylight(bool daylight)
    {
        if (!sky) return;
        skyProperties ??= new MaterialPropertyBlock();
        sky.GetPropertyBlock(skyProperties);
        skyProperties.SetFloat("_Daylight", daylight ? 1f : 0f);
        sky.SetPropertyBlock(skyProperties);
    }

    void OnEnable()
    {
        planet = GetComponent<PlanetMeadow>();
        overviewPosition = view.transform.position;
        overviewRotation = view.transform.rotation;
        overviewFov = view.fieldOfView;
        nearPlane = view.nearClipPlane;
        frame = Quaternion.LookRotation(Vector3.up,Vector3.back);
        actor = Instantiate(model).transform;
        actor.name = "Mallow";
        actor.localScale = Vector3.one*.19f;
        actor.rotation = frame * Quaternion.Euler(0,180,0);
        hop = new MallowJump(actor);
        skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
        // Draw behind scenery first, then let the visible coat cover any self-overlap.
        occluded = new Material(coat) { name = "Mallow occlusion", renderQueue = coat.renderQueue - 1 };
        occluded.SetInt("_DepthTest", (int)UnityEngine.Rendering.CompareFunction.Greater);
        occluded.SetInt("_DepthWrite", 0);
        occluded.SetFloat("_Occluded", 1);
        normalMaterials = new[] { coat };
        closeMaterials = new[] { occluded, coat };
        SetDaylight(close);
        skin.sharedMaterials = close ? closeMaterials : normalMaterials;
        var animator = actor.GetComponent<Animator>();
        if (!animator) animator = actor.gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("Mallow locomotion");
        mixer = AnimationMixerPlayable.Create(graph,3);
        mixer.ConnectInput(0,AnimationClipPlayable.Create(graph,idle),0,1);
        mixer.ConnectInput(1,AnimationClipPlayable.Create(graph,walk),0,0);
        if (hello)
        {
            greeting = AnimationClipPlayable.Create(graph, hello);
            mixer.ConnectInput(2, greeting, 0, 0);
        }
        greetingActive = false;
        AnimationPlayableOutput.Create(graph,"Mallow",animator).SetSourcePlayable(mixer);
        graph.Play();
        if (hello) greeting.Pause();
        if (baton && trainingTarget)
            practice = new BatonPractice(this, actor, planet);
        Step(Vector2.zero,false,false,0);
    }

    void OnDisable()
    {
        if (mouseCaptured) CaptureMouse(false);
        close = false;
        SetDaylight(false);
        practice?.Dispose();
        practice = null;
        doll?.Dispose();
        doll = null;
        if (graph.IsValid()) graph.Destroy();
        if (actor) Destroy(actor.gameObject);
        if (occluded) Destroy(occluded);
        if (planet)
        {
            planet.walker = null;
            planet.ragdollContact = null;
        }
        if (view)
        {
            view.transform.SetPositionAndRotation(overviewPosition,overviewRotation);
            view.nearClipPlane = nearPlane;
            view.fieldOfView = overviewFov;
        }
    }

    void CaptureMouse(bool capture)
    {
        mouseCaptured = capture;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && mouseCaptured) CaptureMouse(false);
    }

    void Orbit(Vector2 delta)
    {
        // Yaw about the local surface normal. Pitch only tilts the camera.
        frame = (frame * Quaternion.Euler(0, delta.x * mouseSensitivity, 0)).normalized;
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, 5f, 78f);
    }

    void Update()
    {
        bool toggle = Input.GetKeyDown(KeyCode.C);
        bool jump = Input.GetKeyDown(KeyCode.Space);
        bool attack = close && mouseCaptured && Cursor.lockState == CursorLockMode.Locked
                      && !toggle && Input.GetMouseButtonDown(0);
        if (toggle) CaptureMouse(!close);
        else if (close)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CaptureMouse(false);
            else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                CaptureMouse(true);
            else if (mouseCaptured && Cursor.lockState == CursorLockMode.Locked)
                Orbit(new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));
        }
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            ToggleRagdoll();
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            StartGreeting();
        if (attack && doll == null && !greetingActive) practice?.Attack();
        var input = new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        Step(Vector2.ClampMagnitude(input,1),toggle,jump,Time.deltaTime);
    }

    void StartGreeting()
    {
        if (doll != null || hop.Airborne || !hello || greetingActive || practice?.Swinging == true) return;
        greetingFacing = close ? frame * Quaternion.Euler(0, 180, 0) : actor.rotation;
        greeting.SetTime(0);
        greeting.Play();
        greetingActive = true;
    }

    void Step(Vector2 move, bool toggle, bool jump, float dt)
    {
        if (toggle)
        {
            close = !close;
            SetDaylight(close);
            skin.sharedMaterials = close ? closeMaterials : normalMaterials;
        }
        planet.walker = actor;
        practice?.UpdateTarget(dt);
        if (practice?.Swinging == true) move = Vector2.zero;
        if (doll != null)
        {
            StepRagdoll(move, dt);
            return;
        }
        bool moving = false;
        float greetingWeight = 0;
        if (greetingActive)
        {
            float time = (float)greeting.GetTime();
            if (time >= hello.length)
            {
                greeting.Pause();
                greetingActive = false;
            }
            else
            {
                const float fade = .18f;
                greetingWeight = Mathf.Clamp01(Mathf.Min(time, hello.length - time) / fade);
                move = Vector2.zero;
                actor.rotation = Quaternion.RotateTowards(actor.rotation, greetingFacing, 540f * dt);
            }
        }
        if (jump && close && !greetingActive) hop.Launch(jumpHeight, jumpDuration);
        if (!close && practice?.Fallen != true)
        {
            // Carry both the character and its tangent basis with the overview spin.
            var spin = Quaternion.AngleAxis(planet.spinDegrees*dt,Vector3.up);
            transform.rotation = spin*transform.rotation;
            frame = spin*frame;
            actor.rotation = spin*actor.rotation;
            if (greetingActive) greetingFacing = spin*greetingFacing;
        }
        var up = frame*Vector3.up;
        bool walking = close && move.sqrMagnitude > .001f;
        var direction = frame*new Vector3(move.x,0,move.y);
        int steps = walking ? Mathf.Max(1,Mathf.CeilToInt(speed*dt/.04f)) : 1;
        float stepTime = dt / steps;
        for (int i=0;i<steps;i++)
        {
            float previousHeight = hop.Height;
            hop.Advance(stepTime);
            if (walking)
            {
                var delta = direction*speed*stepTime;
                var local = Quaternion.Inverse(transform.rotation);
                delta = transform.rotation*planet.Slide(local*up,local*delta,Mathf.Max(previousHeight, hop.Height));
                if (practice != null) delta = practice.Slide(up, delta);
                moving |= delta.sqrMagnitude >= 1e-10f;
                var roll = Quaternion.AngleAxis(delta.magnitude/Radius*Mathf.Rad2Deg,Vector3.Cross(delta,up));
                // Keep the ground still under live rigidbodies. Walking the opposite
                // arc gives the same relative motion between the camera and globe.
                if (practice?.Fallen == true)
                {
                    var step = Quaternion.Inverse(roll);
                    frame = step * frame;
                    up = frame * Vector3.up;
                    direction = step * direction;
                    actor.rotation = step * actor.rotation;
                }
                else transform.rotation = roll * transform.rotation;
            }
            hop.ResolveGround(planet.RockHeight(transform.InverseTransformDirection(up)), stepTime);
        }
        if (walking) actor.rotation = Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(direction,up),900*dt);
        var feet = transform.position + up*(Radius+.014f);
        actor.position = feet + up*hop.Height;
        if (close && !greetingActive) practice?.TryPickup();
        PositionCamera(feet + up*(.30f + hop.CameraHeight(jumpCameraFollow)));
        blend = Mathf.MoveTowards(blend, moving && !hop.Airborne ? 1 : 0, dt*(hop.Airborne ? 16 : 7));
        mixer.SetInputWeight(0, (1 - blend) * (1 - greetingWeight));
        mixer.SetInputWeight(1, blend * (1 - greetingWeight));
        if (hello) mixer.SetInputWeight(2, greetingWeight);
        mixer.GetInput(1).SetSpeed(speed/.5f);
    }

    void LateUpdate()
    {
        if (doll == null) hop.Pose();
        // Pose the hand and weapon after the animator has written this frame's bones.
        practice?.PoseWeapon(Time.deltaTime, doll != null || greetingActive);
    }

    void PositionCamera(Vector3 target)
    {
        if (close)
        {
            var rotation = frame * Quaternion.Euler(pitch, 0, 0);
            view.transform.SetPositionAndRotation(target - rotation * Vector3.forward * cameraDistance, rotation);
            view.fieldOfView = 52;
            view.nearClipPlane = .035f;
        }
        else
        {
            view.transform.SetPositionAndRotation(overviewPosition, overviewRotation);
            view.fieldOfView = overviewFov;
            view.nearClipPlane = nearPlane;
        }
    }

    void ToggleRagdoll()
    {
        if (doll == null)
        {
            practice?.CancelAttack();
            cameraFocus = actor.position + actor.up*(.30f + hop.CameraHeight(jumpCameraFollow) - hop.Height);
            float radialSpeed = hop.Velocity;
            hop.Reset();
            // Start from an unscaled pose, even if interrupted midway through Hello.
            greetingActive = false;
            if (hello) greeting.Pause();
            blend = 0;
            mixer.SetInputWeight(0, 1);
            mixer.SetInputWeight(1, 0);
            mixer.SetInputWeight(2, 0);
            mixer.GetInput(0).SetTime(0);
            graph.Stop();
            graph.Evaluate(0);
            rollInput = Vector2.zero;
            doll = new PlanetRagdoll(actor, planet, radialSpeed: radialSpeed);
        }
        else if (!doll.Rising)
        {
            var normal = (doll.Center - transform.position).normalized;
            normal = practice != null ? practice.StandingSpace(normal) : planet.StandDirection(normal);
            frame = Quaternion.FromToRotation(frame * Vector3.up, normal) * frame;
            var feet = transform.position + normal * (Radius + .014f);
            doll.BeginRise(feet, frame * Quaternion.Euler(0, 180, 0));
        }
    }

    void FixedUpdate()
    {
        practice?.Simulate(radialGravity);
        if (doll == null || doll.Rising) return;
        var push = frame * new Vector3(rollInput.x, 0, rollInput.y);
        doll.Simulate(transform.position, push, radialGravity, rollForce);
    }

    void StepRagdoll(Vector2 move, float dt)
    {
        Vector3 focus;
        if (!doll.Rising)
        {
            rollInput = move;
            doll.Pose();
            focus = doll.Center;
            // Transport the camera basis across the sphere without copying body roll.
            var normal = (focus - transform.position).normalized;
            frame = Quaternion.FromToRotation(frame * Vector3.up, normal) * frame;
        }
        else
        {
            bool ready = doll.StandUp(dt);
            focus = doll.RisingFocus;
            if (ready)
            {
                doll.Dispose();
                doll = null;
                graph.Play();
                if (hello) greeting.Pause();
                graph.Evaluate(0);
            }
        }
        // Follow the footprint during the roll, then ease grass back up under the feet.
        if (doll == null) planet.ragdollContact = null;
        else
        {
            Vector3 contact = transform.position + (focus - transform.position).normalized * Radius;
            planet.ragdollContact = new Vector4(contact.x, contact.y, contact.z, .10f * doll.Flattening);
        }
        cameraFocus = Vector3.Lerp(cameraFocus, focus, 1 - Mathf.Exp(-15*dt));
        PositionCamera(cameraFocus);
    }
}
