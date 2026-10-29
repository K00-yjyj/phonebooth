using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster.Learning
{
    public enum RoleNoise
    {
        None,
        Machine,
        PhoneRing,
        PhoneCall,
    }

    // 봇 하나가 맡는 일. 자리는 단계에 따라 바뀌고, 봇은 자리에 있는 동안 매 프레임 Advance를 부른다.
    public sealed class TrainingRole
    {
        internal int Phase;
        internal float Work;
        internal float LastAdvanceTime = float.NegativeInfinity;

        // 길이 막혀 포기한 자리는 한동안 다시 맡지 않는다. 같은 자리를 계속 고르는 헛걸음을 막는다.
        internal float BlockedUntil;

        internal TrainingRole(TrainingMission mission, Vector3 position)
        {
            Mission = mission;
            Position = position;
        }

        public TrainingMission Mission { get; }
        public Vector3 Position { get; internal set; }
        public RoleNoise Noise { get; internal set; }
        public PlayerBot Owner { get; internal set; }
        public bool Done { get; internal set; }

        // 동료나 정보를 기다리는 중. 봇은 이 시간이 길어지면 역할을 놓는다.
        public bool Waiting { get; internal set; }

        public void Advance(float deltaTime)
        {
            LastAdvanceTime = Time.time;
            Mission.Advance(this, deltaTime);
        }

        internal bool IsPresent => Time.time - LastAdvanceTime < 0.5f;
    }

    // 학습 씬의 오프라인 미션. 실제 미션 프리팹은 네트워크 전용이라, 괴물이 관측하는 수준
    // (봇이 어디에 몇 명이 몇 초 모여 어떤 소리를 내는지)으로 같은 규칙만 다시 만든다.
    public abstract class TrainingMission
    {
        private readonly List<TrainingRole> _roles = new List<TrainingRole>();

        protected TrainingMission(TrainingMatch match, string name)
        {
            Match = match;
            Name = name;
        }

        public string Name { get; }
        public bool Completed { get; private set; }
        public IReadOnlyList<TrainingRole> Roles => _roles;
        protected TrainingMatch Match { get; }

        public abstract bool IsOpen(TrainingRole role, PlayerBot bot);
        public abstract void Advance(TrainingRole role, float deltaTime);

        public virtual void Release(TrainingRole role)
        {
            role.Owner = null;
            role.Waiting = false;
        }

        protected TrainingRole AddRole(Vector3 position)
        {
            var role = new TrainingRole(this, position);
            _roles.Add(role);
            return role;
        }

        // 같은 프레임에 두 역할이 동시에 끝내도 한 번만 센다.
        protected void Complete()
        {
            if (Completed)
            {
                return;
            }

            Completed = true;
            foreach (TrainingRole role in _roles)
            {
                role.Done = true;
            }

            Match.ReportCompleted(this);
        }

        protected bool AllRolesDone()
        {
            foreach (TrainingRole role in _roles)
            {
                if (!role.Done)
                {
                    return false;
                }
            }

            return true;
        }
    }

    // 한 자리에서 정해진 시간 붙잡는 미션. 일반 수리(서로 다른 2명 × 3초)와 유리 미로(1명 × 15초).
    public sealed class HoldMission : TrainingMission
    {
        private readonly float _seconds;
        private readonly RoleNoise _noise;
        private readonly float _mistakePerSecond;
        private readonly HashSet<PlayerBot> _contributors = new HashSet<PlayerBot>();
        private float _lockedUntil;

        public HoldMission(
            TrainingMatch match,
            string name,
            Vector3 spot,
            int workers,
            float seconds,
            RoleNoise noise,
            float mistakePerSecond
        )
            : base(match, name)
        {
            _seconds = seconds;
            _noise = noise;
            _mistakePerSecond = mistakePerSecond;
            for (int i = 0; i < workers; i++)
            {
                AddRole(spot);
            }
        }

        public override bool IsOpen(TrainingRole role, PlayerBot bot)
        {
            return !Completed && !role.Done && role.Owner == null && !_contributors.Contains(bot);
        }

        public override void Advance(TrainingRole role, float deltaTime)
        {
            if (Time.time < _lockedUntil)
            {
                role.Noise = RoleNoise.None;
                role.Waiting = true;
                return;
            }

            role.Waiting = false;
            role.Noise = _noise;
            role.Work += deltaTime;
            if (Random.value < _mistakePerSecond * deltaTime)
            {
                Match.Alarm(role.Position);
                _lockedUntil = Time.time + Match.FailLockSeconds;
                return;
            }

            if (role.Work < _seconds)
            {
                return;
            }

            role.Done = true;
            _contributors.Add(role.Owner);
            if (AllRolesDone())
            {
                Complete();
            }
        }
    }

    // 다른 층의 정보를 전화로 전달받아 실행하는 미션. 밸브·보안 코드는 한 쪽, 교환기는 두 패널이 서로 상대 메모를 읽어 준다.
    // 정보는 기획서 주기마다 바뀌므로 기한 안에 못 끝내거나 틀리면 경보와 잠김 뒤 다시 읽어야 한다.
    public sealed class InfoMission : TrainingMission
    {
        private const int ReadPhase = 0;
        private const int RingPhase = 1;
        private const int CallPhase = 2;
        private const int SelfWorkPhase = 3;

        private readonly List<Side> _sides = new List<Side>();
        private readonly float _workSeconds;
        private readonly RoleNoise _workNoise;

        public InfoMission(TrainingMatch match, string name, float workSeconds, RoleNoise workNoise)
            : base(match, name)
        {
            _workSeconds = workSeconds;
            _workNoise = workNoise;
        }

        public void AddSide(Vector3 info, Vector3 work)
        {
            _sides.Add(
                new Side
                {
                    Info = info,
                    Work = work,
                    Reader = AddRole(info),
                    Worker = AddRole(work),
                }
            );
        }

        public override bool IsOpen(TrainingRole role, PlayerBot bot)
        {
            if (Completed || role.Done || role.Owner != null)
            {
                return false;
            }

            Side side = SideOf(role);
            if (side.Done)
            {
                return false;
            }

            // 읽는 사람이 있어야 실행 자리에서 기다릴 이유가 있다. 혼자 남으면 읽는 사람이 직접 실행한다.
            return role == side.Reader
                ? !side.Delivered
                : Match.AliveBots >= 2 && (side.Delivered || side.Reader.Owner != null);
        }

        public override void Advance(TrainingRole role, float deltaTime)
        {
            Side side = SideOf(role);
            if (role == side.Reader)
            {
                AdvanceReader(side, role, deltaTime);
            }
            else
            {
                AdvanceWorker(side, role, deltaTime);
            }
        }

        public override void Release(TrainingRole role)
        {
            base.Release(role);
            // 전화 중에 떠나면 통화는 끊긴다. 읽은 정보는 기억하므로 돌아오면 다시 건다.
            if (role.Phase == RingPhase || role.Phase == CallPhase)
            {
                role.Phase = RingPhase;
                role.Work = 0f;
            }
        }

        private void AdvanceReader(Side side, TrainingRole role, float deltaTime)
        {
            PlayerBotSettings bot = Match.BotSettings;
            role.Waiting = false;
            switch (role.Phase)
            {
                case ReadPhase:
                    role.Noise = RoleNoise.None;
                    role.Work += deltaTime;
                    if (role.Work < bot.InfoReadSeconds)
                    {
                        return;
                    }

                    side.ReadAt = Time.time;
                    role.Work = 0f;
                    if (Match.AliveBots >= 2 && Match.TryNearestBooth(side.Info, out Vector3 booth))
                    {
                        role.Phase = RingPhase;
                        role.Position = booth;
                    }
                    else
                    {
                        role.Phase = SelfWorkPhase;
                        role.Position = side.Work;
                    }

                    return;
                case RingPhase:
                    role.Noise = RoleNoise.PhoneRing;
                    role.Work += deltaTime;
                    if (role.Work >= bot.PhoneRings * bot.PhoneRingInterval)
                    {
                        role.Phase = CallPhase;
                        role.Work = 0f;
                    }

                    return;
                case CallPhase:
                    role.Noise = RoleNoise.PhoneCall;
                    role.Work += deltaTime;
                    if (role.Work < bot.PhoneCallSeconds)
                    {
                        return;
                    }

                    side.Delivered = true;
                    side.Deadline = side.ReadAt + Match.InfoPeriod(side.Info, side.Work);
                    role.Done = true;
                    return;
                default:
                    side.Deadline = side.ReadAt + Match.InfoPeriod(side.Info, side.Work);
                    AdvanceWork(side, role, deltaTime);
                    return;
            }
        }

        private void AdvanceWorker(Side side, TrainingRole role, float deltaTime)
        {
            if (!side.Delivered)
            {
                role.Noise = RoleNoise.None;
                role.Waiting = true;
                role.Work = 0f;
                return;
            }

            role.Waiting = false;
            AdvanceWork(side, role, deltaTime);
        }

        private void AdvanceWork(Side side, TrainingRole role, float deltaTime)
        {
            if (Time.time < side.LockedUntil)
            {
                role.Noise = RoleNoise.None;
                role.Waiting = true;
                return;
            }

            role.Waiting = false;
            role.Noise = _workNoise;
            role.Work += deltaTime;
            if (role.Work < _workSeconds)
            {
                return;
            }

            if (Time.time > side.Deadline || Random.value < Match.BotSettings.MistakeChance)
            {
                Fail(side, role);
                return;
            }

            side.Done = true;
            side.Reader.Done = true;
            side.Worker.Done = true;
            foreach (Side other in _sides)
            {
                if (!other.Done)
                {
                    return;
                }
            }

            Complete();
        }

        // 틀리거나 기한을 넘기면 경보가 울리고 잠긴다. 정보를 다시 읽어야 한다.
        private void Fail(Side side, TrainingRole worker)
        {
            Match.Alarm(side.Work);
            side.LockedUntil = Time.time + Match.FailLockSeconds;
            side.Delivered = false;
            worker.Work = 0f;
            side.Reader.Done = false;
            side.Reader.Phase = ReadPhase;
            side.Reader.Work = 0f;
            side.Reader.Position = side.Info;
        }

        private Side SideOf(TrainingRole role)
        {
            foreach (Side side in _sides)
            {
                if (side.Reader == role || side.Worker == role)
                {
                    return side;
                }
            }

            return null;
        }

        private sealed class Side
        {
            public Vector3 Info;
            public Vector3 Work;
            public TrainingRole Reader;
            public TrainingRole Worker;
            public float ReadAt;
            public float Deadline;
            public float LockedUntil;
            public bool Delivered;
            public bool Done;
        }
    }

    // 동시 재가동: 다른 층 두 장치에서 각자 준비 단계를 마친 뒤, 두 사람이 동시에 자리에 있어야 완료된다.
    public sealed class SyncMission : TrainingMission
    {
        private const int ReadyPhase = 1;

        public SyncMission(TrainingMatch match, string name, Vector3 first, Vector3 second)
            : base(match, name)
        {
            AddRole(first);
            AddRole(second);
        }

        public override bool IsOpen(TrainingRole role, PlayerBot bot)
        {
            return !Completed && !role.Done && role.Owner == null;
        }

        public override void Advance(TrainingRole role, float deltaTime)
        {
            if (role.Phase < ReadyPhase)
            {
                role.Waiting = false;
                role.Noise = RoleNoise.Machine;
                role.Work += deltaTime;
                if (role.Work >= Match.BotSettings.SyncPrepSeconds)
                {
                    role.Phase = ReadyPhase;
                }

                return;
            }

            role.Noise = RoleNoise.None;
            role.Waiting = true;
            foreach (TrainingRole other in Roles)
            {
                if (other.Phase < ReadyPhase || !other.IsPresent)
                {
                    return;
                }
            }

            Complete();
        }
    }

    // 발전기 수리: 바닥에 흩어진 부품을 주워 발전기에 끼우고, 다 끼우면 시동을 건다.
    public sealed class CollectMission : TrainingMission
    {
        private const int CarryPhase = 1;

        private readonly Vector3 _generator;
        private readonly float _startSeconds;
        private readonly TrainingRole _start;
        private int _inserted;

        public CollectMission(
            TrainingMatch match,
            string name,
            Vector3 generator,
            IReadOnlyList<Vector3> parts,
            float startSeconds
        )
            : base(match, name)
        {
            _generator = generator;
            _startSeconds = startSeconds;
            foreach (Vector3 part in parts)
            {
                AddRole(part);
            }

            _start = AddRole(generator);
        }

        public override bool IsOpen(TrainingRole role, PlayerBot bot)
        {
            if (Completed || role.Done || role.Owner != null)
            {
                return false;
            }

            return role != _start || _inserted >= Roles.Count - 1;
        }

        public override void Advance(TrainingRole role, float deltaTime)
        {
            role.Waiting = false;
            role.Work += deltaTime;
            if (role == _start)
            {
                role.Noise = RoleNoise.Machine;
                if (role.Work >= _startSeconds)
                {
                    Complete();
                }

                return;
            }

            role.Noise = RoleNoise.None;
            if (role.Work < Match.BotSettings.PartHandleSeconds)
            {
                return;
            }

            role.Work = 0f;
            if (role.Phase < CarryPhase)
            {
                role.Phase = CarryPhase;
                role.Position = _generator;
                return;
            }

            _inserted++;
            role.Done = true;
        }

        // 들고 가다 죽거나 도망치면 그 자리에 부품이 떨어진다.
        public override void Release(TrainingRole role)
        {
            if (role.Phase == CarryPhase && role.Owner != null)
            {
                Vector3 dropped = role.Owner.transform.position;
                if (NavMesh.SamplePosition(dropped, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    dropped = hit.position;
                }

                role.Phase = 0;
                role.Work = 0f;
                role.Position = dropped;
            }

            base.Release(role);
        }
    }
}
