using FakeServer;
using System;
using R3;
using UnityEngine;

[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(LocalMoveController))]
public class PlayerInput : MonoBehaviour
{
    const int BasicAttackSkillID = 0;

    Camera Cam => Camera.main;

    ComboAttackState attackState;
    Player player;
    ActorScanner scanner;
    Actor target;
    LocalMoveController localMoveController;
    SkillController skillController;

    void Start()
    {
        if (gameObject.TryGetComponent<Player>(out var p))
        {
            player = p;
            localMoveController = GetComponent<LocalMoveController>();
            skillController = GetComponent<SkillController>();

            if (!gameObject.TryGetComponent(out scanner))
            {
                MyDebug.LogError($"Cannot find ActorScanner component on {gameObject.name}");
                enabled = false;
                return;
            }

            player.OnSpawned.Subscribe(_ => ResetInputState()).AddTo(this);
            player.OnSnapshotChanged
                .Select(snapshot => snapshot.State)
                .DistinctUntilChanged()
                .Where(state => state == ActorState.Skill)
                .Subscribe(_ => ResetInputState())
                .AddTo(this);
            
            ResetInputState();
        }
        else
        {
            MyDebug.LogError("Cannot find player in scene!");
            enabled = false;
        }
    }

    void OnDisable()
    {
        if (player != null)
            ResetInputState();
    }

    void ResetInputState()
    {
        attackState = default;
        attackState.Init(player.GetAttackTimings(), player.GetAttackCooldown());
        target = null;
    }

    void Update()
    {
        if (player == null || !player.CanAct)
            return;

        if (player.Snapshot.IsUninterruptible)
            return;

        Span<PlayerInputCommand> commands = stackalloc PlayerInputCommand[]
        {
            EvaluateSkillCommand(priority: 5),
            EvaluateAttackCommand(priority: 4, out var evaluatedAttackState),
            // EvaluateJumpCommand(priority: 3, evaluatedAttackState.IsAttacking),
            EvaluateMoveCommand(priority: 2)
        };

        var finalCommand = SelectFinalCommand(commands);
        SubmitFinalCommand(finalCommand, evaluatedAttackState);
    }

    PlayerInputCommand SelectFinalCommand(ReadOnlySpan<PlayerInputCommand> commands)
    {
        var finalCommand = new PlayerInputCommand
        {
            Priority = -1,
            State = ActorState.Idle,
            MoveDirection = Vector3.zero,
            LookRotation = transform.rotation
        };

        for (var i = 0; i < commands.Length; i++)
        {
            if (!commands[i].IsActive || commands[i].Priority <= finalCommand.Priority)
                continue;

            finalCommand = commands[i];
        }

        return finalCommand;
    }

    void SubmitFinalCommand(PlayerInputCommand command, ComboAttackState evaluatedAttackState)
    {
        if (command.State != ActorState.Skill)
            attackState = evaluatedAttackState;

        SkillCommand? skillCommand = null;
        switch (command.State)
        {
            case ActorState.Skill:
                if (skillController == null)
                    return;

                command.LookRotation = GetTargetLookRotation(skillController.GetSkillRange(command.SkillSlotNumber));
                if (!skillController.TryCreateSkillCommand(
                        command.SkillSlotNumber, command.LookRotation, out var castCommand))
                    return;

                skillCommand = castCommand;
                break;

            case ActorState.Attack:
                command.LookRotation = GetTargetLookRotation(player.GetAttackRange());
                skillCommand = CreateAttackCommand();
                break;

            case ActorState.Move:
                localMoveController.SubmitInput(command);
                break;
        }

        var combo = command.State == ActorState.Attack ? attackState.Combo : 0;
        FakeGameServer.SubmitInput(player.EntityID, command, combo, skillCommand);
    }

    PlayerInputCommand EvaluateSkillCommand(int priority)
    {
        var slotNumber = IsSkillPressed();
        return new PlayerInputCommand
        {
            IsActive = skillController != null && skillController.CanRequestSkill(slotNumber),
            Priority = priority,
            State = ActorState.Skill,
            SkillSlotNumber = slotNumber
        };
    }

    int IsSkillPressed()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            return 1;
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            return 2;
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            return 3;
        return 0;
    }

    PlayerInputCommand EvaluateMoveCommand(int priority)
    {
        var h = Input.GetAxisRaw("Horizontal");
        var v = Input.GetAxisRaw("Vertical");

        var rawInput = new Vector3(h, 0, v);
        var inputDir = rawInput.sqrMagnitude > 1f ? rawInput.normalized : rawInput;
        
        var isMoving = inputDir.sqrMagnitude > GlobalValues.IgnoreDistance;
        var moveDir = Vector3.zero;
        var lookRot = transform.rotation;
        
        if (isMoving)
        {
            var camForward = Cam.transform.forward;
            var camRight = Cam.transform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();
            
            moveDir = (camForward * inputDir.z + camRight * inputDir.x).normalized;
            lookRot = Quaternion.LookRotation(moveDir);
        }
        
        return new PlayerInputCommand
        {
            IsActive = isMoving,
            Priority = priority,
            State = ActorState.Move,
            MoveDirection = moveDir,
            LookRotation = lookRot
        };
    }
    
    PlayerInputCommand EvaluateAttackCommand(int priority, out ComboAttackState evaluatedAttackState)
    {
        evaluatedAttackState = attackState;
        evaluatedAttackState.Tick(IsAttackPressed(), Time.deltaTime);
        
        return new PlayerInputCommand
        {
            IsActive = evaluatedAttackState.IsAttacking,
            Priority = priority,
            State = ActorState.Attack,
            MoveDirection = Vector3.zero,
            LookRotation = transform.rotation
        };
    }

    SkillCommand? CreateAttackCommand()
    {
        if (!attackState.IsComboStartedThisTick)
            return null;

        return new SkillCommand
        {
            EntityID = player.EntityID,
            Sequence = player.NextCommandSequence(),
            SkillID = BasicAttackSkillID,
            ComboIndex = attackState.Combo,
            Target = new SkillTarget { Type = SkillTargetType.None }
        };
    }

    Quaternion GetTargetLookRotation(float range)
    {
        var attackTarget = GetTarget(range);
        if (attackTarget == null)
            return transform.rotation;

        var direction = attackTarget.transform.position - transform.position;
        direction.y = 0f;

        return QuaternionExtensions.SafeLookRotation(direction, transform.rotation);
    }

    Actor GetTarget(float range)
    {
        if (IsInRange(target, range))
            return target;

        var candidate = scanner.GetTarget(range);
        target = IsInRange(candidate, range) ? candidate : null;
        return target;
    }

    bool IsInRange(Actor candidate, float range)
    {
        return candidate != null && !candidate.IsDead && range > 0f
            && (candidate.transform.position - transform.position).sqrMagnitude <= range * range;
    }

    PlayerInputCommand EvaluateJumpCommand(int priority, bool isAttacking)
    {
        var isJumping = !isAttacking && Input.GetKeyDown(KeyCode.Space);

        return new PlayerInputCommand
        {
            IsActive = isJumping,
            Priority = priority,
            State = ActorState.Jump,
            MoveDirection = Vector3.zero,
            LookRotation = transform.rotation
        };
    }
    
    bool IsAttackPressed()
    {
        return Input.GetMouseButton(0);
    }
}
