using UnityEngine;

namespace JobExperienceWorld.Network
{
    /// <summary>
    /// 이 기기 학생이 고른 캐릭터. 타이틀에서 정하고, World 씬에서 내 NetworkPlayer가 스폰될 때마다(재접속 포함) 적용한다.
    /// 광장 선택 패널에서 바꾸면 이 값도 바뀌어 재접속 때 최신 선택이 유지된다.
    /// </summary>
    public static class LocalPlayerChoice
    {
        public static int CharacterId { get; set; } = NetworkPlayer.NoCharacter;

        // 도메인 리로드가 꺼져 있어 Play 사이에 값이 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CharacterId = NetworkPlayer.NoCharacter;
        }
    }
}
