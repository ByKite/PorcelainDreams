public static class SeamFit
{
    public static bool Accept(float rmsMetres, float maxMetres, float angleDegrees, bool neighbour) =>
        neighbour &&
        rmsMetres >= 0f && rmsMetres <= 0.012f &&
        maxMetres >= rmsMetres && maxMetres <= 0.020f &&
        angleDegrees >= 0f && angleDegrees <= 15f;

    public static bool Hint(float rmsMetres, float angleDegrees, bool wasHint) =>
        rmsMetres >= 0f && rmsMetres <= (wasHint ? 0.032f : 0.025f) &&
        angleDegrees >= 0f && angleDegrees <= (wasHint ? 35f : 25f);
}
