using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves the "Human Deer" skeleton. The model only comes with a standing animation, so walking, crawling,
/// looking, the jaw and the jumpscare lunge are added here on top of it, every frame.
/// </summary>
[DefaultExecutionOrder(50)]
public class CreatureRig : MonoBehaviour
{
    class Limb
    {
        public Transform[] chain;   // from shoulder or hip down
        public Transform end;       // hand or foot
        public Vector3 rest;        // planted position, relative to the root
        public float offset;        // where in the stride this limb is
        public bool arm;
    }

    public Animator animator;
    public Transform root;

    [Header("Set by the monster")]
    public float speed;
    public bool chasing;
    public Vector3? lookAt;
    /// <summary>While set, the whole body is moved so the head is exactly here. Used for lunging at the camera.</summary>
    public Vector3? headAt;
    public float jawOpen;

    public Transform Head { get; private set; }
    /// <summary>Counts planted steps, so footsteps can be heard in time with the feet.</summary>
    public int Steps { get; private set; }
    public float Crawl { get; private set; }

    readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    readonly List<Limb> limbs = new List<Limb>();
    struct Pose { public Transform t; public Vector3 p; public Quaternion r; }
    readonly List<Pose> basePose = new List<Pose>();
    Transform hip, spine, neck, jaw;
    Vector3 home;
    float phase, jawNow, look;

    public void Setup()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
        hip = bones["C_Hip_J_00"];
        spine = bones["C_spine_02_J_019"];
        neck = bones["C_Neck_J_022"];
        Head = bones["C_Head_J_023"];
        jaw = bones["C_jaw__J_026"];
        home = transform.localPosition;
        animator.Update(0f);
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t != transform) basePose.Add(new Pose { t = t, p = t.localPosition, r = t.localRotation });

        AddLimb(false, 0f, "L_upper_leg_J_072", "L_knee_J_073", "L_ankle_J_074", "L_heel_J_075", "L_feet_J_076");
        AddLimb(false, 0.5f, "R_upper_leg_J_078", "R_knee_J_079", "R_ankle_J_080", "R_heel_J_081", "R_feet_J_082");
        AddLimb(true, 0.58f, "L_shoulder_J_034", "L_elbow_J_035", "L_wrist_J_036", "L_hand_J_037");
        AddLimb(true, 0.08f, "R_shoulder_J_053", "R_elbow_J_054", "R_wrist_J_055", "R_hand_J_056");
    }

    void AddLimb(bool arm, float offset, params string[] names)
    {
        var l = new Limb { arm = arm, offset = offset, chain = new Transform[names.Length - 1], end = bones[names[names.Length - 1]] };
        for (int i = 0; i < l.chain.Length; i++) l.chain[i] = bones[names[i]];
        l.rest = root.InverseTransformPoint(l.end.position);
        if (arm) l.rest = new Vector3(l.rest.x * 1.05f, 0.1f, l.rest.z + 0.18f); // palm on the floor, a little ahead
        limbs.Add(l);
    }

    // Back to the standing pose before the animation plays, so nothing added below can build up from frame to frame.
    void Update() { foreach (var b in basePose) b.t.SetLocalPositionAndRotation(b.p, b.r); }

    void LateUpdate()
    {
        if (Head == null) return;
        float dt = Time.deltaTime;
        transform.localPosition = home;
        Crawl = Mathf.MoveTowards(Crawl, chasing ? 1f : 0f, dt * 2.2f);
        float down = Mathf.SmoothStep(0, 1, Crawl);

        // Weight drops and the chest tips forward when she goes down on all fours.
        float gallop = Mathf.Sin(phase * Mathf.PI * 4f) * Mathf.Clamp01(speed / 3f);
        transform.localPosition += Vector3.up * (-0.34f * down + gallop * 0.035f);
        Turn(hip, root.right, 38f * down + gallop * 3f);
        Turn(spine, root.right, 14f * down - gallop * 3f);
        Turn(spine, root.forward, Mathf.Sin(phase * Mathf.PI * 2f) * 4f * Mathf.Clamp01(speed));

        // ---- Walking ----
        float stride = Mathf.Lerp(0.45f, 0.85f, speed / 4.4f);
        float before = phase;
        phase += dt * speed / (2f * stride);
        if (Mathf.Floor(before * 2f) != Mathf.Floor(phase * 2f)) Steps++;
        float moving = Mathf.Clamp01(speed / 0.5f);
        foreach (var l in limbs)
        {
            float p = Mathf.Repeat(phase + l.offset, 1f), z, y = 0f;
            if (p < 0.5f) z = Mathf.Lerp(0.5f, -0.5f, p * 2f);
            else
            {
                float q = p * 2f - 1f;
                z = Mathf.Lerp(-0.5f, 0.5f, Mathf.SmoothStep(0, 1, q));
                y = Mathf.Sin(q * Mathf.PI) * Mathf.Lerp(0.16f, 0.3f, speed / 4.4f);
            }
            var planted = root.TransformPoint(l.rest + new Vector3(0, y, z * stride) * moving);
            if (l.arm)
            {
                // Upright, the arms hang and sway. On all fours they carry her.
                var hanging = l.end.position + root.forward * z * 0.3f * moving;
                Reach(l, Vector3.Lerp(hanging, planted, down));
            }
            else Reach(l, planted);
        }

        // ---- Head ----
        look = Mathf.MoveTowards(look, lookAt.HasValue ? 1f : 0f, dt * 3f);
        if (lookAt.HasValue)
        {
            var want = Quaternion.LookRotation(lookAt.Value - Head.position);
            var flat = Quaternion.Inverse(root.rotation) * want;
            var e = flat.eulerAngles;
            float yaw = Mathf.Clamp(Mathf.DeltaAngle(0, e.y), -60, 60) * look, pitch = Mathf.Clamp(Mathf.DeltaAngle(0, e.x), -35, 35) * look;
            Turn(neck, Vector3.up, yaw * 0.5f);
            Turn(neck, root.right, pitch * 0.4f);
            Turn(Head, Vector3.up, yaw * 0.5f);
            Turn(Head, root.right, pitch * 0.6f);
        }
        // A broken, insect-like twitch.
        float twitch = Mathf.PerlinNoise(Time.time * 7f, 1f) > 0.7f ? Mathf.PerlinNoise(Time.time * 45f, 2f) - 0.5f : 0f;
        Turn(Head, root.forward, twitch * 34f);

        jawNow = Mathf.Lerp(jawNow, jawOpen, 1f - Mathf.Exp(-18f * dt));
        Turn(jaw, root.right, jawNow);

        if (headAt.HasValue) transform.position += headAt.Value - Head.position;
    }

    static void Turn(Transform t, Vector3 axis, float degrees) { t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation; }

    /// <summary>Bends a limb so its end reaches the target, working up from the last joint.</summary>
    static void Reach(Limb l, Vector3 target)
    {
        for (int pass = 0; pass < 6; pass++)
            for (int i = l.chain.Length - 1; i >= 0; i--)
            {
                var j = l.chain[i];
                var q = Quaternion.FromToRotation(l.end.position - j.position, target - j.position);
                j.rotation = Quaternion.Slerp(Quaternion.identity, q, i == 0 ? 0.9f : 0.45f) * j.rotation;
            }
    }
}
