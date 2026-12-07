using UnityEngine;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Character
{
    /// <summary>
    /// 코드로 만드는 아바타 애니메이션 (클립 없음). 아바타 모델 루트에 붙고, AvatarBody가 몸을 놓은 뒤에 자세를 만든다.
    ///   팔: 동기화된 손 위치를 따라가는 두 본 IK (손이 추적되지 않으면 팔을 내린 휴식 자세)
    ///   다리: 발 위치의 수평 속도로 걷기 박자, 공중이면 다리를 모은다
    ///   머리: 위아래 시선 (좌우는 AvatarBody가 몸째로 돌림)
    ///   아이들: 서 있으면 숨쉬기(가슴), 체중 이동(허리), 내린 팔이 천천히 흔들림 — 아바타마다 박자가 달라 서로 다르게 움직인다
    /// 매 프레임 처음 자세(T자)에서 다시 계산하고, 월드 방향(FromToRotation)으로만 돌리므로 본마다 축 방향이 달라도 된다.
    /// 서버에서도 같이 돌아가서 몸 판정(AvatarHitboxes)이 보이는 자세와 같다.
    /// </summary>
    [DefaultExecutionOrder(160)] // AvatarBody(150) 다음
    public class AvatarAnimator : MonoBehaviour
    {
        [Tooltip("따라갈 머리·손·발 (NetworkPlayer의 동기화된 Transform)")]
        [SerializeField] private Transform _headTarget;
        [SerializeField] private Transform _leftHandTarget;
        [SerializeField] private Transform _rightHandTarget;
        [SerializeField] private Transform _feetTarget;

        [Header("걷기")]
        [SerializeField] private float _strideAngle = 32f;
        [SerializeField] private float _kneeBend = 50f;
        [Tooltip("걸음 박자 (속도 1 m/s당 초당 라디안)")]
        [SerializeField] private float _cadence = 5.5f;

        [Header("팔")]
        [Tooltip("손 목표가 머리에서 이보다 멀면 추적이 끊긴 것으로 보고 팔을 내린다 (m, 아바타 크기 1 기준)")]
        [SerializeField] private float _maxHandDistance = 1.3f;

        private const float TeleportDistance = 2f;

        private Transform _head, _neck, _chest, _spine;
        private Limb _leftArm, _rightArm;
        private Transform _leftUpperLeg, _leftLowerLeg, _rightUpperLeg, _rightLowerLeg;
        private Transform[] _bones;
        private Quaternion[] _bindRotations;

        private Vector3 _lastFeet;
        private bool _hasLastFeet;
        private float _speed;
        private float _verticalSpeed;
        private float _phase;
        private float _airborne;
        private float _idleOffset; // 아바타마다 아이들 박자를 다르게
        private float _idle;       // 1 = 가만히 서 있음, 0 = 걷거나 공중

        private struct Limb
        {
            public Transform Upper, Lower, End;
            public float Side; // 왼쪽 -1, 오른쪽 +1
            public bool Valid => Upper != null && Lower != null && End != null;
        }

        public void SetTargets(Transform head, Transform leftHand, Transform rightHand, Transform feet)
        {
            _headTarget = head;
            _leftHandTarget = leftHand;
            _rightHandTarget = rightHand;
            _feetTarget = feet;
        }

        private void Awake()
        {
            _head = Bone("Head");
            _neck = Bone("Neck");
            _chest = Bone("Chest");
            _spine = Bone("Spine");
            _idleOffset = Random.Range(0f, 100f);
            _leftArm = new Limb { Upper = Bone("Left_UpperArm"), Lower = Bone("Left_LowerArm"), End = Bone("Left_Hand"), Side = -1f };
            _rightArm = new Limb { Upper = Bone("Right_UpperArm"), Lower = Bone("Right_LowerArm"), End = Bone("Right_Hand"), Side = 1f };
            _leftUpperLeg = Bone("Left_UpperLeg");
            _leftLowerLeg = Bone("Left_LowerLeg");
            _rightUpperLeg = Bone("Right_UpperLeg");
            _rightLowerLeg = Bone("Right_LowerLeg");

            _bones = new[]
            {
                _head, _neck, _chest, _spine, _leftArm.Upper, _leftArm.Lower, _leftArm.End, _rightArm.Upper, _rightArm.Lower, _rightArm.End,
                _leftUpperLeg, _leftLowerLeg, _rightUpperLeg, _rightLowerLeg,
            };
            _bindRotations = new Quaternion[_bones.Length];
            for (var i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] != null)
                {
                    _bindRotations[i] = _bones[i].localRotation;
                }
            }
        }

        private Transform Bone(string boneName)
        {
            var bone = CharacterContract.FindBone(transform, boneName);
            if (bone == null)
            {
                Debug.LogWarning($"[AvatarAnimator] '{boneName}' 본이 없습니다.");
            }

            return bone;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // 처음 자세(T자)로 되돌린 뒤 이번 프레임 자세를 만든다
            for (var i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] != null)
                {
                    _bones[i].localRotation = _bindRotations[i];
                }
            }

            UpdateMotion(dt);
            var scale = Mathf.Max(0.01f, transform.lossyScale.y);
            var right = transform.right;

            _idle = (1f - Mathf.Clamp01(_speed / 0.3f)) * (1f - _airborne);
            PoseLegs(right);
            PoseIdle(right);
            PoseHead(right);
            PoseArm(_leftArm, _leftHandTarget, scale);
            PoseArm(_rightArm, _rightHandTarget, scale);
        }

        // 발 위치 변화로 걷는 속도·공중 여부를 추정한다 (순간이동은 무시)
        private void UpdateMotion(float dt)
        {
            if (_feetTarget == null)
            {
                return;
            }

            var feet = _feetTarget.position;
            if (_hasLastFeet && (feet - _lastFeet).sqrMagnitude < TeleportDistance * TeleportDistance)
            {
                var velocity = (feet - _lastFeet) / dt;
                var t = 1f - Mathf.Exp(-10f * dt);
                _speed = Mathf.Lerp(_speed, new Vector2(velocity.x, velocity.z).magnitude, t);
                _verticalSpeed = Mathf.Lerp(_verticalSpeed, velocity.y, t);
            }

            _lastFeet = feet;
            _hasLastFeet = true;

            var scale = Mathf.Max(0.5f, transform.lossyScale.y);
            _phase = Mathf.Repeat(_phase + dt * _cadence * _speed / scale * 1.4f, Mathf.PI * 2f);
            var inAir = Mathf.Abs(_verticalSpeed) > 1.2f;
            _airborne = Mathf.MoveTowards(_airborne, inAir ? 1f : 0f, dt * 6f);
        }

        // 허벅지를 앞뒤로 흔들고 뒤로 간 다리의 무릎을 굽힌다. 오른쪽 축 기준 음수 = 앞으로.
        private void PoseLegs(Vector3 right)
        {
            var walk = Mathf.Clamp01(_speed / 1.2f) * (1f - _airborne);
            var swing = Mathf.Sin(_phase);
            SwingLeg(_leftUpperLeg, _leftLowerLeg, right, swing * walk);
            SwingLeg(_rightUpperLeg, _rightLowerLeg, right, -swing * walk);
        }

        private void SwingLeg(Transform upper, Transform lower, Vector3 right, float swing)
        {
            if (upper == null || lower == null)
            {
                return;
            }

            var hip = -swing * _strideAngle - _airborne * 35f;
            var knee = Mathf.Max(0f, -swing) * _kneeBend + _airborne * 60f;
            upper.rotation = Quaternion.AngleAxis(hip, right) * upper.rotation;
            lower.rotation = Quaternion.AngleAxis(knee, right) * lower.rotation;
        }

        // 숨쉬기: 가슴이 4초 주기로 살짝 끄덕임. 체중 이동: 6초 주기로 허리가 좌우로 기움 (서 있을 때만).
        private void PoseIdle(Vector3 right)
        {
            var t = Time.time + _idleOffset;
            if (_chest != null)
            {
                _chest.rotation = Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI * 2f / 4f) * 1.5f, right) * _chest.rotation;
            }

            if (_spine != null && _idle > 0.01f)
            {
                _spine.rotation = Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI * 2f / 6f) * 1.8f * _idle, transform.forward) * _spine.rotation;
            }
        }

        // 머리 위아래 시선 (목과 반씩 나눠 자연스럽게). 좌우는 AvatarBody가 몸 전체를 돌린다.
        private void PoseHead(Vector3 right)
        {
            if (_headTarget == null || _head == null)
            {
                return;
            }

            var forward = _headTarget.forward;
            var pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg, -40f, 40f);
            var bob = Mathf.Abs(Mathf.Sin(_phase)) * Mathf.Clamp01(_speed / 1.2f) * 3f;
            if (_neck != null)
            {
                _neck.rotation = Quaternion.AngleAxis(pitch * 0.4f, right) * _neck.rotation;
            }

            _head.rotation = Quaternion.AngleAxis(pitch * 0.6f + bob, right) * _head.rotation;
            if (_chest != null)
            {
                _chest.rotation = Quaternion.AngleAxis(Mathf.Sin(_phase * 2f) * 2f * Mathf.Clamp01(_speed / 1.2f), transform.forward) * _chest.rotation;
            }
        }

        // 두 본 IK: 어깨→팔꿈치→손. 팔꿈치는 아래·바깥·뒤쪽으로 굽고, 닿지 않으면 곧게 뻗는다.
        private void PoseArm(Limb arm, Transform target, float scale)
        {
            if (!arm.Valid)
            {
                return;
            }

            var shoulder = arm.Upper.position;
            var upperLength = Vector3.Distance(shoulder, arm.Lower.position);
            var lowerLength = Vector3.Distance(arm.Lower.position, arm.End.position);
            var reach = upperLength + lowerLength;
            var up = transform.up;
            var forward = transform.forward;
            var side = transform.right * arm.Side;

            Vector3 goal;
            if (HandTracked(target, scale))
            {
                goal = target.position;
            }
            else
            {
                // 휴식 자세: 팔을 옆으로 조금 벌리고 내린다 (오른손은 조금 앞으로)
                // 휴식 자세: 팔을 옆으로 조금 벌리고 내린다. 서 있으면 천천히 앞뒤·옆으로 흔들린다.
                var t = Time.time + _idleOffset + arm.Side;
                var sway = forward * (Mathf.Sin(t * 0.9f) * 0.12f) + side * (Mathf.Sin(t * 0.7f) * 0.06f);
                var rest = (-up * 0.9f + side * 0.25f + forward * 0.08f + sway * Mathf.Max(0.3f, _idle)).normalized;
                goal = shoulder + rest * reach * 0.97f;
            }

            var toGoal = goal - shoulder;
            var distance = Mathf.Clamp(toGoal.magnitude, reach * 0.05f, reach * 0.999f);
            var direction = toGoal.sqrMagnitude > 1e-8f ? toGoal.normalized : -up;

            // 어깨에서 본 팔꿈치 각도 (코사인 법칙)
            var cos = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * upperLength * distance);
            var shoulderAngle = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            var pole = (-up + side * 0.5f - forward * 0.3f).normalized;
            var axis = Vector3.Cross(direction, pole);
            if (axis.sqrMagnitude < 1e-6f)
            {
                axis = Vector3.Cross(direction, forward);
            }

            var elbowDirection = Quaternion.AngleAxis(shoulderAngle, axis.normalized) * direction;
            var currentUpper = arm.Lower.position - shoulder;
            arm.Upper.rotation = Quaternion.FromToRotation(currentUpper, elbowDirection) * arm.Upper.rotation;

            var currentLower = arm.End.position - arm.Lower.position;
            var desiredLower = shoulder + direction * distance - arm.Lower.position;
            arm.Lower.rotation = Quaternion.FromToRotation(currentLower, desiredLower) * arm.Lower.rotation;
        }

        // 손 목표가 머리 근처에 있어야 추적 중으로 본다 (컨트롤러를 놓았거나 추적이 끊기면 원점 근처로 감)
        private bool HandTracked(Transform target, float scale)
        {
            if (target == null || _headTarget == null)
            {
                return false;
            }

            var distance = Vector3.Distance(target.position, _headTarget.position);
            return distance > 0.05f && distance < _maxHandDistance * Mathf.Max(1f, scale);
        }
    }
}
