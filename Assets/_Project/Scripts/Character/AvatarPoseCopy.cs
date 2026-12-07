using UnityEngine;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Character
{
    /// <summary>
    /// 거울 속 아바타가 내 아바타(내 눈에는 숨겨져 있지만 AvatarAnimator가 자세를 만든다)의 팔·다리·머리 자세를 그대로 따라 하게 한다.
    /// 같은 이름 본의 로컬 회전만 복사한다. 거울 공간은 부모가 z 반전(scale z = -1)이라 같은 로컬 값이 곧 거울에 비친 자세가 된다.
    /// 몸 위치·방향·크기는 거울 아바타의 AvatarBody가 거울 머리를 따라 정한다. 원본이 없으면(접속 전) 아무것도 하지 않는다.
    /// </summary>
    [DefaultExecutionOrder(170)] // 원본 AvatarAnimator(160)가 자세를 만든 뒤
    public class AvatarPoseCopy : MonoBehaviour
    {
        private static readonly string[] BoneNames =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "Left_Shoulder", "Left_UpperArm", "Left_LowerArm", "Left_Hand",
            "Right_Shoulder", "Right_UpperArm", "Right_LowerArm", "Right_Hand",
            "Left_UpperLeg", "Left_LowerLeg", "Left_Foot",
            "Right_UpperLeg", "Right_LowerLeg", "Right_Foot",
        };

        private Transform _source;
        private Transform[] _sourceBones;
        private Transform[] _targetBones;

        /// <summary>따라 할 아바타 루트 (내 플레이어의 Avatar). null이면 멈춘다.</summary>
        public Transform Source
        {
            get => _source;
            set
            {
                if (_source == value)
                {
                    return;
                }

                _source = value;
                _sourceBones = _source != null ? FindBones(_source) : null;
            }
        }

        private void Awake()
        {
            _targetBones = FindBones(transform);
        }

        private static Transform[] FindBones(Transform root)
        {
            var bones = new Transform[BoneNames.Length];
            for (var i = 0; i < BoneNames.Length; i++)
            {
                bones[i] = CharacterContract.FindBone(root, BoneNames[i]);
            }

            return bones;
        }

        private void LateUpdate()
        {
            if (_source == null || _sourceBones == null)
            {
                return;
            }

            for (var i = 0; i < _targetBones.Length; i++)
            {
                if (_targetBones[i] != null && _sourceBones[i] != null)
                {
                    _targetBones[i].localRotation = _sourceBones[i].localRotation;
                }
            }
        }
    }
}
