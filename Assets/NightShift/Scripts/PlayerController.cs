using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>First person movement, torch, stamina, noise and interaction.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public Camera cam;
    public Light torch;
    public Carry carry;

    [Header("Speeds (metres per second)")]
    public float walkSpeed = 2.7f;
    public float runSpeed = 5.3f;
    public float mouseSensitivity = 0.09f;

    [Header("Torch")]
    [Tooltip("Seconds of light from one battery.")] public float secondsPerBattery = 150f;
    public const int MaxBatteries = 4;

    public bool Frozen { get; set; }
    /// <summary>Cuts the beam for a moment without switching the torch off. Used by scares.</summary>
    public bool TorchCut { get; set; }
    public bool HasTorch { get; private set; }
    public bool TorchOn => torch.enabled;
    /// <summary>Charge of the battery in the torch, 0 to 100.</summary>
    public float Battery { get; private set; }
    /// <summary>All batteries, counting the one in the torch. They are light, and the last thing left to throw.</summary>
    public int Batteries { get; private set; }
    public float Stamina { get; private set; } = 1f;
    /// <summary>How far the player can be heard right now, in metres. Standing still is silent.</summary>
    public float Noise => Time.time < noiseUntil ? noise : 0f;
    float noise, noiseUntil;
    public Interactable HidingIn { get; private set; }
    public bool Hidden => HidingIn != null;
    public Vector3 Eye => cam.transform.position;

    CharacterController body;
    float pitch, fall, stride, baseIntensity, flickerUntil, eyeHeight = 1.65f;
    bool winded, torchWasOn;
    int lastStep, foot = 1;
    float close = 1f;
    Interactable target;

    void Awake()
    {
        body = GetComponent<CharacterController>();
        body.height = 1.8f;
        body.center = Vector3.up * 0.9f;
        body.minMoveDistance = 0f; // otherwise slow movement is ignored at very high frame rates
        baseIntensity = torch.intensity;
        torch.enabled = false;
    }

    void Update()
    {
        UpdateTorch();
        if (Frozen || HUD.I.KeyUsed || Time.timeScale == 0f || (Keyboard.current == null || Mouse.current == null) && !Pad.Any)
        {
            HUD.I.Prompt(null);
            return;
        }

        Look();
        if (!Hidden) Move();
        FindTarget();

        var keys = Keyboard.current;
        var mouse = Mouse.current;
        if ((keys != null && keys.fKey.wasPressedThisFrame || Pad.Torch) && HasTorch) ToggleTorch();
        if (keys != null && keys.eKey.wasPressedThisFrame || mouse != null && mouse.leftButton.wasPressedThisFrame || Pad.Use)
        {
            if (Hidden) LeaveHiding();
            else if (target != null) GameDirector.I.Use(target);
        }
        if ((mouse != null && mouse.rightButton.wasPressedThisFrame || Pad.Throw) && !Hidden && !carry.Throw()) ThrowBattery();
    }

    void Look()
    {
        float speed = Mathf.Lerp(0.25f, 1.75f, GameMenu.Mouse01);
        var d = (Mouse.current != null ? Mouse.current.delta.ReadValue() * mouseSensitivity : Vector2.zero) * speed;
        d += new Vector2(170f, 120f) * Pad.Look * speed * Time.deltaTime; // degrees a second at full tilt
        transform.Rotate(0, d.x, 0);
        pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    void Move()
    {
        var k = Keyboard.current;
        bool Held(Key key) => k != null && k[key].isPressed;
        var input = new Vector2(
            (Held(Key.D) ? 1 : 0) - (Held(Key.A) ? 1 : 0),
            (Held(Key.W) ? 1 : 0) - (Held(Key.S) ? 1 : 0)) + Pad.Move;
        input = Vector2.ClampMagnitude(input, 1f);

        bool moving = input.sqrMagnitude > 0.01f;
        if (Stamina <= 0f) winded = true;
        if (Stamina > 0.35f) winded = false;
        bool running = moving && !winded && input.y > 0 && (Held(Key.LeftShift) || Pad.Run);
        Stamina = Mathf.Clamp01(Stamina + Time.deltaTime * (running ? -0.16f : 0.12f));

        float speed = running ? runSpeed : walkSpeed;
        fall = body.isGrounded ? -1f : fall - 15f * Time.deltaTime;
        var v = (transform.right * input.x + transform.forward * input.y) * speed;
        v.y = fall;
        body.Move(v * Time.deltaTime);

        if (moving)
        {
            stride += speed * Time.deltaTime;
            if (stride > (running ? 2.1f : 1.5f))
            {
                stride = 0f;
                // Recorded shoes on tiles: left, right, and never the same step twice in a row.
                lastStep = (lastStep + Random.Range(1, 10)) % 10;
                foot = -foot;
                Sfx.At((running ? "run" : "walk") + lastStep, transform.position + transform.right * 0.2f * foot,
                       running ? 1f : 0.65f, Random.Range(0.95f, 1.05f));
                noise = running ? Monster.RunNoise : Monster.WalkNoise;
                noiseUntil = Time.time + 0.7f;
                Monster.Hear(transform.position, noise);
            }
        }

        eyeHeight = Mathf.MoveTowards(eyeHeight, 1.65f, Time.deltaTime * 4f);
        float bob = moving ? Mathf.Sin(stride * Mathf.PI * 1.3f) * (running ? 0.05f : 0.025f) : 0f;
        cam.transform.localPosition = new Vector3(0, eyeHeight + bob, 0);
    }

    void FindTarget()
    {
        target = null;
        if (Hidden) { HUD.I.Prompt("E   Get out"); return; }
        var ray = new Ray(Eye, cam.transform.forward);
        if (Physics.Raycast(ray, out var hit, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
            || Physics.SphereCast(ray, 0.12f, out hit, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            target = hit.collider.GetComponentInParent<Interactable>();
        if (target != null && target.Stock != null) target.Stock.Aim(ray);
        string text = target != null ? GameDirector.I.PromptFor(target) : null;
        if (text == null) target = null;
        HUD.I.Prompt(text);
    }

    // ---- Torch ----
    public void GiveTorch() { HasTorch = true; Batteries = 2; Battery = 100f; SetTorch(true); }

    public void AddBattery()
    {
        if (Batteries >= MaxBatteries) return;
        if (Batteries++ == 0) { Battery = 100f; SetTorch(true); }
    }

    /// <summary>With nothing else left, the batteries are thrown: spares first, then the one in the torch.</summary>
    void ThrowBattery()
    {
        if (!HasTorch || Batteries == 0) return;
        Batteries--;
        carry.Launch(carry.catalog.IndexOf("battery"));
        if (Batteries > 0) return;
        Battery = 0f;
        SetTorch(false);
        HUD.I.Say("That was the last battery. I can't see anything.", 4f);
    }
    public void FlickerTorch(float seconds) { flickerUntil = Time.time + seconds; }
    void ToggleTorch() { SetTorch(!torch.enabled); }

    void SetTorch(bool on)
    {
        torch.enabled = on && Battery > 0f;
        Sfx.Flat("click", 0.5f);
    }

    void UpdateTorch()
    {
        if (!torch.enabled) return;
        Battery = Mathf.Max(0f, Battery - 100f / secondsPerBattery * Time.deltaTime);
        if (Battery <= 0f)
        {
            Batteries--;
            if (Batteries > 0)
            {
                Battery = 100f;
                FlickerTorch(0.9f);
                Sfx.Flat("click", 0.6f);
                HUD.I.Say(Batteries == 1 ? "New battery in. That's the last one." : "New battery in.", 3f);
            }
            else
            {
                SetTorch(false);
                HUD.I.Say("The torch is dead. I need batteries.", 4f);
                return;
            }
        }
        bool unstable = Time.time < flickerUntil || Battery < 12f;
        float target01 = unstable ? Mathf.PerlinNoise(Time.time * 18f, 0f) > 0.45f ? 1f : 0.08f : 1f;
        // The beam dims as she gets close, which also stops her face being washed out.
        float near = Monster.I.Visible ? Mathf.Lerp(0.16f, 1f, Mathf.InverseLerp(0.8f, 6f, Vector3.Distance(Eye, Monster.I.head.position))) : 1f;
        // Eyes adjust: the beam eases off when it is right up against something, so you can read it.
        float reach = Physics.SphereCast(cam.transform.position, 0.12f, cam.transform.forward, out var wallHit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? wallHit.distance + 0.12f : 4f;
        close = Mathf.Lerp(close, Mathf.Clamp(reach * reach / 11f, 0.05f, 1f), 1f - Mathf.Exp(-12f * Time.deltaTime));
        torch.intensity = TorchCut ? 0f : close * near * baseIntensity * target01 * Mathf.Lerp(0.45f, 1f, Battery / 40f);
    }

    // ---- Hiding ----
    public void Hide(Interactable spot)
    {
        HidingIn = spot;
        body.enabled = false;
        transform.SetPositionAndRotation(spot.insidePoint.position, spot.insidePoint.rotation);
        eyeHeight = 1.5f;
        cam.transform.localPosition = Vector3.up * eyeHeight;
        torchWasOn = torch.enabled;
        torch.enabled = false;
        Sfx.At("creak", transform.position, 0.4f, 1.5f);
        HUD.I.Slits(true);
    }

    public void LeaveHiding()
    {
        if (!Hidden) return;
        var p = HidingIn.insidePoint;
        HidingIn = null;
        HUD.I.Slits(false);
        Sfx.At("creak", transform.position, 0.4f, 1.5f);
        Teleport(p.position + p.forward * 1f, p.eulerAngles.y);
        torch.enabled = torchWasOn && Battery > 0f;
    }

    public void Teleport(Vector3 pos, float yaw)
    {
        if (Hidden) { HidingIn = null; HUD.I.Slits(false); torch.enabled = torchWasOn && Battery > 0f; }
        body.enabled = false;
        pos.y = 0.05f;
        transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        pitch = 0f;
        eyeHeight = 1.65f;
        cam.transform.localPosition = Vector3.up * eyeHeight;
        cam.transform.localRotation = Quaternion.identity;
        body.enabled = true;
    }
}
