using UnityEngine;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 이 기기의 조작 설정 (설정 창 SettingsMenu에서 바꾼다).
    /// 왼손잡이: 양손 역할을 바꾼다 — 주로 쓰는 손(기본 오른손) = 물감총·UI 레이·시점 맞추기 버튼,
    /// 다른 손 = 걷기 스틱·점프 트리거·HUD. 멀미 방지 비네트 세기(약·중·강, 기본 중). 미로 무서움 줄이기(지시서 054, 기본 꺼짐).
    /// 앱을 켤 때마다 오른손잡이·비네트 중으로 시작한다 (행사에서 헤드셋을 여러 학생이 돌려 쓰므로 저장하지 않음).
    /// </summary>
    public static class ControlSettings
    {
        private static bool _leftHanded;
        private static int _vignetteLevel = DefaultVignetteLevel;
        private static bool _gentleMaze;
        private static readonly int GentleId = Shader.PropertyToID("_MazeGentle");

        // 멀미 방지 비네트 세기: 약 · 중 · 강 (설정 창에서 학생마다 고른다)
        private static readonly float[] VignetteLevels = { 0.35f, 0.6f, 0.85f };
        private static readonly string[] VignetteNames = { "약", "중", "강" };
        private const int DefaultVignetteLevel = 1;

        /// <summary>설정이 바뀌면</summary>
        public static event System.Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _leftHanded = false;
            _vignetteLevel = DefaultVignetteLevel;
            _gentleMaze = false;
            Shader.SetGlobalFloat(GentleId, 0f);
            Changed = null;
        }

        public static bool LeftHanded
        {
            get => _leftHanded;
            set
            {
                if (_leftHanded == value)
                {
                    return;
                }

                _leftHanded = value;
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// 미로 무서움 줄이기 (지시서 054): 귀신이 흐릿하게(셰이더 전역 _MazeGentle 디더), 심장 소리 없음, 귀신 소리 작게.
        /// </summary>
        public static bool GentleMaze
        {
            get => _gentleMaze;
            set
            {
                if (_gentleMaze == value) return;
                _gentleMaze = value;
                Shader.SetGlobalFloat(GentleId, value ? 1f : 0f);
                Changed?.Invoke();
            }
        }

        /// <summary>비네트 단계를 약 → 중 → 강 → 약 순서로 바꾼다.</summary>
        public static void NextVignetteLevel()
        {
            _vignetteLevel = (_vignetteLevel + 1) % VignetteLevels.Length;
            Changed?.Invoke();
        }

        /// <summary>움직일 때 비네트 최대 세기 (0~1)</summary>
        public static float VignetteStrength => VignetteLevels[_vignetteLevel];

        public static string VignetteName => VignetteNames[_vignetteLevel];

        /// <summary>주로 쓰는 손 컨트롤러 (총·레이)</summary>
        public static OVRInput.Controller MainController => _leftHanded ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

        /// <summary>다른 손 컨트롤러 (걷기·HUD)</summary>
        public static OVRInput.Controller OffController => _leftHanded ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;

        /// <summary>주로 쓰는 손 트리거 = 물감총 발사</summary>
        public static OVRInput.Axis1D FireTrigger => _leftHanded ? OVRInput.Axis1D.PrimaryIndexTrigger : OVRInput.Axis1D.SecondaryIndexTrigger;

        /// <summary>다른 손 트리거 = 점프</summary>
        public static OVRInput.Button JumpButton => _leftHanded ? OVRInput.Button.SecondaryIndexTrigger : OVRInput.Button.PrimaryIndexTrigger;

        /// <summary>걷기 스틱 (다른 손)</summary>
        public static OVRInput.Axis2D MoveStick => _leftHanded ? OVRInput.Axis2D.SecondaryThumbstick : OVRInput.Axis2D.PrimaryThumbstick;

        /// <summary>주로 쓰는 손 스틱 (스틱 회전은 없음, 디버그 날기 위아래에만 쓴다)</summary>
        public static OVRInput.Axis2D MainStick => _leftHanded ? OVRInput.Axis2D.PrimaryThumbstick : OVRInput.Axis2D.SecondaryThumbstick;

        /// <summary>시점 다시 맞추기: 주로 쓰는 손의 위쪽 버튼 (오른손 B / 왼손 Y)</summary>
        public static OVRInput.Button RecenterButton => _leftHanded ? OVRInput.Button.Four : OVRInput.Button.Two;

        /// <summary>주로 쓰는 손 그립 (광장 손 카메라 셀카 전환)</summary>
        public static OVRInput.Axis1D MainGrip => _leftHanded ? OVRInput.Axis1D.PrimaryHandTrigger : OVRInput.Axis1D.SecondaryHandTrigger;

        /// <summary>주로 쓰는 손 아래쪽 버튼 (오른손 A / 왼손 X): 아레나 필살기, 광장 손 카메라 꺼내기</summary>
        public static OVRInput.Button SpecialButton => _leftHanded ? OVRInput.Button.Three : OVRInput.Button.One;

        public static Transform MainHandAnchor(OVRCameraRig rig) => _leftHanded ? rig.leftHandAnchor : rig.rightHandAnchor;
        public static Transform OffHandAnchor(OVRCameraRig rig) => _leftHanded ? rig.rightHandAnchor : rig.leftHandAnchor;
    }
}
