using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace JobExperienceWorld.Network
{
    /// <summary>
    /// 이 기기가 보이는 효과(물감·공·총 모양·이름표)를 그려야 하나.
    /// 클라이언트는 지금처럼 항상 그리고, 서버는 화면이 있을 때(관제 앱·관전 화면)만 그린다. 헤드리스 서버는 그리지 않는다.
    /// </summary>
    public static class NetworkVisuals
    {
        public static bool Renders(NetworkBehaviour behaviour) =>
            behaviour.IsClient || (behaviour.IsServer && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
    }
}
