using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 튜토리얼 단계 체크포인트. 이 기기의 플레이어가 상자 영역에 들어오면 표시등을 초록으로 바꾸고,
    /// 떨어졌을 때 돌아올 지점(이 오브젝트의 위치·방향)으로 저장한다.
    /// 트리거 대신 매 프레임 위치를 확인한다 (체크포인트 수가 적고, CharacterController 트리거 이벤트에 의존하지 않기 위해).
    /// </summary>
    public class TutorialCheckpoint : MonoBehaviour
    {
        [Tooltip("이 오브젝트 기준 감지 상자 크기 (바닥 중심)")]
        [SerializeField] private Vector3 _size = new Vector3(3f, 3f, 2f);
        [SerializeField] private Renderer _indicator;
        [SerializeField] private Text _label;
        [SerializeField] private string _doneMessage = "완료!";
        [SerializeField] private Color _doneColor = new Color(0.25f, 0.85f, 0.4f);

        private bool _done;
        private Material _sharedIndicator;
        private string _startText;
        private Color _startColor;

        private void Update()
        {
            if (_done)
            {
                return;
            }

            var player = PlayerLocomotion.Local;
            if (player == null || !Contains(player.transform.position))
            {
                return;
            }

            _done = true;
            player.SetRespawnPoint(transform.position, transform.rotation);

            if (_indicator != null)
            {
                if (_sharedIndicator == null) _sharedIndicator = _indicator.sharedMaterial;
                _indicator.material.color = _doneColor; // 인스턴스 머티리얼 (체크포인트마다 따로)
            }

            if (_label != null)
            {
                if (_startText == null)
                {
                    _startText = _label.text;
                    _startColor = _label.color;
                }

                _label.text = _doneMessage;
                _label.color = _doneColor;
            }
        }

        /// <summary>다시 지나가면 또 저장하게 되돌린다 (레이스를 처음부터 다시 달릴 때, 지시서 024).</summary>
        public void Rearm()
        {
            if (!_done)
            {
                return;
            }

            _done = false;
            if (_indicator != null && _sharedIndicator != null)
            {
                Destroy(_indicator.material); // 처음 지날 때 만든 인스턴스를 버리고 공유 머티리얼로 돌아간다
                _indicator.sharedMaterial = _sharedIndicator;
            }

            if (_label != null && _startText != null)
            {
                _label.text = _startText;
                _label.color = _startColor;
            }
        }

        private bool Contains(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            return Mathf.Abs(local.x) <= _size.x / 2f && local.y >= -0.5f && local.y <= _size.y && Mathf.Abs(local.z) <= _size.z / 2f;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, _size.y / 2f, 0f), _size);
        }
    }
}
