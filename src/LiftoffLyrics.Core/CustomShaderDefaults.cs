namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The custom shader's reference values, in one place. The shader's own property
    /// defaults repeat them because ShaderLab cannot read C# constants; these are the
    /// values the config and the material use.
    /// </summary>
    public static class CustomShaderDefaults
    {
        public const int Stops = 4;
        public const string Colours = "55cfa6,a9f66c,72f6a4,ffd23a";
        public const float ScrollSpeed = 0.08f;
        public const float GlowPower = 4.45f;
        public const float BevelDepth = 0.10f;
    }
}
