using UnityEngine;

public class GlobalStringConfig
{
    //Human
    public const string ANIM_RUN = "Run";
    public const string ANIM_IDLE = "Idle";

    //SLOT
    public const string ANIM_SLOT_BLINK = "Blink";
    public static readonly int ANIM_SLOT_BLINK_HASH = Animator.StringToHash(ANIM_SLOT_BLINK);

    //Car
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
    public static readonly int ANIM_RUMBLING_HASH = Animator.StringToHash(ANIM_RUMBLING);
    public static readonly int ANIM_BRAKE_HASH = Animator.StringToHash(ANIM_BRAKE);
    public static readonly int ANIM_BRAKE_REVERSE_HASH = Animator.StringToHash(ANIM_BRAKE_REVERSE);

    public const string LAYER_HUMAN = "Human";
    public const string LAYER_WALL = "Wall";
}

