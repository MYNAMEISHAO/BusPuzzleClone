using UnityEngine;

public class GlobalStringConfig
{
    //Human
    public const string ANIM_RUN = "Run";
    public const string ANIM_IDLE = "Idle";
    public const string ANIM_SLOT_BLINK = "Blink";
    public static readonly int ANIM_SLOT_BLINK_HASH = Animator.StringToHash(ANIM_SLOT_BLINK);

    //Car
    public const string ANIM_PARKING = "Parking";
    public const string ANIM_PARKING_REVERSE = "ParkingReverse";
    public static readonly int ANIM_PARKING_HASH = Animator.StringToHash(ANIM_PARKING);
    public static readonly int ANIM_PARKING_REVERSE_HASH = Animator.StringToHash(ANIM_PARKING_REVERSE);
    public const string ANIM_RUMBLING = "Rumbling";
    public const string ANIM_BRAKE = "Brake";
    public static readonly int ANIM_RUMBLING_HASH = Animator.StringToHash(ANIM_RUMBLING);
    public static readonly int ANIM_BRAKE_HASH = Animator.StringToHash(ANIM_BRAKE);

    public const string LAYER_HUMAN = "Human";
    public const string LAYER_CAR = "Car";
    public const string LAYER_IGNORE_RAYCAST = "Ignore Raycast";
    public const string LAYER_WALL = "Wall";
}

