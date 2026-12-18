using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Game controller input (Xbox, PlayStation and other gamepads). Read alongside the keyboard and mouse,
/// so both work at any time. "Used" says which one the player touched last, so prompts can show the right button.
/// </summary>
public static class Pad
{
    static Gamepad G => Gamepad.current;
    static int frame = -1;
    static Vector2Int held;
    static float repeatAt;

    /// <summary>True when the controller was used more recently than the keyboard or mouse.</summary>
    public static bool Used { get; private set; }
    public static bool Any => G != null;

    /// <summary>One step in the menus or on a keypad: from the d-pad or a tilted stick, repeating while held.</summary>
    public static Vector2Int Nav { get; private set; }

    static void Refresh()
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        Nav = Vector2Int.zero;
        var g = G;
        var k = Keyboard.current;
        var m = Mouse.current;
        if (k != null && k.anyKey.wasPressedThisFrame || m != null && (m.delta.ReadValue().sqrMagnitude > 4f || m.leftButton.wasPressedThisFrame)) Used = false;
        if (g == null) { held = Vector2Int.zero; return; }

        var stick = g.leftStick.ReadValue() + g.dpad.ReadValue();
        var dir = new Vector2Int(Mathf.Abs(stick.x) > 0.6f ? (int)Mathf.Sign(stick.x) : 0, Mathf.Abs(stick.y) > 0.6f ? (int)Mathf.Sign(stick.y) : 0);
        if (dir != held) { Nav = dir; repeatAt = Time.unscaledTime + 0.4f; }
        else if (dir != Vector2Int.zero && Time.unscaledTime > repeatAt) { Nav = dir; repeatAt = Time.unscaledTime + 0.13f; }
        held = dir;

        foreach (var c in g.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame) { Used = true; break; }
        if (g.leftStick.ReadValue().sqrMagnitude > 0.2f || g.rightStick.ReadValue().sqrMagnitude > 0.2f) Used = true;
    }

    static bool Down(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> button) { Refresh(); return G != null && button(G).wasPressedThisFrame; }

    public static Vector2 Move { get { Refresh(); return G != null ? G.leftStick.ReadValue() : Vector2.zero; } }
    /// <summary>Right stick, with a small dead zone and a curve so slow aiming is easy.</summary>
    public static Vector2 Look
    {
        get
        {
            Refresh();
            if (G == null) return Vector2.zero;
            var v = G.rightStick.ReadValue();
            return v.magnitude < 0.12f ? Vector2.zero : v * v.magnitude;
        }
    }
    public static bool Run { get { Refresh(); return G != null && (G.leftTrigger.isPressed || G.leftStickButton.isPressed); } }

    public static bool Use => Down(g => g.buttonSouth);       // A, or cross
    public static bool Back => Down(g => g.buttonEast);       // B, or circle
    public static bool Erase => Down(g => g.buttonWest);      // X, or square
    public static bool Torch => Down(g => g.buttonNorth);     // Y, or triangle
    public static bool Throw => Down(g => g.rightTrigger) || Down(g => g.rightShoulder);
    public static bool Notes => Down(g => g.selectButton);    // View, or Share
    public static bool Pause => Down(g => g.startButton);     // Menu, or Options
    public static bool PrevPage => Down(g => g.leftShoulder);
    public static bool NextPage => Down(g => g.rightShoulder);
}
