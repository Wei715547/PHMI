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
    public AnimationClip idle, walk;
    [Min(.1f)] public float speed = .67f;

    const float Radius = 3f;
    PlanetMeadow planet;
    Transform actor;
    SkinnedMeshRenderer skin;
    Material occluded;
    Material[] normalMaterials, closeMaterials;
    Quaternion frame;
    Vector3 overviewPosition;
    Quaternion overviewRotation;
    float overviewFov, nearPlane, blend;
    bool close;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;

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
        mixer = AnimationMixerPlayable.Create(graph,2);
        mixer.ConnectInput(0,AnimationClipPlayable.Create(graph,idle),0,1);
        mixer.ConnectInput(1,AnimationClipPlayable.Create(graph,walk),0,0);
        AnimationPlayableOutput.Create(graph,"Mallow",animator).SetSourcePlayable(mixer);
        graph.Play();
        Step(Vector2.zero,false,0);
    }

    void OnDisable()
    {
        SetDaylight(false);
        if (graph.IsValid()) graph.Destroy();
        if (actor) Destroy(actor.gameObject);
        if (occluded) Destroy(occluded);
        if (planet) planet.walker = null;
        if (view)
        {
            view.transform.SetPositionAndRotation(overviewPosition,overviewRotation);
            view.nearClipPlane = nearPlane;
            view.fieldOfView = overviewFov;
        }
    }

    void Update()
    {
        var input = new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        Step(Vector2.ClampMagnitude(input,1),Input.GetKeyDown(KeyCode.C),Time.deltaTime);
    }

    void Step(Vector2 move, bool toggle, float dt)
    {
        if (toggle)
        {
            close = !close;
            SetDaylight(close);
            skin.sharedMaterials = close ? closeMaterials : normalMaterials;
        }
        planet.walker = actor;
        bool moving = false;
        if (!close)
        {
            // Carry both the character and its tangent basis with the overview spin.
            var spin = Quaternion.AngleAxis(planet.spinDegrees*dt,Vector3.up);
            transform.rotation = spin*transform.rotation;
            frame = spin*frame;
            actor.rotation = spin*actor.rotation;
            view.transform.SetPositionAndRotation(overviewPosition,overviewRotation);
            view.fieldOfView = overviewFov;
            view.nearClipPlane = nearPlane;
        }
        var up = frame*Vector3.up;
        var forward = frame*Vector3.forward;
        actor.position = transform.position + up*(Radius+.014f);
        if (close)
        {
            if (move.sqrMagnitude > .001f)
            {
                // Roll the sphere by arc length. No latitude seams or pole singularities.
                var direction = frame*new Vector3(move.x,0,move.y);
                int steps = Mathf.Max(1,Mathf.CeilToInt(speed*dt/.04f));
                for (int i=0;i<steps;i++)
                {
                    var delta = direction*speed*dt/steps;
                    var local = Quaternion.Inverse(transform.rotation);
                    delta = transform.rotation*planet.Slide(local*up,local*delta);
                    if (delta.sqrMagnitude < 1e-10f) break;
                    moving = true;
                    var roll = Quaternion.AngleAxis(delta.magnitude/Radius*Mathf.Rad2Deg,Vector3.Cross(delta,up));
                    transform.rotation = roll*transform.rotation;
                }
                actor.rotation = Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(direction,up),900*dt);
            }
            var eye = actor.position + up*1.28f - forward*1.68f;
            var target = actor.position + up*.21f + forward*.24f;
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,up));
            view.fieldOfView = 52;
            view.nearClipPlane = .035f;
        }
        blend = Mathf.MoveTowards(blend,moving ? 1 : 0,dt*7);
        mixer.SetInputWeight(0,1-blend);
        mixer.SetInputWeight(1,blend);
        mixer.GetInput(1).SetSpeed(speed/.5f);
    }
}

