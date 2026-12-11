using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public abstract class MoveController : MonoBehaviour, IMove
{
    public ActorSnapshot Snapshot { get; private set; }
    
    public float WalkSpeed => Actor.GetWalkSpeed();
    public float RotSpeed => Actor.GetRotationSpeed();
    public float Acceleration => Actor.GetAcceleration();

    protected Actor Actor { get; private set; }

    CharacterController controller;
    float gVelocity;
    Vector3 currentVelocity;

    void Awake()
    {
        if (!TryGetComponent(out Actor actor))
        {
            MyDebug.LogError($"Cannot find Actor component on {gameObject.name}");
            enabled = false;
            return;
        }

        Actor = actor;
        controller = GetComponent<CharacterController>();
    }

    public void Init(ActorData data)
    {
    }

    public virtual void Apply(ActorSnapshot snapshot)
    {
        Snapshot = snapshot;

        if (snapshot.State.IsStationary())
            currentVelocity = Vector3.zero;
        else if (snapshot.State != ActorState.Move)
            ResetMotion();
    }

    public virtual bool CanProcess()
    {
        return isActiveAndEnabled && Actor.CanAct;
    }

    public abstract void Process();

    protected void MoveWithVelocity(Vector3 targetVelocity)
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (controller == null)
            return;

        currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, Acceleration * Time.deltaTime);

        if (IsGrounded())
        {
            // 허공답보를 막기 위한 보정
            gVelocity = GlobalValues.GroundedForce;
        }
        else
        {
            gVelocity += GlobalValues.Gravity * Time.deltaTime;
        }

        var motion = currentVelocity;
        motion.y = gVelocity;

        controller.Move(motion * Time.deltaTime);
    }

    protected void SyncTransform(Vector3 position, Quaternion rotation)
    {
        SetTransformPose(position, rotation);
        ResetMotion();
    }

    protected void SetTransformPose(Vector3 position, Quaternion rotation)
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (controller == null)
        {
            transform.SetPositionAndRotation(position, rotation);
            return;
        }

        var wasEnabled = controller.enabled;
        if (wasEnabled)
            controller.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        if (wasEnabled)
            controller.enabled = true;
    }

    protected void ResetMotion()
    {
        gVelocity = 0f;
        currentVelocity = Vector3.zero;
    }

    protected void Rotate(Quaternion targetRot)
    {
        var dot = Quaternion.Dot(transform.rotation, targetRot);
        if (dot >= GlobalValues.RotationAlignmentDotThreshold)
            return;
        
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, RotSpeed * Time.deltaTime);
    }

    bool IsGrounded() => controller.isGrounded && gVelocity < 0;
}
