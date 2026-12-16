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
    public float crouchSpeed = 1.4f;
    public float mouseSensitivity = 0.09f;

    [Header("Torch")]
    public float batteryDrainPerSecond = 0.35f;

    public bool Frozen { get; set; }
    /// <summary>Cuts the beam for a moment without switching the torch off. Used by scares.</summary>
    public bool TorchCut { get; set; }
    public bool HasTorch { get; private set; }
    public bool TorchOn => torch.enabled;
    public float Battery { get; private set; } = 100f;
    public float Stamina { get; private set; } = 1f;
    public bool Crouching { get; private set; }
    public Interactable HidingIn { get; private set; }
    public bool Hidden => HidingIn != null;
    public Vector3 Eye => cam.transform.position;

    CharacterController body;
    float pitch, fall, stride, baseIntensity, flickerUntil, eyeHeight = 1.65f;
    bool winded, torchWasOn;
    float close = 1f;
    Interactable target;

    void Awake()
    {
        body = GetComponent<CharacterController>();
        body.minMoveDistance = 0f; // otherwise slow movement is ignored at very high frame rates
        baseIntensity = torch.intensity;
        torch.enabled = false;
    }

    void Update()
    {
        UpdateTorch();
        if (Frozen || HUD.I.KeyUsed || Time.timeScale == 0f || Keyboard.current == null || Mouse.current == null)
        {
            HUD.I.Prompt(null);
            return;
        }

        Look();
        if (!Hidden) Move();
        FindTarget();

        var keys = Keyboard.current;
        if (keys.fKey.wasPressedThisFrame && HasTorch) ToggleTorch();
        if (keys.eKey.wasPressedThisFrame)
        {
            if (Hidden) LeaveHiding();
            else if (target != null) GameDirector.I.Use(target);
        }
        if (Mouse.current.leftButton.wasPressedThisFrame && !Hidden) carry.Throw();
    }

    void Look()
    {
        var d = Mouse.current.delta.ReadValue() * mouseSensitivity * Mathf.Lerp(0.25f, 1.75f, GameMenu.Mouse01);
        transform.Rotate(0, d.x, 0);
        pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    void Move()
    {
        var k = Keyboard.current;
        var input = new Vector2(
            (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
            (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
        input = Vector2.ClampMagnitude(input, 1f);

        bool wantsCrouch = k.leftCtrlKey.isPressed || k.cKey.isPressed;
        // Stay crouched when something is overhead, such as a half-raised shutter.
        if (!wantsCrouch && Crouching)
            wantsCrouch = Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.28f, Vector3.up, out _, 1.1f,
                                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Crouching = wantsCrouch;
        body.height = Crouching ? 1f : 1.8f;
        body.center = Vector3.up * body.height / 2f;

        bool moving = input.sqrMagnitude > 0.01f;
        if (Stamina <= 0f) winded = true;
        if (Stamina > 0.35f) winded = false;
        bool running = moving && !Crouching && !winded && input.y > 0 && k.leftShiftKey.isPressed;
        Stamina = Mathf.Clamp01(Stamina + Time.deltaTime * (running ? -0.16f : 0.12f));

        float speed = Crouching ? crouchSpeed : running ? runSpeed : walkSpeed;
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
                Sfx.At("step", transform.position, Crouching ? 0.12f : running ? 0.9f : 0.4f, Random.Range(0.85f, 1.15f));
                if (!Crouching) Monster.Hear(transform.position, running ? 13f : 4.5f);
            }
        }

        float targetEye = Crouching ? 0.85f : 1.65f;
        eyeHeight = Mathf.MoveTowards(eyeHeight, targetEye, Time.deltaTime * 4f);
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
    public void GiveTorch() { HasTorch = true; SetTorch(true); }
    public void AddBattery(float amount) { Battery = Mathf.Min(100f, Battery + amount); }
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
        Battery = Mathf.Max(0f, Battery - batteryDrainPerSecond * Time.deltaTime);
        bool unstable = Time.time < flickerUntil || Battery < 12f;
        float target01 = unstable ? Mathf.PerlinNoise(Time.time * 18f, 0f) > 0.45f ? 1f : 0.08f : 1f;
        // The beam dims as she gets close, which also stops her face being washed out.
        float near = Monster.I.Visible ? Mathf.Lerp(0.16f, 1f, Mathf.InverseLerp(0.8f, 6f, Vector3.Distance(Eye, Monster.I.head.position))) : 1f;
        // Eyes adjust: the beam eases off when it is right up against something, so you can read it.
        float reach = Physics.SphereCast(cam.transform.position, 0.12f, cam.transform.forward, out var wallHit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? wallHit.distance + 0.12f : 4f;
        close = Mathf.Lerp(close, Mathf.Clamp(reach * reach / 11f, 0.05f, 1f), 1f - Mathf.Exp(-12f * Time.deltaTime));
        torch.intensity = TorchCut ? 0f : close * near * baseIntensity * target01 * Mathf.Lerp(0.45f, 1f, Battery / 40f);
        if (Battery <= 0f) SetTorch(false);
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
