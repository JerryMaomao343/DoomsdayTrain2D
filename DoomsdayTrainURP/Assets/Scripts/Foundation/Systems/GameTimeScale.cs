public static class GameTimeScale
{
    public const float DefaultValue = 10f;

    public static float Current = DefaultValue;

    public static void ResetStaticState()
    {
        Current = DefaultValue;
    }
}
