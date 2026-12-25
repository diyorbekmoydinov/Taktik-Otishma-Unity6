using UnityEngine;

/// <summary>
/// Yengil Animator ko'prigi (Zero-GC Update):
/// PlayerMovement holatlarini Humanoid Animator parametrlariga uzatadi.
/// </summary>
public class PlayerAnimatorBridge : MonoBehaviour
{
    public PlayerMovement movement;
    public Animator animator;
    public float dampTime = 0.08f;
    public float ungroundedGrace = 0.12f;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VerticalVelHash = Animator.StringToHash("VerticalVel");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
    private static readonly int JumpHash = Animator.StringToHash("Jump");

    private float lastProcessedJumpTime = -10f;
    private float ungroundedTimer;

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (movement == null || animator == null) return;

        float dt = Time.deltaTime;
        bool justJumped = movement.LastJumpTime > lastProcessedJumpTime;
        if (justJumped)
        {
            lastProcessedJumpTime = movement.LastJumpTime;
            ungroundedTimer = ungroundedGrace;
            animator.SetTrigger(JumpHash);
        }

        bool grounded;
        if (movement.IsGrounded && !justJumped)
        {
            ungroundedTimer = 0f;
            grounded = true;
        }
        else
        {
            ungroundedTimer += dt;
            grounded = ungroundedTimer < ungroundedGrace;
        }

        animator.SetFloat(MoveXHash, movement.LocalMoveX, dampTime, dt);
        animator.SetFloat(MoveZHash, movement.LocalMoveZ, dampTime, dt);
        animator.SetFloat(SpeedHash, movement.CurrentSpeed);
        animator.SetFloat(VerticalVelHash, movement.VerticalVelocity);
        animator.SetBool(IsGroundedHash, grounded);
        animator.SetBool(IsCrouchingHash, movement.IsCrouching);
        animator.SetBool(IsAimingHash, movement.IsAiming);
    }
}
