using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.73 checks that a bright word mesh built without the outline font is owned and
    /// freed when the next word is sung, so a song cannot leak one mesh per word.
    /// </summary>
    internal static class WordMeshLeakCheck
    {
        public static void Run()
        {
            Program.Section("word mesh release (1.161.73): fallback bright meshes are owned and freed");

            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            var start = workshop.IndexOf("private NeonSignMesh BrightAt(", StringComparison.Ordinal);
            var end = start >= 0 ? workshop.IndexOf("public void Tick(", start, StringComparison.Ordinal) : -1;
            var body = start >= 0 && end > start ? workshop.Substring(start, end - start) : string.Empty;
            var led = body.IndexOf("Core = NeonMeshCache.ToMesh(built.Dots", StringComparison.Ordinal);
            var neon = body.IndexOf("Core = NeonMeshCache.ToMesh(geometry.Tubes", StringComparison.Ordinal);

            Program.Check(led >= 0 && neon > led &&
                          Count(body, "return new NeonSignMesh") == 2 &&
                          Count(body, "Owned = true") == 2 &&
                          body.IndexOf("Owned = true", led, StringComparison.Ordinal) > led &&
                          body.IndexOf("Owned = true", led, StringComparison.Ordinal) < neon &&
                          body.IndexOf("Owned = true", neon, StringComparison.Ordinal) > neon,
                "both fallback bright builds (LED and neon) mark their fresh mesh as owned");

            Program.Check(workshop.Contains("public void ReleaseWordMesh(NeonSignMesh mesh)") &&
                          Between(workshop, "public void ReleaseWordMesh(NeonSignMesh mesh)", "public NeonSignMesh Mesh(")
                              .Contains("if (mesh != null && mesh.Owned)") &&
                          workshop.Contains("NeonMeshCache.DisposeMesh(mesh);"),
                "ReleaseWordMesh frees only an owned mesh, so the fallback bright mesh must be owned to be released");

            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");
            var setBright = Between(patch, "public void SetBrightRange(int start, int count)", "public double ScreenShare(Camera cam)");
            var release = Between(patch, "public void Release()", "public void SetInView(bool visible)");
            var dispose = Between(patch, "public void Dispose()", "public bool IsAlive");
            Program.Check(setBright.Contains("_workshop.BrightRange(_fullText") &&
                          setBright.Contains("_workshop.BrightRangeShared(_fullText") &&
                          setBright.Contains("_workshop.ReleaseWordMesh(_brightMesh);") &&
                          release.Contains("_workshop.ReleaseWordMesh(_brightMesh);") &&
                          dispose.Contains("_workshop.ReleaseWordMesh(_brightMesh);"),
                "a wall piece frees the previous, released and disposed bright mesh through ReleaseWordMesh");

            var gate = Read("src/LiftoffLyrics/GatePanel.cs");
            Program.Check(gate.Contains("NeonMeshCache.DisposeMesh(_leftLitMesh);") &&
                          gate.Contains("NeonMeshCache.DisposeMesh(_rightLitMesh);") &&
                          gate.Contains("_workshop.Bright(text, words, _capHeight, true, Style)"),
                "gate lit meshes stay freed directly by the gate and are not changed by the ownership flag");
        }

        private static int Count(string text, string part)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(part, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += part.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var b = text.IndexOf(end, a + start.Length, StringComparison.Ordinal);
            return b > a ? text.Substring(a, b - a) : text.Substring(a);
        }

        private static string Read(string relativePath)
        {
            return File.Exists(relativePath) ? File.ReadAllText(relativePath) : string.Empty;
        }
    }
}
