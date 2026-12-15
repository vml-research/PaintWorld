using UnityEngine;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Character
{
    /// <summary>
    /// 아바타 모델(공유 패키지 Character) 루트에 붙어, 형제 오브젝트인 머리 타깃의 포즈를 따라 몸 전체를 놓는다.
    /// - 위치: 머리 바로 아래 바닥(부모 기준 y = 0), 눈이 머리 본보다 앞에 있는 만큼 뒤로 보정
    /// - 회전: 머리의 좌우 방향(yaw)만
    /// - 크기: 머리 높이에 맞춰 루트 균일 스케일 (규약: VR에서는 루트 스케일로 키우고 본 기준 값은 그대로)
    /// 팔 IK는 없다. 부모 기준 로컬 공간에서만 계산하므로 플레이어와 거울(z 반전된 부모) 모두 같은 코드로 동작한다.
    /// </summary>
    [DefaultExecutionOrder(150)] // NetworkPlayer(머리 복사)와 CharacterPreview(거울 머리 복사)의 LateUpdate 다음
    public class AvatarBody : MonoBehaviour
    {
        private const string HeadBoneName = "Head";

        [Tooltip("따라갈 머리 (이 오브젝트와 같은 부모를 가진 형제)")]
        [SerializeField] private Transform _headTarget;
        [Tooltip("발 위치 (형제, 선택). 있으면 그 높이에 서고 머리-발 높이 차로 크기를 정한다. 없으면 부모 기준 y = 0")]
        [SerializeField] private Transform _feetTarget;
        [Tooltip("모델 눈 높이 ÷ 머리 본 높이. 공유 캐릭터: 눈 ≈ 0.83 m, 머리 본 0.713 m (스케일 1 기준)")]
        [SerializeField] private float _eyeHeightRatio = 1.16f;
        [Tooltip("눈이 몸 중심보다 앞에 있는 거리(m, 스케일 1 기준)")]
        [SerializeField] private float _eyeForwardOffset = 0.12f;
        [SerializeField] private float _minScale = 0.8f;
        [SerializeField] private float _maxScale = 2.2f;
        [SerializeField] private float _followSharpness = 12f;

        private float _restEyeHeight = 1f; // 스케일 1일 때 모델의 눈 높이 (모델 로컬 단위)
        private Quaternion _yaw = Quaternion.identity;
        private float _scale = 1f;

        public Transform HeadTarget
        {
            get => _headTarget;
            set => _headTarget = value;
        }

        // 날아갔다 돌아오기 (지시서 052a): 레이스 장애물에 맞은 사람이 다른 기기에서 포물선으로 튕겼다가 제자리로 온다.
        // 보이는 모습만이다 (머리·발 동기화 값과 판정은 그대로).
        private const float FlingSeconds = 0.8f, FlingDistance = 1.5f, FlingHeight = 1.2f, FlingTurns = 2f;
        private Vector3 _flingDirection; // 부모 기준
        private float _flingStart = -10f;

        public void Fling(Vector3 worldDirection)
        {
            var parent = transform.parent;
            var direction = parent != null ? parent.InverseTransformDirection(worldDirection) : worldDirection;
            direction.y = 0f;
            _flingDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;
            _flingStart = Time.time;
        }

        private void Awake()
        {
            var headBone = CharacterContract.FindBone(transform, HeadBoneName);
            if (headBone != null)
            {
                _restEyeHeight = Mathf.Max(0.1f, transform.InverseTransformPoint(headBone.position).y * _eyeHeightRatio);
            }
            else
            {
                Debug.LogWarning($"[AvatarBody] '{HeadBoneName}' 본을 찾지 못해 크기 보정 없이 따라갑니다.");
            }

            _scale = transform.localScale.y;
        }

        private void LateUpdate()
        {
            if (_headTarget == null || _headTarget.parent != transform.parent)
            {
                return;
            }

            var headPos = _headTarget.localPosition;
            var forward = _headTarget.localRotation * Vector3.forward;
            forward.y = 0f;
            var t = 1f - Mathf.Exp(-_followSharpness * Time.deltaTime);

            // 바닥을 보거나 하늘을 볼 때는 방향이 불안정하므로 이전 방향을 유지한다.
            if (forward.sqrMagnitude > 0.01f)
            {
                _yaw = Quaternion.Slerp(_yaw, Quaternion.LookRotation(forward.normalized, Vector3.up), t);
            }

            // 발 높이: 다리·탑 위나 점프 중에도 실제로 선 높이에 둔다 (발은 동기화된 값이라 따로 보간하지 않음)
            var feetY = _feetTarget != null && _feetTarget.parent == transform.parent ? _feetTarget.localPosition.y : 0f;
            var targetScale = Mathf.Clamp((headPos.y - feetY) / _restEyeHeight, _minScale, _maxScale);
            _scale = Mathf.Lerp(_scale, targetScale, t);

            var bodyForward = _yaw * Vector3.forward;
            var position = new Vector3(headPos.x, feetY, headPos.z) - bodyForward * (_eyeForwardOffset * _scale);
            var rotation = _yaw;
            var fling = (Time.time - _flingStart) / FlingSeconds;
            if (fling >= 0f && fling < 1f)
            {
                var arc = Mathf.Sin(Mathf.PI * fling); // 0 → 1 → 0: 날아갔다가 돌아온다
                position += (_flingDirection * FlingDistance + Vector3.up * FlingHeight) * (arc * _scale);
                rotation = Quaternion.AngleAxis(360f * FlingTurns * Mathf.SmoothStep(0f, 1f, fling), Vector3.up) * _yaw;
            }

            transform.SetLocalPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * _scale;
        }
    }
}
