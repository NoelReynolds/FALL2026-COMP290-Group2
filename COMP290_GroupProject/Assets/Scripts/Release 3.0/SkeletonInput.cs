using UnityEngine;

public enum AbilitySlot { E = 0, R = 1, F = 2, C = 3 }

[DisallowMultipleComponent]
public class SkeletonInput : MonoBehaviour
{
    public static bool Locked { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Locked = false; }

    [Header("Keyboard")]
    public KeyCode moveLeft = KeyCode.A;
    public KeyCode moveRight = KeyCode.D;
    public KeyCode flyUp = KeyCode.W;
    public KeyCode flyDown = KeyCode.S;
    public KeyCode jump = KeyCode.Space;
    public KeyCode run = KeyCode.LeftShift;
    public KeyCode runAlt = KeyCode.RightShift;
    public KeyCode shield = KeyCode.Q;
    public KeyCode nova = KeyCode.LeftControl;
    public KeyCode novaAlt = KeyCode.RightControl;
    public KeyCode transformForm = KeyCode.T;

    [Header("Keyboard: ambrosia attacks")]
    public KeyCode slotE = KeyCode.E;
    public KeyCode slotR = KeyCode.R;
    public KeyCode slotF = KeyCode.F;
    public KeyCode slotC = KeyCode.C;

    [Header("Mouse (0 = left, 1 = right)")]
    public int attack1MouseButton = 0;
    public int attack2MouseButton = 1;

    [Header("Controller (Xbox layout, Windows numbering)")]
    [Tooltip("Left stick axis names from Edit > Project Settings > Input Manager.")]
    public string horizontalAxis = "Horizontal";
    public string verticalAxis = "Vertical";
    [Range(0.1f, 0.9f)] public float stickDeadzone = 0.35f;

    public KeyCode padJump = KeyCode.JoystickButton0;          // A
    public KeyCode padRun = KeyCode.JoystickButton1;           // B
    public KeyCode padAttack1 = KeyCode.JoystickButton2;       // X
    public KeyCode padAttack2 = KeyCode.JoystickButton3;       // Y
    public KeyCode padShield = KeyCode.JoystickButton4;        // LB
    public KeyCode padAbilityModifier = KeyCode.JoystickButton5; // RB (hold)
    public KeyCode padTransform = KeyCode.JoystickButton9;     // R3

    [Header("Controller: ambrosia attacks (while holding the modifier)")]
    public KeyCode padSlotE = KeyCode.JoystickButton2;         // RB + X
    public KeyCode padSlotR = KeyCode.JoystickButton3;         // RB + Y
    public KeyCode padSlotF = KeyCode.JoystickButton1;         // RB + B
    public KeyCode padSlotC = KeyCode.JoystickButton0;         // RB + A

    private bool horizontalAxisOk;
    private bool verticalAxisOk;
    private bool prevNovaHeld;

    private void Awake()
    {
        horizontalAxisOk = AxisExists(horizontalAxis);
        verticalAxisOk = AxisExists(verticalAxis);
    }

    private void LateUpdate()
    {
        prevNovaHeld = NovaHeld;
    }

    private bool AxisExists(string axisName)
    {
        try { Input.GetAxisRaw(axisName); return true; }
        catch (System.ArgumentException)
        {
            Debug.LogWarning($"Input axis '{axisName}' isn't set up in the Input Manager, " +
                             "so the controller stick won't work. Buttons still will.", this);
            return false;
        }
    }

    private bool Modifier => Input.GetKey(padAbilityModifier);

    // ------------------------------------------------------------------
    // MOVEMENT
    // ------------------------------------------------------------------

    public float MoveX
    {
        get
        {
            if (Locked) return 0f;

            float x = 0f;
            if (Input.GetKey(moveLeft)) x -= 1f;
            if (Input.GetKey(moveRight)) x += 1f;
            if (x != 0f) return x;

            if (horizontalAxisOk)
            {
                float stick = Input.GetAxisRaw(horizontalAxis);
                if (Mathf.Abs(stick) > stickDeadzone) return Mathf.Sign(stick);
            }
            return 0f;
        }
    }

    public float MoveY
    {
        get
        {
            if (Locked) return 0f;

            if (Input.GetKey(flyUp)) return 1f;
            if (Input.GetKey(flyDown)) return -1f;

            if (verticalAxisOk)
            {
                float stick = Input.GetAxisRaw(verticalAxis);
                if (Mathf.Abs(stick) > stickDeadzone) return Mathf.Sign(stick);
            }
            return 0f;
        }
    }

    // ------------------------------------------------------------------
    // BASIC ACTIONS
    // ------------------------------------------------------------------

    public bool JumpDown =>
        !Locked && (Input.GetKeyDown(jump) || (Input.GetKeyDown(padJump) && !Modifier));

    public bool RunHeld =>
        !Locked && (Input.GetKey(run) || Input.GetKey(runAlt) ||
                    (Input.GetKey(padRun) && !Modifier));

    public bool Attack1Down =>
        !Locked && (Input.GetMouseButtonDown(attack1MouseButton) ||
                    (Input.GetKeyDown(padAttack1) && !Modifier));

    public bool Attack2Down =>
        !Locked && (Input.GetMouseButtonDown(attack2MouseButton) ||
                    (Input.GetKeyDown(padAttack2) && !Modifier));

    public bool ShieldHeld =>
        !Locked && (Input.GetKey(shield) || (Input.GetKey(padShield) && !Modifier));

    public bool TransformHeld =>
        !Locked && (Input.GetKey(transformForm) || Input.GetKey(padTransform));

    // ------------------------------------------------------------------
    // AMBROSIA MOVES
    // ------------------------------------------------------------------

    public bool AbilityDown(AbilitySlot slot)
    {
        if (Locked) return false;

        KeyCode key, pad;
        switch (slot)
        {
            case AbilitySlot.E: key = slotE; pad = padSlotE; break;
            case AbilitySlot.R: key = slotR; pad = padSlotR; break;
            case AbilitySlot.F: key = slotF; pad = padSlotF; break;
            default:            key = slotC; pad = padSlotC; break;
        }

        return Input.GetKeyDown(key) || (Modifier && Input.GetKeyDown(pad));
    }

    public bool NovaHeld =>
        !Locked && (Input.GetKey(nova) || Input.GetKey(novaAlt) ||
                    (Input.GetKey(padShield) && Input.GetKey(padAbilityModifier)));

    public bool NovaDown => NovaHeld && !prevNovaHeld;
}
