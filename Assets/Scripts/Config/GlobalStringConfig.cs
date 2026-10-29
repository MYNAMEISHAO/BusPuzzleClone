using UnityEngine;

public class GlobalStringConfig
{
    //Human
    public static readonly int HUMAN_IDLE_TRIGGER = Animator.StringToHash("Idle");
    public static readonly int HUMAN_RUN_TRIGGER = Animator.StringToHash("Run");
    public static readonly int HUMAN_JUMP_TRIGGER = Animator.StringToHash("Jump");
    public static readonly int HUMAN_IDLE_STATE = Animator.StringToHash("Cube_idle_stand");
    public static readonly int HUMAN_RUN_STATE = Animator.StringToHash("Cube_run");
    public static readonly int HUMAN_JUMP_STATE = Animator.StringToHash("Cube_jump");
    //SLOT
    public const string ANIM_SLOT_BLINK = "Blink";
    public static readonly int ANIM_SLOT_BLINK_HASH = Animator.StringToHash(ANIM_SLOT_BLINK);

    //Car
    public const string ANIM_IDLE = "Idle";
    public const string ANIM_SHAKE = "Shake";
    public const string ANIM_SHAKE_LEFT = "ShakeLeft";
    public const string ANIM_SHAKE_RIGHT = "ShakeRight";
    public const string ANIM_BOOL_SHAKE_LEFT = "boolShakeLeft";
    public static readonly int ANIM_SHAKE_HASH = Animator.StringToHash(ANIM_SHAKE);
    public static readonly int ANIM_SHAKE_LEFT_HASH = Animator.StringToHash(ANIM_SHAKE_LEFT);
    public static readonly int ANIM_SHAKE_RIGHT_HASH = Animator.StringToHash(ANIM_SHAKE_RIGHT);
    public static readonly int ANIM_BOOL_SHAKE_LEFT_HASH = Animator.StringToHash(ANIM_BOOL_SHAKE_LEFT);
    public const string ANIM_PARKING = "Parking";
    public const string ANIM_PARKING_REVERSE = "ParkingReverse";
    public static readonly int ANIM_PARKING_HASH = Animator.StringToHash(ANIM_PARKING);
    public static readonly int ANIM_PARKING_REVERSE_HASH = Animator.StringToHash(ANIM_PARKING_REVERSE);
    public const string ANIM_RUMBLING = "Rumbling";
    public const string ANIM_BRAKE = "Brake";
    public const string ANIM_BRAKE_REVERSE = "BrakeReverse";
    public const string ANIM_BOUNCE = "Bounce";
    public static readonly int ANIM_RUMBLING_HASH = Animator.StringToHash(ANIM_RUMBLING);
    public static readonly int ANIM_BRAKE_HASH = Animator.StringToHash(ANIM_BRAKE);
    public static readonly int ANIM_BRAKE_REVERSE_HASH = Animator.StringToHash(ANIM_BRAKE_REVERSE);
    public static readonly int ANIM_BOUNCE_HASH = Animator.StringToHash(ANIM_BOUNCE);

    public const string LAYER_HUMAN = "Human";
    public const string LAYER_WALL = "Wall";
}
