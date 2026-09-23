using UnityEngine;

public class GlobalStringConfig
{
    public const string ANIM_RUN = "Run";
    public const string ANIM_IDLE = "Idle";
    public const string ANIM_RUMBLING = "Rumbling";
    public const string ANIM_BRAKE = "Brake";
    public const string ANIM_RUMBLING_REVERSE = "RumblingReverse";
    public static readonly int ANIM_RUMBLING_HASH = Animator.StringToHash(ANIM_RUMBLING);
    public static readonly int ANIM_BRAKE_HASH = Animator.StringToHash(ANIM_BRAKE);
    public static readonly int ANIM_RUMBLING_REVERSE_HASH = Animator.StringToHash(ANIM_RUMBLING_REVERSE);

    public const string LAYER_HUMAN = "Human";
    public const string LAYER_CAR = "Car";
    public const string LAYER_IGNORE_RAYCAST = "Ignore Raycast";
    public const string LAYER_WALL = "Wall";
}

