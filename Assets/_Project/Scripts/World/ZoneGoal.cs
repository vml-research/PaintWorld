using UnityEngine;

namespace JobExperienceWorld.World
{
    public static class ZoneGoal
    {
        public static string Text { get; private set; } = "";
        public static void Set(string text) => Text = text ?? "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear() => Text = "";
    }
}
