using UnityEngine;

namespace JobExperienceWorld.Network
{
    /// <summary>
    /// 이 기기 학생이 고른 캐릭터. 타이틀에서 정하고, World 씬에서 내 NetworkPlayer가 스폰될 때마다(재접속 포함) 적용한다.
    /// 광장 선택 패널에서 바꾸면 이 값도 바뀌어 재접속 때 최신 선택이 유지된다.
    /// 학생 PC 게임(지시서 022)은 실행 인수 -characterId n으로 처음 값을 받는다 (타이틀이 그 캐릭터를 미리 고름).
    /// </summary>
    public static class LocalPlayerChoice
    {
        public static int CharacterId { get; set; } = NetworkPlayer.NoCharacter;

        // 도메인 리로드가 꺼져 있어 Play 사이에 값이 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CharacterId = CommandLineId(System.Environment.GetCommandLineArgs());
        }

        /// <summary>실행 인수 -characterId n (1 이상). 없거나 잘못되면 NoCharacter.</summary>
        public static int CommandLineId(string[] args)
        {
            var i = System.Array.IndexOf(args, "-characterId");
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var id) && id > 0)
            {
                Debug.Log($"[LocalPlayerChoice] 실행 인수 -characterId {id}");
                return id;
            }

            return NetworkPlayer.NoCharacter;
        }
    }
}
