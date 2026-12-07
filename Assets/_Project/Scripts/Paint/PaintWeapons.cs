using UnityEngine;

namespace JobExperienceWorld.Paint
{
    public enum PaintWeaponType : byte
    {
        Shooter,
        Gatling,
        Hose,
        Railgun,
        Mop,
        Bomb,
    }

    /// <summary>무기 한 종류의 수치. 쏜 기기(표시)와 서버(판정)가 같은 값을 쓴다.</summary>
    public class PaintWeaponSpec
    {
        public string Name;
        public string Description;
        public string Controls;    // 데스크톱 안내 (마우스 왼쪽 …)
        public float Interval;     // 발사 간격 (초)
        public float Speed;        // 공 속도 (m/s)
        public float Gravity;      // 공 중력 (m/s², 0이면 직선)
        public float MaxFlight;    // 최대 비행 시간 (초)
        public float PaintRadius;  // 바닥·벽에 칠하는 반지름 (m)
        public int Damage;         // 맞은 사람 HP 감소
        public float Ink;          // 한 번에 드는 잉크
        public float Spread;       // 퍼짐 (도, 샷 번호로 정해져 모든 기기가 같다)
        public int Pellets = 1;    // 한 번에 나가는 공 수 (부채꼴)
        public float FanAngle;     // 부채꼴 전체 각도 (도)
        public float BallRadius = 0.06f;
        public bool Pierce;

        public PaintWeaponSpec Copy() => (PaintWeaponSpec)MemberwiseClone();
    }

    /// <summary>
    /// 물감 무기 6종 (로비 거치대 판에서 고르고, 데스크톱은 숫자 1~6):
    ///   슈터: 기본 단발 연사 / 개틀링: 0.4초 돌린 뒤 초당 12발 / 호스: 누르는 동안 짧은 포물선 물줄기
    ///   레일건: 2초 모아 관통 빔 / 대걸레: 휘둘러 때리기 + 바닥 닦기
    ///   물감 폭탄 통: 던지면 닿은 곳에서 반지름 2 m로 터짐
    /// </summary>
    public static class PaintWeapons
    {
        public const int Count = 6;
        public const float GatlingSpinUp = 0.4f;
        public const float RailChargeTime = 2f;
        public const float RailMinCharge = 0.35f;
        public const float RailMinRange = 20f;
        public const float RailMaxRange = 40f;
        public const int RailMinDamage = 45;
        public const int RailMaxDamage = 120;
        public const float RailPathStep = 0.8f;
        public const float RailChargingMoveScale = 0.5f;
        public const float RailRecoilPush = 0.7f;
        public const float MopLength = 1.2f;
        public const float MopHitRadius = 0.3f;
        public const float MopSwingSpeed = 2.5f;
        public const float MopSwingEndSpeed = 1.5f;
        public const float MopSegmentInterval = 0.05f;
        public const float MopDesktopSwingTime = 0.15f;
        public const float MopSwingMaxTime = 0.25f;
        public const int MopMaxSegments = 5;
        public const float MopSwingCooldown = 0.45f;
        public const float MopSegmentInk = 1.5f;
        public const int MopDamage = 50;
        public const float MopPaintRadius = 0.7f;
        public const float MopFlingMinTravel = 0.6f;
        public const float MopWipeHeight = 0.35f;
        public const float MopWipeStep = 0.3f;
        public const float MopTapTime = 0.25f;
        public const float MopWipeInk = 0.7f;
        public const float MopWipeRadius = 0.6f;
        public const int MopWipeDamage = 25;
        public const float MopWipeHitRange = 0.7f;
        public const float BombPreviewStep = 0.05f;
        public const int BombPreviewDots = 14;
        public const float BombPreviewShown = 0.55f;
        public const float BombRadius = 2f;
        public const float BombBounceDamping = 0.55f;
        public const float BombBounceWallMaxNormalY = 0.7f;
        public const float SpecialGrace = 0.3f;
        public const float SpecialGatlingDuration = 6f;
        public const float SpecialHoseDuration = 5f;
        public const float SpecialRailDuration = 6f;
        public const float SpecialRainDuration = 3f;
        public const float SpecialMopDuration = 3f;
        public const float SpecialBombDuration = 1.5f;
        public const float SpecialRailChargeTime = 0.5f;
        public const float SpecialRailInterval = 0.6f;
        public const float SpecialHoseSpeed = 22f;
        public const float SpecialHoseRadius = 0.8f;
        public const float SpecialRainRadius = 5f;
        public const int SpecialRainDrops = 22;
        public const float SpecialRainInterval = 0.13f;
        public const float SpecialRainHeight = 4f;
        public const int SpecialRainDamage = 15;
        public const float SpecialMopRadius = 1.8f;
        public const float SpecialMopInterval = 0.25f;
        public const int SpecialMopDamage = 20;
        public const float SpecialBombRadius = 3.5f;
        public const float SpecialBombHeight = 10f;
        public const int SpecialBombCount = 5;
        public const float SpecialBombInterval = 0.3f;
        public const float SpecialDropGravity = 9.8f;

        private static readonly PaintWeaponSpec[] Specs =
        {
            new PaintWeaponSpec
            {
                Name = "슈터", Description = "기본 물감총\n누르고 있으면 연사",
                Controls = "마우스 왼쪽: 연사",
                Interval = 0.2f, Speed = 22f, Gravity = 6f, MaxFlight = 1.5f, PaintRadius = 1.0f, Damage = 20, Ink = 3f, Spread = 1.5f,
            },
            new PaintWeaponSpec
            {
                Name = "개틀링", Description = "0.4초 돌린 뒤\n아주 빠르게 연사",
                Controls = "마우스 왼쪽 누르고 있기: 돌린 뒤 연사",
                Interval = 1f / 12f, Speed = 24f, Gravity = 6f, MaxFlight = 1.4f, PaintRadius = 0.4f, Damage = 8, Ink = 1.2f, Spread = 3.5f,
                BallRadius = 0.045f,
            },
            new PaintWeaponSpec
            {
                Name = "호스", Description = "물줄기를\n쭉 뿌린다",
                Controls = "마우스 왼쪽 누르고 있기: 물줄기",
                Interval = 1f / 12f, Speed = 15f, Gravity = 7f, MaxFlight = 1.2f, PaintRadius = 0.35f, Damage = 6, Ink = 1f, Spread = 2f,
                BallRadius = 0.035f,
            },
            new PaintWeaponSpec
            {
                Name = "레일건", Description = "2초 모아 쏘는\n강력한 관통 빔",
                Controls = "마우스 왼쪽 누르고 2초 모으기 → 놓기",
                Interval = 1.5f, Speed = 150f, Gravity = 0f, MaxFlight = 40f / 150f, PaintRadius = 1.0f, Damage = 120, Ink = 18f, Pierce = true,
                BallRadius = 0.1f,
            },
            new PaintWeaponSpec
            {
                Name = "대걸레", Description = "휘둘러서 때리기\n바닥에 대면 닦기",
                Controls = "마우스 왼쪽 짧게: 휘두르기 / 누르고 걷기: 닦기",
                Interval = 0.5f, Speed = 9f, Gravity = 9f, MaxFlight = 1f, PaintRadius = 0.5f, Damage = 15, Ink = 0f,
                Pellets = 3, FanAngle = 40f, BallRadius = 0.06f,
            },
            new PaintWeaponSpec
            {
                Name = "물감 폭탄", Description = "누르면 궤적 보기\n놓으면 던지기",
                Controls = "마우스 왼쪽 누르기: 조준 → 놓기: 던지기",
                Interval = 1.2f, Speed = 10f, Gravity = 9.8f, MaxFlight = 2.5f, PaintRadius = BombRadius, Damage = 60, Ink = 35f,
                BallRadius = 0.13f,
            },
        };

        public static PaintWeaponSpec Get(PaintWeaponType type) => Specs[Mathf.Clamp((int)type, 0, Specs.Length - 1)];
        public static PaintWeaponSpec Get(int type) => Specs[Mathf.Clamp(type, 0, Specs.Length - 1)];

        private static readonly PaintWeaponSpec[] SpecialSpecs = CreateSpecialSpecs();

        private static PaintWeaponSpec[] CreateSpecialSpecs()
        {
            var specs = new PaintWeaponSpec[Count];
            for (var i = 0; i < Count; i++) specs[i] = Specs[i].Copy();
            specs[(int)PaintWeaponType.Gatling].Interval *= 0.5f;
            var hose = specs[(int)PaintWeaponType.Hose];
            hose.Speed = SpecialHoseSpeed;
            hose.PaintRadius = SpecialHoseRadius;
            hose.Damage *= 2;
            specs[(int)PaintWeaponType.Railgun].Interval = SpecialRailInterval;
            foreach (var type in new[] { PaintWeaponType.Gatling, PaintWeaponType.Hose, PaintWeaponType.Railgun })
                specs[(int)type].Ink = 0f;
            return specs;
        }

        public static PaintWeaponSpec Get(PaintWeaponType type, bool special) => special ? SpecialSpecs[Mathf.Clamp((int)type, 0, Count - 1)] : Get(type);
        public static float RailChargeTimeFor(bool special) => special ? SpecialRailChargeTime : RailChargeTime;
        public static string SpecialName(PaintWeaponType type)
        {
            switch (type)
            {
                case PaintWeaponType.Gatling: return "폭주 연사";
                case PaintWeaponType.Hose: return "물대포";
                case PaintWeaponType.Railgun: return "오버차지";
                case PaintWeaponType.Mop: return "회오리 걸레";
                case PaintWeaponType.Bomb: return "폭탄 비";
                default: return "물감 비";
            }
        }

        public static float SpecialDuration(PaintWeaponType type)
        {
            switch (type)
            {
                case PaintWeaponType.Gatling: return SpecialGatlingDuration;
                case PaintWeaponType.Hose: return SpecialHoseDuration;
                case PaintWeaponType.Railgun: return SpecialRailDuration;
                case PaintWeaponType.Mop: return SpecialMopDuration;
                case PaintWeaponType.Bomb: return SpecialBombDuration;
                default: return SpecialRainDuration;
            }
        }

        /// <summary>샷 번호로 정하는 공 방향 (쏜 기기·서버·다른 기기가 같은 값을 얻는다)</summary>
        public static Vector3 PelletDirection(PaintWeaponSpec spec, Vector3 direction, ushort shotId, int pellet)
        {
            var rotation = Quaternion.LookRotation(direction);
            var yaw = 0f;
            if (spec.Pellets > 1)
            {
                yaw = Mathf.Lerp(-spec.FanAngle / 2f, spec.FanAngle / 2f, pellet / (float)(spec.Pellets - 1));
            }

            if (spec.Spread > 0f)
            {
                // 간단한 해시 → -1~1 두 개
                var h = (uint)(shotId * 2654435761u) ^ (uint)(pellet * 40503);
                var a = ((h & 0xFFFF) / 65535f) * 2f - 1f;
                var b = (((h >> 16) & 0xFFFF) / 65535f) * 2f - 1f;
                return rotation * Quaternion.Euler(b * spec.Spread, yaw + a * spec.Spread, 0f) * Vector3.forward;
            }

            return rotation * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        }

        public static float RailRange(float charge) => Mathf.Lerp(RailMinRange, RailMaxRange, Mathf.Clamp01(charge));
        public static int RailDamage(float charge) => Mathf.RoundToInt(Mathf.Lerp(RailMinDamage, RailMaxDamage, Mathf.Clamp01(charge)));
        public static float RailEndRadius(float charge) => Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp01(charge));
        public static float RailPathRadius(float charge) => Mathf.Lerp(0.35f, 0.7f, Mathf.Clamp01(charge));

        // ───────────── 모양 (저폴리, 공유 머티리얼) ─────────────

        /// <summary>손에 드는 무기 모양. muzzle: 공이 나가는 곳. spinner: 개틀링 총열(돌림), 레일건 충전 구슬.</summary>
        public static GameObject BuildModel(PaintWeaponType type, Material color, Material dark, out Transform muzzle, out Transform extra)
        {
            if (type == PaintWeaponType.Railgun)
                return BuildRailgun(color, dark, out muzzle, out extra, out _);
            if (type == PaintWeaponType.Mop)
            {
                extra = null;
                return BuildMop(color, dark, out muzzle);
            }
            var root = new GameObject($"Weapon_{type}");
            var t = root.transform;
            extra = null;
            float muzzleZ;
            switch (type)
            {
                case PaintWeaponType.Gatling:
                    Part(t, PrimitiveType.Cube, new Vector3(0f, -0.01f, 0.04f), new Vector3(0.07f, 0.08f, 0.14f), color);
                    Part(t, PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), new Vector3(0.035f, 0.08f, 0.04f), dark);
                    extra = new GameObject("Barrels").transform;
                    extra.SetParent(t, false);
                    extra.localPosition = new Vector3(0f, 0f, 0.2f);
                    for (var i = 0; i < 4; i++)
                    {
                        var angle = i * Mathf.PI / 2f;
                        Part(extra, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(angle) * 0.022f, Mathf.Sin(angle) * 0.022f, 0f), new Vector3(0.018f, 0.09f, 0.018f), dark)
                            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    }

                    Part(t, PrimitiveType.Cylinder, new Vector3(0.05f, 0.03f, 0.02f), new Vector3(0.06f, 0.04f, 0.06f), color).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    muzzleZ = 0.3f;
                    break;
                case PaintWeaponType.Hose:
                    Part(t, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(0.04f, 0.1f, 0.045f), dark);
                    Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.09f), new Vector3(0.035f, 0.09f, 0.035f), color).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.19f), new Vector3(0.055f, 0.015f, 0.055f), dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(t, PrimitiveType.Sphere, new Vector3(0f, -0.06f, -0.06f), new Vector3(0.09f, 0.09f, 0.09f), color); // 물감 통
                    muzzleZ = 0.21f;
                    break;
                case PaintWeaponType.Bomb:
                    Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0.06f), new Vector3(0.12f, 0.07f, 0.12f), color);
                    Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.095f, 0.06f), new Vector3(0.09f, 0.01f, 0.09f), dark);
                    Part(t, PrimitiveType.Cube, new Vector3(0f, 0.13f, 0.06f), new Vector3(0.08f, 0.015f, 0.015f), dark); // 손잡이
                    muzzleZ = 0.12f;
                    break;
                default: // Shooter
                    Part(t, PrimitiveType.Cube, new Vector3(0f, -0.01f, 0.05f), new Vector3(0.05f, 0.07f, 0.16f), color);
                    Part(t, PrimitiveType.Cube, new Vector3(0f, -0.07f, 0.0f), new Vector3(0.035f, 0.08f, 0.04f), dark);
                    Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.17f), new Vector3(0.03f, 0.05f, 0.03f), dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0.03f), Vector3.one * 0.07f, color);
                    muzzleZ = 0.23f;
                    break;
            }

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(t, false);
            muzzle.localPosition = new Vector3(0f, 0f, muzzleZ);
            return root;
        }

        public static GameObject BuildRailgun(Material color, Material dark, out Transform muzzle, out Transform orb, out Transform[] coils)
        {
            var root = new GameObject("Weapon_Railgun");
            var t = root.transform;
            Part(t, PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.12f), new Vector3(0.075f, 0.06f, 0.42f), dark);
            Part(t, PrimitiveType.Cube, new Vector3(0f, -0.07f, -0.14f), new Vector3(0.08f, 0.13f, 0.16f), dark);
            for (var i = 0; i < 2; i++)
                Part(t, PrimitiveType.Cube, new Vector3(0f, i == 0 ? -0.025f : 0.025f, 0.22f), new Vector3(0.02f, 0.012f, 0.42f), color);
            coils = new Transform[3];
            for (var i = 0; i < coils.Length; i++)
            {
                coils[i] = new GameObject("Coil").transform;
                coils[i].SetParent(t, false);
                coils[i].localPosition = new Vector3(0f, 0f, 0.12f + i * 0.1f);
                for (var j = 0; j < 8; j++)
                {
                    var angle = j * Mathf.PI / 4f;
                    var part = Part(coils[i], PrimitiveType.Cylinder, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.055f,
                        new Vector3(0.012f, 0.023f, 0.012f), dark);
                    part.transform.localRotation = Quaternion.Euler(0f, 0f, j * 45f);
                }
            }
            orb = Part(t, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.4f), Vector3.one * 0.001f, color).transform;
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(t, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.44f);
            return root;
        }

        public static GameObject BuildMop(Material color, Material dark, out Transform head)
        {
            var root = new GameObject("Weapon_Mop");
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0f, MopLength / 2f), new Vector3(0.025f, MopLength / 2f, 0.025f), dark)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.localPosition = Vector3.forward * MopLength;
            Part(head, PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, 0.04f, 0.14f), color);
            for (var i = 0; i < 6; i++)
                Part(head, PrimitiveType.Cube, new Vector3((i - 2.5f) * 0.055f, -0.08f, 0f), new Vector3(0.035f, 0.15f, 0.09f), color);
            return root;
        }

        private static GameObject Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
