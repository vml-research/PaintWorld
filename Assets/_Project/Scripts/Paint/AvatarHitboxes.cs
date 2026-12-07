using System.Collections.Generic;
using UnityEngine;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 판정용 몸 콜라이더: 머리(구) + 몸통·팔·다리(캡슐)를 본에 붙인다 (레이어 PaintHitbox).
    /// 본을 따라 움직이므로 AvatarAnimator가 만든 자세 그대로 맞고, 아바타 크기가 바뀌면 함께 커진다.
    /// PaintHitbox 레이어는 다른 어떤 레이어와도 부딪히지 않게 설정되어 있어(물리 충돌 매트릭스) 이동을 막지 않고 레이에만 걸린다.
    /// 맞은 위치는 "몇 번째 판정 + 그 본 기준 좌표"로 주고받아, 기기마다 자세가 조금 달라도 같은 몸 부위에 칠해진다.
    /// </summary>
    public class AvatarHitboxes : MonoBehaviour
    {
        public const string LayerName = "PaintHitbox";

        private readonly List<Collider> _colliders = new List<Collider>();
        private static int _layer = -2;

        public static int Layer
        {
            get
            {
                if (_layer == -2)
                {
                    _layer = LayerMask.NameToLayer(LayerName);
                }

                return _layer;
            }
        }

        public static int Mask => Layer >= 0 ? 1 << Layer : 0;

        public int Count => _colliders.Count;

        private void Awake()
        {
            if (Layer < 0)
            {
                Debug.LogWarning($"[AvatarHitboxes] '{LayerName}' 레이어가 없습니다. Tools/Setup/Build World Scene을 다시 실행하세요.");
                return;
            }

            // 움직이는 콜라이더는 키네마틱 Rigidbody 아래에 두어야 물리 엔진이 싸게 옮긴다
            if (!TryGetComponent<Rigidbody>(out var body))
            {
                body = gameObject.AddComponent<Rigidbody>();
            }

            body.isKinematic = true;
            body.useGravity = false;

            // 반지름은 아바타 크기 1 기준(m). 공유 캐릭터: 키 약 1.05 m, 큰 머리
            Sphere("Head", new Vector3(0f, 0.15f, 0.01f), 0.17f);
            Capsule("Hips", "Neck", 0.13f);
            Capsule("Left_UpperArm", "Left_LowerArm", 0.055f);
            Capsule("Left_LowerArm", "Left_Hand_Grip", 0.055f);
            Capsule("Right_UpperArm", "Right_LowerArm", 0.055f);
            Capsule("Right_LowerArm", "Right_Hand_Grip", 0.055f);
            Capsule("Left_UpperLeg", "Left_LowerLeg", 0.065f);
            Capsule("Left_LowerLeg", "Left_Foot", 0.06f);
            Capsule("Right_UpperLeg", "Right_LowerLeg", 0.065f);
            Capsule("Right_LowerLeg", "Right_Foot", 0.06f);
        }

        /// <summary>이 콜라이더가 몇 번째 판정인지 (없으면 -1)</summary>
        public int IndexOf(Collider collider) => _colliders.IndexOf(collider);

        public Transform PartTransform(int index) => index >= 0 && index < _colliders.Count ? _colliders[index].transform : null;

        public bool Owns(Collider collider) => collider != null && _colliders.Contains(collider);

        /// <summary>point에 가장 가까운 판정 (폭탄·대걸레처럼 범위로 맞을 때). 거리와 그 판정 위의 가장 가까운 점.</summary>
        public int NearestPart(Vector3 point, out Vector3 closest, out float distance)
        {
            var best = -1;
            closest = point;
            distance = float.MaxValue;
            for (var i = 0; i < _colliders.Count; i++)
            {
                var candidate = _colliders[i].ClosestPoint(point);
                var d = Vector3.Distance(candidate, point);
                if (d < distance)
                {
                    best = i;
                    distance = d;
                    closest = candidate;
                }
            }

            return best;
        }

        // 본 기준 오프셋(아바타 위쪽 방향, 크기 1 기준)에 구
        private void Sphere(string boneName, Vector3 upOffset, float radius)
        {
            var bone = CharacterContract.FindBone(transform, boneName);
            if (bone == null)
            {
                return;
            }

            var go = Part(bone, $"Hitbox_{boneName}");
            go.transform.position = bone.position + transform.rotation * upOffset * transform.lossyScale.y;
            var sphere = go.AddComponent<SphereCollider>();
            sphere.radius = radius * transform.lossyScale.y / Mathf.Max(1e-4f, go.transform.lossyScale.y);
            _colliders.Add(sphere);
        }

        // 두 본 사이 캡슐 (시작 본에 붙어 함께 움직인다)
        private void Capsule(string fromBone, string toBone, float radius)
        {
            var from = CharacterContract.FindBone(transform, fromBone);
            var to = CharacterContract.FindBone(transform, toBone);
            if (from == null || to == null)
            {
                return;
            }

            var go = Part(from, $"Hitbox_{fromBone}");
            var segment = to.position - from.position;
            go.transform.SetPositionAndRotation((from.position + to.position) / 2f, Quaternion.FromToRotation(Vector3.up, segment));
            var capsule = go.AddComponent<CapsuleCollider>();
            var worldToLocal = 1f / Mathf.Max(1e-4f, go.transform.lossyScale.y);
            var worldRadius = radius * transform.lossyScale.y;
            capsule.direction = 1; // Y
            capsule.radius = worldRadius * worldToLocal;
            capsule.height = (segment.magnitude + worldRadius * 2f) * worldToLocal;
            _colliders.Add(capsule);
        }

        private static GameObject Part(Transform bone, string name)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(bone, true);
            return go;
        }
    }
}
