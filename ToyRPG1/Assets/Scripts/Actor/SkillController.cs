using System.Collections.Generic;
using R3;
using UnityEngine;

public class SkillController : MonoBehaviour
{
    [SerializeField] Transform _attackPoint;
    [SerializeField] SkillData[] _slots = new SkillData[3];

    public bool IsUsingSkill => _activeSkill != null;
    public bool HasPendingRequest => _pendingSequence != 0;
    public int ActiveSkillID => IsUsingSkill ? _activeSkill.Data.SkillID : 0;

    bool IsCastInProgress => IsUsingSkill || _actor.Snapshot.State == ActorState.Skill;

    readonly Dictionary<int, RuntimeSkill> _skills = new();
    Actor _actor;
    RuntimeSkill _activeSkill;
    uint _pendingSequence;
    uint _activeSequence;
    bool _initialized;

    void Awake()
    {
        if (!TryGetComponent(out _actor))
            enabled = false;
    }

    void OnDisable()
    {
        _pendingSequence = 0;
        if (_actor == null || !_actor.CanAct)
            ClearCastState();
    }

    void Update()
    {
        if (!CanUseSkills() && (IsUsingSkill || HasPendingRequest))
            ClearCastState();
    }

    internal void Initialize()
    {
        if (_initialized || _actor == null)
            return;

        _initialized = true;
        _actor.OnDead.Subscribe(_ => ClearCastState()).AddTo(this);
        _actor.OnDespawned.Subscribe(_ => ClearCastState()).AddTo(this);
        
        for (var i = 0; i < _slots.Length; i++)
        {
            if (!EquipSkill(i, _slots[i]))
                _slots[i] = null;
        }
    }
    
    public bool EquipSkill(int slotIndex, SkillData data)
    {
        if (!_initialized || !IsValidSlotIndex(slotIndex))
            return false;

        if (HasPendingRequest || IsCastInProgress)
            return false;

        RuntimeSkill skill = null;
        if (data != null && !TryGetOrCreateSkill(data, out skill))
            return false;

        var previous = _slots[slotIndex];
        _slots[slotIndex] = data;
        if (previous != null && !IsEquipped(previous.SkillID) && _skills.TryGetValue(previous.SkillID, out var oldSkill))
            _actor.UnregisterAction(oldSkill.Action);

        if (skill != null)
            _actor.RegisterAction(skill.Action);

        return true;
    }

    public SkillData GetSkill(int slotIndex)
    {
        return IsValidSlotIndex(slotIndex) ? _slots[slotIndex] : null;
    }

    public float GetSkillRange(int slotNumber)
    {
        return GetSkill(slotNumber - 1)?.Range ?? 0f;
    }

    public AnimationClip GetMotion(int skillID)
    {
        return _skills.TryGetValue(skillID, out var skill) ? skill.Action.Motion : null;
    }

    public float GetRemainingCooldown(int skillID)
    {
        return _skills.TryGetValue(skillID, out var skill) ? skill.RemainingCooldown : 0f;
    }

    public bool CanRequestSkill(int slotNumber)
    {
        return TryGetRequestableSkill(slotNumber, out _);
    }

    public bool TryCreateSkillCommand(int slotNumber, Quaternion lookRotation, out SkillCommand command)
    {
        command = default;
        if (!TryGetRequestableSkill(slotNumber, out var data))
            return false;

        var direction = lookRotation * Vector3.forward;
        direction.SetY(0f);
        
        var rotation = QuaternionExtensions.SafeLookRotation(direction, transform.rotation);
        command = new SkillCommand
        {
            EntityID = _actor.EntityID,
            Sequence = _actor.NextCommandSequence(),
            SkillID = data.SkillID,
            Target = new SkillTarget
            {
                Type = SkillTargetType.Direction,
                Direction = rotation * Vector3.forward
            }
        };

        return true;
    }

    internal void ClearCastState()
    {
        _activeSkill = null;
        _activeSequence = 0;
        _pendingSequence = 0;
    }

    internal void ResetCooldowns()
    {
        foreach (var skill in _skills.Values)
            skill.RemainingCooldown = 0f;
    }

    internal bool TryRegisterCastRequest(SkillCommand command)
    {
        if (!CanUseSkills() || HasPendingRequest || IsCastInProgress)
            return false;

        if (command.EntityID != _actor.EntityID || command.Sequence == 0)
            return false;

        _pendingSequence = command.Sequence;
        return true;
    }

    internal bool TryApproveCast(SkillCommand command)
    {
        if (!MatchesCastCommand(command, _pendingSequence))
            return false;

        if (!IsEquipped(command.SkillID) || !TryGetUsableSkill(command.SkillID, out var skill))
            return false;

        _pendingSequence = 0;
        _activeSequence = command.Sequence;
        _activeSkill = skill;
        skill.RemainingCooldown = skill.Action.Cooldown;
        return true;
    }

    internal bool TryCompleteCast(SkillCommand command)
    {
        if (!IsUsingSkill || !MatchesCastCommand(command, _activeSequence)
            || command.SkillID != ActiveSkillID)
            return false;

        _activeSkill = null;
        _activeSequence = 0;
        return true;
    }

    internal void RejectCast(uint sequence)
    {
        if (_pendingSequence == sequence)
            _pendingSequence = 0;
    }

    bool IsValidSlotIndex(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < _slots.Length;
    }

    bool MatchesCastCommand(SkillCommand command, uint sequence)
    {
        return sequence != 0 && command.Sequence == sequence && command.EntityID == _actor.EntityID;
    }

    bool CanUseSkills()
    {
        return _initialized && isActiveAndEnabled
            && _actor != null && _actor.CanAct;
    }

    bool TryGetRequestableSkill(int slotNumber, out SkillData data)
    {
        data = null;
        if (slotNumber <= 0 || HasPendingRequest || !ActorManager.HasInstance)
            return false;

        data = GetSkill(slotNumber - 1);
        return data != null && TryGetUsableSkill(data.SkillID, out _);
    }

    bool TryGetUsableSkill(int skillID, out RuntimeSkill skill)
    {
        skill = null;
        if (!CanUseSkills() || IsCastInProgress)
            return false;

        return _skills.TryGetValue(skillID, out skill) && skill.IsReady;
    }

    bool TryGetOrCreateSkill(SkillData data, out RuntimeSkill skill)
    {
        skill = null;
        if (data.SkillID <= 0 || data.ActionTemplate == null || _actor == null)
            return false;

        if (_skills.TryGetValue(data.SkillID, out skill))
        {
            if (skill.Data == data)
                return skill.Action != null;

            MyDebug.LogError($"Duplicate skill ID: {data.SkillID}");
            return false;
        }

        var action = Instantiate(data.ActionTemplate, transform);
        action.Bind(_actor, _attackPoint, data.SkillID);
        if (!action.IsReady)
        {
            Destroy(action.gameObject);
            return false;
        }

        skill = new RuntimeSkill { Data = data, Action = action };
        _skills.Add(data.SkillID, skill);
        return true;
    }

    bool IsEquipped(int skillID)
    {
        foreach (var data in _slots)
        {
            if (data != null && data.SkillID == skillID)
                return true;
        }

        return false;
    }

    sealed class RuntimeSkill
    {
        public SkillData Data;
        public SkillAction Action;
        public bool IsReady => RemainingCooldown <= 0f && Action != null && Action.IsReady;

        public float RemainingCooldown
        {
            get => Mathf.Max(0f, _cooldownEndTime - Time.time);
            set => _cooldownEndTime = Time.time + value;
        }

        float _cooldownEndTime;
    }
}
