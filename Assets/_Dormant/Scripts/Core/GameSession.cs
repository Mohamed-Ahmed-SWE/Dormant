namespace Dormant.Core
{
    /// <summary>
    /// The save slot currently being played. Survives scene loads because it is static.
    /// </summary>
    public static class GameSession
    {
        public static SaveData Current { get; private set; }
        public static bool HasSession => Current != null;

        public static void Begin(SaveData data) => Current = data;

        public static void SaveNow() => SaveSystem.Save(Current);

        public static void End() => Current = null;
    }
}
