using System.Collections.Generic;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 공의 비행 경로 계산 (서버 판정과 클라이언트 표시가 같은 식을 쓴다).
    /// 경로는 포물선(레일건은 직선)이고, 짧은 구간마다 월드 콜라이더와 몸 판정(AvatarHitboxes)에 레이를 쏜다. 플레이어 이동용 CharacterController는 건너뛴다.
    /// </summary>
    public static class PaintBallistics
    {
        // 속도·중력·비행 시간은 무기마다 다르다 (PaintWeapons)
        public const float StepTime = 1f / 60f;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private static readonly RaycastHit[] PierceHits = new RaycastHit[32];
        private static int _worldMask = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _worldMask = -1;
            System.Array.Clear(Hits, 0, Hits.Length);
            System.Array.Clear(PierceHits, 0, PierceHits.Length);
        }

        public static float TracePierce(Vector3 origin, Vector3 direction, float maxDistance, AvatarHitboxes ignore,
            List<RaycastHit> bodies, out RaycastHit worldHit, out bool hasWorldHit)
        {
            bodies.Clear();
            worldHit = default;
            hasWorldHit = false;
            var distance = maxDistance;
            var count = Physics.RaycastNonAlloc(origin, direction.normalized, PierceHits, maxDistance,
                WorldMask | AvatarHitboxes.Mask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = PierceHits[i];
                if (hit.collider is CharacterController || (ignore != null && ignore.Owns(hit.collider))) continue;
                if (!IsBody(hit.collider) && (!hasWorldHit || hit.distance < distance))
                {
                    distance = hit.distance;
                    worldHit = hit;
                    hasWorldHit = true;
                }
            }
            for (var i = 0; i < count; i++)
            {
                var hit = PierceHits[i];
                if (!IsBody(hit.collider) || hit.distance >= distance || (ignore != null && ignore.Owns(hit.collider))) continue;
                var owner = hit.collider.GetComponentInParent<AvatarHitboxes>();
                if (owner == null) continue;
                var duplicate = false;
                for (var j = 0; j < bodies.Count; j++)
                {
                    if (bodies[j].collider.GetComponentInParent<AvatarHitboxes>() != owner) continue;
                    if (hit.distance < bodies[j].distance) bodies[j] = hit;
                    duplicate = true;
                    break;
                }
                if (!duplicate) bodies.Add(hit);
            }
            bodies.Sort((a, b) => a.distance.CompareTo(b.distance));
            return distance;
        }

        // 거울 반사 레이어·UI는 물감이 묻지 않는다. 아바타 몸 판정(PaintHitbox)은 월드가 아니다.
        public static int WorldMask
        {
            get
            {
                if (_worldMask == -1)
                {
                    _worldMask = ~LayerMask.GetMask("UI", "Ignore Raycast", "MirrorReflection", AvatarHitboxes.LayerName);
                }

                return _worldMask;
            }
        }

        public static Vector3 PositionAt(Vector3 origin, Vector3 velocity, float gravity, float time)
        {
            return origin + velocity * time + 0.5f * gravity * time * time * Vector3.down;
        }

        public static Vector3 VelocityAt(Vector3 velocity, float gravity, float time) => velocity + gravity * time * Vector3.down;

        /// <summary>
        /// from → to 구간에서 가장 가까운 월드 또는 몸 판정 충돌. ignore 아바타의 몸(쏜 사람 자신)은 건너뛴다.
        /// 반환된 콜라이더가 PaintHitbox 레이어면 사람을 맞힌 것 (IsBody).
        /// </summary>
        public static bool RaycastWorldOrBody(Vector3 from, Vector3 to, AvatarHitboxes ignore, out RaycastHit nearest)
        {
            nearest = default;
            var delta = to - from;
            var distance = delta.magnitude;
            if (distance < 1e-5f)
            {
                return false;
            }

            var count = Physics.RaycastNonAlloc(from, delta / distance, Hits, distance, WorldMask | AvatarHitboxes.Mask, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < count; i++)
            {
                var collider = Hits[i].collider;
                if (collider is CharacterController || (ignore != null && ignore.Owns(collider)))
                {
                    continue;
                }

                if (!found || Hits[i].distance < nearest.distance)
                {
                    nearest = Hits[i];
                    found = true;
                }
            }

            return found;
        }

        public static bool IsBody(Collider collider) => collider != null && collider.gameObject.layer == AvatarHitboxes.Layer;
    }
}
