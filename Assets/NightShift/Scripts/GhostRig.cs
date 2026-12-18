using UnityEngine;

/// <summary>
/// Moves the ghost girl. The model comes without a skeleton or animation, so StoreBuilder gives it bones and
/// everything it does is made here: gliding, the trailing dress and hair, the reaching arms, the head and the jaw.
/// </summary>
[DefaultExecutionOrder(50)]
public class GhostRig : MonoBehaviour
{
    [Header("Bones")]
    public Transform root;
    public Transform chest, neck, face, jaw;
    public Transform[] skirt, hair, upperArm, foreArm, hand;

    [Header("Set by the monster")]
    public float speed;
    public bool chasing;
    public Vector3? lookAt;
    /// <summary>While set, the whole body is moved so the face is exactly here. Used for the jumpscare.</summary>
    public Vector3? headAt;
    public float jawOpen;
    /// <summary>0 is upright. 1 is flat on her front with her face up, pulling herself along by her hands.</summary>
    public float crawl;

    public Transform Head => face;
    /// <summary>Goes up as she travels, so the drag of the dress can be heard.</summary>
    public int Steps { get; private set; }

    Vector3 home, jawHome, last, drift;
    float reach, look, yaw, pitch, jawNow, travelled, clock;

    public void Setup()
    {
        home = transform.localPosition;
        jawHome = jaw.localPosition;
        last = root.position;
    }

    void OnEnable() { last = root.position; drift = Vector3.zero; }
    void LateUpdate() { Pose(Time.deltaTime); }

    public void Pose(float dt)
    {
        if (dt <= 0f) return;
        clock += dt;
        var moved = root.position - last;
        last = root.position;
        if (moved.magnitude > 1f) moved = Vector3.zero; // she was put somewhere else, not moving there
        drift = Vector3.Lerp(drift, Vector3.ClampMagnitude(root.InverseTransformDirection(moved / dt), 5f), 1f - Mathf.Exp(-5f * dt));
        travelled += moved.magnitude;
        if (travelled > 1.3f) { travelled = 0f; Steps++; }

        bool lunging = headAt.HasValue;
        reach = Mathf.MoveTowards(reach, chasing || lunging ? 1f : 0f, dt * (lunging ? 12f : 1.8f));
        float grab = Mathf.SmoothStep(0f, 1f, reach), fast = Mathf.Clamp(drift.z / 4.4f, -0.4f, 1.1f);

        // ---- Body: she hangs a little above the floor and leans into the chase ----
        float lean = 13f * grab * Mathf.Clamp01(fast) + 4f * fast;
        transform.localPosition = home + Vector3.up * (0.03f + 0.025f * Mathf.Sin(clock * 1.4f));
        transform.localRotation = Quaternion.Euler(Mathf.Lerp(lean, 84f, crawl), 0f, Mathf.Sin(clock * 0.9f) * 1.5f * (1f - crawl));
        chest.localRotation = Quaternion.Euler(6f * grab - 30f * crawl, Mathf.Sin(clock * 0.7f) * 3f, 0f);

        // ---- Cloth and hair trail behind, each piece a little later than the one above it ----
        for (int i = 0; i < skirt.Length; i++)
        {
            float wave = clock * Mathf.Lerp(1.6f, 6f, Mathf.Abs(fast)) - i * 0.9f, size = 1.2f + 2.2f * Mathf.Abs(fast);
            skirt[i].localRotation = Quaternion.Euler(fast * 9f - lean * 0.25f + Mathf.Sin(wave) * size, 0f, -drift.x * 3f + Mathf.Sin(wave * 0.8f + 1f) * size);
        }
        for (int i = 0; i < hair.Length; i++)
            hair[i].localRotation = Quaternion.Euler(Mathf.Max(0f, fast) * 9f + Mathf.Sin(clock * 2.3f - i) * 1.5f, 0f, -drift.x * 2f + Mathf.Sin(clock * 1.7f - i) * 1.5f);

        // ---- Arms hang dead, then come up for you, one higher than the other ----
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f, sway = Mathf.Sin(clock * 1.1f + i * 2f), claw = Mathf.PerlinNoise(clock * 5f, i * 7f) - 0.5f;
            upperArm[i].localRotation = Quaternion.Euler(sway * 3f - (i == 0 ? 78f : 62f) * grab, side * -14f * grab, side * -6f * grab);
            foreArm[i].localRotation = Quaternion.Euler(sway * 2f + (i == 0 ? 8f : -18f) * grab + claw * 10f * grab, 0f, 0f);
            hand[i].localRotation = Quaternion.Euler((-25f + claw * 50f) * grab, claw * 20f, 0f);
            if (crawl > 0f)
            {
                // One hand reaches out while the other pulls.
                float pull = Mathf.Sin(clock * 3.1f + i * Mathf.PI);
                upperArm[i].localRotation = Quaternion.Slerp(upperArm[i].localRotation, Quaternion.Euler(-128f - 34f * pull, side * -10f, 0f), crawl);
                foreArm[i].localRotation = Quaternion.Slerp(foreArm[i].localRotation, Quaternion.Euler(-8f + 26f * pull, 0f, 0f), crawl);
                hand[i].localRotation = Quaternion.Slerp(hand[i].localRotation, Quaternion.Euler(-30f - claw * 40f, 0f, 0f), crawl);
            }
        }

        // ---- Head: tilted when she watches, with a broken twitch ----
        look = Mathf.MoveTowards(look, lookAt.HasValue ? 1f : 0f, dt * 2.5f);
        if (lookAt.HasValue)
        {
            var e = (Quaternion.Inverse(chest.rotation) * Quaternion.LookRotation(lookAt.Value - face.position)).eulerAngles;
            yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -65f, 65f);
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -30f, 30f);
        }
        float twitch = Mathf.PerlinNoise(clock * 5f, 1f) > 0.68f ? Mathf.PerlinNoise(clock * 45f, 2f) - 0.5f : 0f;
        float tilt = lunging ? 0f : Mathf.Lerp(0f, 17f, look) * (1f - 0.6f * grab);
        neck.localRotation = Quaternion.Euler(Mathf.Lerp(16f, pitch, look), yaw * look + twitch * 12f, tilt + twitch * (lunging ? 14f : 42f));

        if (crawl > 0f) neck.localRotation = Quaternion.Slerp(neck.localRotation, Quaternion.Euler(-68f, twitch * 14f, 14f + twitch * 40f), crawl);

        // ---- The scream: the mouth stretches further than it should ----
        jawNow = Mathf.Lerp(jawNow, jawOpen, 1f - Mathf.Exp(-18f * dt));
        jaw.localPosition = jawHome + Vector3.down * jawNow * 0.0011f;

        if (lunging) transform.position += headAt.Value - face.position;
    }
}