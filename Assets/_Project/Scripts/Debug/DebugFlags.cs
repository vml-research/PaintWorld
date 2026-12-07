using JobExperienceWorld.Config;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.DebugTools
{
    public static class DebugFlags
    {
        public static bool Enabled => Application.isEditor || (AppConfigLoader.Current?.debug ?? false);
        public static bool ServerAllowsCheats(NetworkManager nm) => Application.isEditor || (nm != null && nm.IsHost) || (AppConfigLoader.Current?.debug ?? false);
    }
}
