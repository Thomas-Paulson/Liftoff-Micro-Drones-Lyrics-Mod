using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 emphasis extra round: colour priority, the companion pair switch, the
    /// slightly larger bulge and the ghost copies above and below an emphasised word,
    /// with their move, fade and reset on line change, song end and pause.
    /// </summary>
    internal static class EmphasisGhostCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 emphasis extra look: colour priority, pair switch, bulge, ghost copies, reset");

            CheckGhostPlan();
            CheckColourPriority();
            CheckPairSwitch();
            CheckGhostWiring();
            CheckGhostReset();
        }

        private static void CheckGhostPlan()
        {
            var perSide = EmphasisEffect.GhostCopiesPerSide;
            var count = EmphasisEffect.GhostCount;
            var scales = new double[count];
            var opacities = new double[count];
            var offsets = new double[count];
            for (var i = 0; i < count; i++)
            {
                scales[i] = EmphasisEffect.GhostCopyScale(i);
                opacities[i] = EmphasisEffect.GhostCopyOpacity(i);
                offsets[i] = EmphasisEffect.GhostCopyOffset(i);
            }

            var nearest = scales[0] > 0.0 && scales[0] < 1.0 &&
                          (1.0 - scales[0]) <= 0.05 &&
                          Math.Abs(scales[0] - scales[perSide]) < 1e-9;
            Program.Check(count == perSide * 2 && perSide == 4 && nearest,
                "the nearest ghost copy above and the nearest below are within a few percent of the main word size (got " +
                scales[0].ToString("0.00") + " of the main size each)");

            var monotonic = true;
            for (var step = 0; step < perSide; step++)
            {
                var up = step;
                var down = perSide + step;
                monotonic &= scales[up] > 0.0 && opacities[up] > 0.0 && offsets[up] > 0.0;
                monotonic &= Math.Abs(scales[up] - scales[down]) < 1e-9;
                monotonic &= Math.Abs(opacities[up] - opacities[down]) < 1e-9;
                monotonic &= Math.Abs(offsets[down] + offsets[up]) < 1e-9;
                if (step > 0)
                {
                    monotonic &= scales[step] < scales[step - 1];
                    monotonic &= opacities[step] < opacities[step - 1];
                    monotonic &= offsets[step] > offsets[step - 1];
                }
            }

            var bulgeRest = EmphasisEffect.Bulge(0.0);
            var bulgeFull = EmphasisEffect.Bulge(1.0);
            var bulgeHalf = EmphasisEffect.Bulge(0.5);
            var bulgeOk = Math.Abs(bulgeRest - 1.0) < 1e-9 && bulgeFull > 1.0 && bulgeFull <= 1.08 &&
                          bulgeHalf > bulgeRest && bulgeHalf < bulgeFull &&
                          Math.Abs(EmphasisEffect.Bulge(-1.0) - 1.0) < 1e-9 &&
                          Math.Abs(EmphasisEffect.Bulge(2.0) - bulgeFull) < 1e-9;
            Program.Check(monotonic && opacities[0] < 0.6 && bulgeOk,
                "ghost copies repeat outward on both sides with size and opacity falling monotonically away from the main word and the small bulge from 1.00 at rest to " +
                bulgeFull.ToString("0.###") + " shown");

            var upFlat = true;
            var downSlanted = true;
            for (var i = 0; i < count; i++)
            {
                var mirrored = EmphasisEffect.GhostCopyMirrored(i);
                var slant = EmphasisEffect.GhostCopySlant(i);
                if (i < perSide)
                {
                    upFlat &= !mirrored && Math.Abs(slant) < 1e-9;
                }
                else
                {
                    downSlanted &= mirrored && slant > 0.0;
                }
            }

            downSlanted &= EmphasisEffect.GhostCopySlant(perSide) == EmphasisEffect.GhostDownSlantDegrees &&
                           !EmphasisEffect.GhostCopyMirrored(-1) && !EmphasisEffect.GhostCopyMirrored(count) &&
                           EmphasisEffect.GhostCopySlant(count) == 0.0;
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs").Replace("\r\n", "\n");
            var mesh = Between(neon, "private void ApplyGhostMesh(NeonSignMesh mesh)", "private void DisableGhosts()");
            var centre = new Vec3(1.85, 0.32, 0.06);
            const double height = 0.7;
            const double scale = 0.96;
            var centred = true;
            var steps = new[] { 0, perSide };
            for (var s = 0; s < steps.Length; s++)
            {
                var index = steps[s];
                var mirrored = EmphasisEffect.GhostCopyMirrored(index);
                var slant = EmphasisEffect.GhostCopySlant(index);
                var step = EmphasisEffect.GhostCopyOffset(index);
                var targetY = centre.Y + step * height;
                var depth = slant > 0.0 ? 0.5 * height * scale * Math.Sin(slant * Math.PI / 180.0) : 0.0;
                var targetZ = centre.Z + 0.002 - depth;
                var local = EmphasisEffect.GhostLocalPosition(centre, targetY, targetZ, scale,
                    mirrored, slant);
                var radians = slant * Math.PI / 180.0;
                var cos = Math.Cos(radians);
                var sin = Math.Sin(radians);
                var sy = centre.Y * scale * (mirrored ? -1.0 : 1.0);
                var sz = centre.Z * scale;
                var landedX = local.X + centre.X * scale;
                var landedY = local.Y + sy * cos - sz * sin;
                var landedZ = local.Z + sy * sin + sz * cos;
                centred &= Math.Abs(landedX - centre.X) < 1e-9 &&
                           Math.Abs(landedY - targetY) < 1e-9 &&
                           Math.Abs(landedZ - targetZ) < 1e-9 &&
                           Math.Abs(local.X - centre.X * (1.0 - scale)) < 1e-9;
            }

            Program.Check(upFlat && downSlanted &&
                          mesh.Contains("var mirrored = EmphasisEffect.GhostCopyMirrored(i);") &&
                          mesh.Contains("var slant = (float)EmphasisEffect.GhostCopySlant(i);") &&
                          mesh.Contains("ghost.localRotation = slant > 0f") &&
                          mesh.Contains("Quaternion.Euler(slant, 0f, 0f)") &&
                          mesh.Contains(": Quaternion.identity;") &&
                          mesh.Contains("new Vector3(scale, -scale, scale)") &&
                          mesh.Contains(": Vector3.one * scale;"),
                "the down ghost run is mirrored top to bottom and slanted " + EmphasisEffect.GhostDownSlantDegrees +
                " degrees away from the viewer, and the up run stays upright and flat");
            Program.Check(centred &&
                          mesh.Contains("EmphasisEffect.GhostLocalPosition(") &&
                          mesh.Contains("new Vec3(bounds.center.x, bounds.center.y, bounds.center.z)") &&
                          mesh.Contains("ghost.localPosition = new Vector3((float)local.X, (float)local.Y, (float)local.Z);") &&
                          !mesh.Contains("bounds.center.x, bounds.center.y + step"),
                "ghost copies stay centred on the main word: the mesh origin is its lower-left corner, so the upper upright copy and the lower mirrored slanted copy each offset their own transformed centre and land on the word centre plus their step");
        }

        private static void CheckColourPriority()
        {
            var report = new StringBuilder();
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs").Replace("\r\n", "\n");
            var osd = Read("src", "LiftoffLyrics", "OsdView.cs").Replace("\r\n", "\n");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs").Replace("\r\n", "\n");
            var mostRecent = Between(patch, "public void SetMostRecent(bool on, Color recentColour)",
                "public void ClearEmphasis()");
            var restore = Between(patch, "public void RestoreEmphasis(EmphasisMark emphasis, int localWord)",
                "public void UpdateEmphasis(");
            var lit = Between(osd, "private void SetLitWord(int word, Color normal, int lineIndex)",
                "private string BuildLitText(int word)");
            var reveal = Between(painter, "private void RevealPatches(double songTime)",
                "private void FindLatestWord(");

            var allowed = EmphasisEffect.MostRecentAllowed(false, false) &&
                          !EmphasisEffect.MostRecentAllowed(true, false) &&
                          !EmphasisEffect.MostRecentAllowed(false, true) &&
                          !EmphasisEffect.MostRecentAllowed(true, true);
            Program.Check(allowed,
                "colour priority rule: the most-recent colour is allowed only on a word that is not emphasised and not fading");

            Program.Check(mostRecent.Contains("MostRecentAllowed(_emphasis.IsEmphasised, FadingGhost)") &&
                          mostRecent.Contains("on = false;") &&
                          restore.Contains("_brightColour = _colour;") &&
                          restore.Contains("_mostRecent = false;") &&
                          !restore.Contains("_mostRecent ? _recentColour : _colour") &&
                          reveal.Contains("!patch.EmphasisMarkInUse.IsEmphasised") &&
                          lit.Contains("var emphasised = false;") &&
                          lit.Contains("emphasised = true;") &&
                          lit.Contains("if (!emphasised && _settings != null && _settings.ActiveRecent)"),
                "an emphasised word always keeps the emphasis colour: most-recent colour never overrides it on placed words, after emphasis is restored, on the bright layer or on the on-screen line");
            report.AppendLine("colour priority: emphasis colour always wins over most-recent colour");
        }

        private static void CheckPairSwitch()
        {
            var report = new StringBuilder();
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs").Replace("\r\n", "\n");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs").Replace("\r\n", "\n");
            var bothOn = ControlSettings.PairOn(true, true);
            var oneOn = ControlSettings.PairOn(true, false) || ControlSettings.PairOn(false, true) ||
                        ControlSettings.PairOn(false, false);
            var nextOn = ControlSettings.PairNext(true, true);
            var nextOff = ControlSettings.PairNext(true, true);
            var pairOk = bothOn && !oneOn && !nextOn && !nextOff &&
                         ControlSettings.PairNext(true, false) && ControlSettings.PairNext(false, true) &&
                         ControlSettings.PairNext(false, false);
            Program.Check(pairOk && protocol.Contains("public static bool PairOn(bool emphasisColour, bool mostRecentColour)") &&
                          protocol.Contains("public static bool PairNext(bool emphasisColour, bool mostRecentColour)"),
                "pair switch state: on only when emphasis colour and most-recent colour are both on, and one click sends both to the next state");

            var handler = Between(form, "_chkEmphasisRecent.CheckedChanged +=", "Register(look, _chkEmphasisRecent);");
            var apply = Between(form, "_chkEmphasis.Checked = status.EmphasisColour;",
                "_chkAiEmphasis.Checked = status.AiEmphasis;");
            Program.Check(form.Contains("private CheckBox _chkEmphasisRecent;") &&
                          form.Contains("Text = \"Both colours on\",") &&
                          form.Contains("Location = new Point(526, 200),") &&
                          handler.Contains("var next = ControlSettings.PairNext(_chkEmphasis.Checked, _chkRecent.Checked);") &&
                          handler.Contains("SendSet(ControlSettings.EmphasisColourKey, next ? \"on\" : \"off\");") &&
                          handler.Contains("SendSet(ControlSettings.MostRecentColourKey, next ? \"on\" : \"off\");") &&
                          handler.Contains("_chkEmphasisRecent.Checked = next;") &&
                          apply.Contains("_chkEmphasisRecent.Checked = ControlSettings.PairOn(status.EmphasisColour,") &&
                          apply.Contains("status.MostRecentColour);") &&
                          !form.Contains("MakeCheck(look, \"Both colours on\""),
                "the companion Look tab has one new switch that turns both colours on or off in one click and shows on only when both are on");
            report.AppendLine("companion switch: Both colours on -> emphasis_colour and most_recent_colour together");
        }

        private static void CheckGhostWiring()
        {
            var report = new StringBuilder();
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs").Replace("\r\n", "\n");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs").Replace("\r\n", "\n");
            var update = Between(patch, "public void UpdateEmphasis(", "public void SettleEmphasis()");
            var setGhost = Between(neon, "public void SetEmphasisGhost(float amount)", "public void SetEmphasisPose(float scale)");
            var ensure = Between(neon, "private void EnsureGhosts()", "private void ApplyGhostMesh(NeonSignMesh mesh)");
            var mesh = Between(neon, "private void ApplyGhostMesh(NeonSignMesh mesh)", "private void DisableGhosts()");
            var colours = Between(neon, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var visibility = Between(neon, "private void UpdateVisibility(bool visible)", "private static Color Hue(Color colour)");
            var show = Between(neon, "public void Show(NeonSignMesh mesh, Color colour,", "public void SetPose(");

            var attached = ensure.Contains("AddPart(_root.transform, \"ghost\" + i") &&
                           mesh.Contains("_ghostFilters[i].sharedMesh = core;") &&
                           !mesh.Contains("new Mesh") && !mesh.Contains("SetVertices") &&
                           !mesh.Contains("SetTriangles") &&
                           mesh.Contains("EmphasisEffect.GhostCopyOffset(i)") &&
                           mesh.Contains("EmphasisEffect.GhostCopyScale(i)");
            var moveRigid = Between(patch, "public void MoveRigid(", "public void FacePlayer(");
            var facePlayer = Between(patch, "public void FacePlayer(", "public void BeginDock()");
            var setPose = Between(neon, "public void SetPose(Vector3 position, Quaternion rotation)", "public void SetDim(float dim)");
            var movesWithWord = ensure.Contains("AddPart(_root.transform, \"ghost\" + i") &&
                                mesh.Contains("ghost.localPosition = new Vector3(") &&
                                mesh.Contains("ghost.localRotation =") &&
                                mesh.Contains("ghost.localScale =") &&
                                !mesh.Contains(".position =") && !mesh.Contains(".rotation =") &&
                                show.Contains("ApplyGhostMesh(mesh);") &&
                                setPose.Contains("_root.transform.position = position;") &&
                                setPose.Contains("_root.transform.rotation = rotation;") &&
                                moveRigid.Contains("_root.transform.position = newPosition;") &&
                                moveRigid.Contains("_sign.SetPose(basePosition, newRotation);") &&
                                facePlayer.Contains("_sign.SetPose(basePosition, rotation);") &&
                                !patch.Contains("_ghostRenderers") &&
                                !update.Contains(".transform") && !update.Contains("localPosition") &&
                                !update.Contains("localScale") && !update.Contains("Rebuild") &&
                                !update.Contains("new Mesh") && !update.Contains("new Material") &&
                                !update.Contains("GetComponent") && !update.Contains("SetVertices");
            Program.Check(movesWithWord,
                "every ghost copy is a child of the main sign with only local layout, so the whole set moves, turns and fades with the sign as one object without any per-frame transform work or mesh rebuild");

            var lazyCheap = attached &&
                            setGhost.Contains("EnsureGhosts();") &&
                            ensure.Contains("if (_ghostRenderers != null || _root == null)") &&
                            ensure.Contains("_ghostRenderers[i].enabled = false;") &&
                            !show.Contains("new Material") && !show.Contains("EnsureGhosts()") &&
                            colours.Contains("ghost.a = alpha * _emphasisGhost * (float)EmphasisEffect.GhostCopyOpacity(i);") &&
                            visibility.Contains("_emphasisGhost > 0.002f");
            Program.Check(lazyCheap,
                "ghost copies share the word mesh, are built once only when an emphasised word needs them, and add no per-frame mesh or material build; normal words build none");
            report.AppendLine("ghost copies: children of the sign root, shared mesh, built only on emphasised words");
        }

        private static void CheckGhostReset()
        {
            var report = new StringBuilder();
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs").Replace("\r\n", "\n");
            var neon = Read("src", "LiftoffLyrics", "NeonSign.cs").Replace("\r\n", "\n");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs").Replace("\r\n", "\n");

            var place = Between(patch, "public void Place(", "private void Store(");
            var release = Between(patch, "public void Release()", "public void SetInView(");
            var clear = Between(patch, "public void ClearEmphasis()", "public void RestoreEmphasis(");
            var update = Between(patch, "public void UpdateEmphasis(", "public void SettleEmphasis()");
            var settle = Between(patch, "public void SettleEmphasis()", "/// <summary>Make the word flat");
            var restore = Between(patch, "public void RestoreEmphasis(EmphasisMark emphasis, int localWord)",
                "public void UpdateEmphasis(");
            var showReset = Between(neon, "if (firstShow)", "_led = mesh.Led;");
            var hide = Between(neon, "public void Hide()", "private void SetVisible(");
            var core = Between(painter, "RevealPatches(songTime);", "_dockTrack = track;");
            var retire = Between(painter, "private void Retire(int index)", "private void ClearEmptyState()");

            var step = SmoothFrameClock.StepFade(0.0, 1.0, false, 0.05, EmphasisEffect.LandRiseSeconds);
            for (var i = 0; i < 20; i++)
            {
                step = SmoothFrameClock.StepFade(step, 1.0, false, 0.05, EmphasisEffect.LandRiseSeconds);
            }

            var down = step;
            for (var i = 0; i < 40; i++)
            {
                down = SmoothFrameClock.StepFade(down, 0.0, false, 0.05, EmphasisEffect.LandRiseSeconds);
            }

            var holdHitch = SmoothFrameClock.StepFade(0.5, 1.0, true, 0.05, EmphasisEffect.LandRiseSeconds);
            var fadeOk = step > 0.98 && down < 0.01 && Math.Abs(holdHitch - 0.5) < 1e-9;
            Program.Check(fadeOk &&
                          update.Contains("var ghostTarget = elapsed >= 0.0 ? 1.0 : 0.0;") &&
                          update.Contains("SmoothFrameClock.StepFade(_emphasisGhostShown, ghostTarget, hitch,") &&
                          update.Contains("_sign.SetEmphasisGhost(_emphasisGhostShown);") &&
                          update.Contains("_sign.SetEmphasisPose(bulge);") &&
                          update.Contains("_brightSign.SetEmphasisPose(bulge);"),
                "ghost copies fade in with the word on the shared smooth frame clock, follow the main alpha and return to zero when the word stops; the bulge uses the same clock and a hitch holds both");

            Program.Check(place.Contains("_emphasisGhostShown = 0f;") &&
                          restore.Contains("_emphasisGhostShown = 0f;") &&
                          release.Contains("_emphasisGhostShown = 0f;") &&
                          clear.Contains("_emphasisGhostShown = 0f;") &&
                          clear.Contains("_sign.SetEmphasisGhost(0f);") &&
                          clear.Contains("_sign.SetEmphasisPose(1f);") &&
                          clear.Contains("_brightSign.SetEmphasisPose(1f);") &&
                          update.Contains("_sign.SetEmphasisGhost(0f);") &&
                          update.Contains("_sign.SetEmphasisPose(1f);") &&
                          showReset.Contains("_emphasisGhost = 0f;") &&
                          showReset.Contains("_emphasisPose = 1f;") &&
                          hide.Contains("_emphasisGhost = 0f;") &&
                          hide.Contains("_emphasisPose = 1f;") &&
                          retire.Contains("patch.Release();"),
                "line change and song end reset every ghost copy and the bulge: a fresh and released word starts at zero, a hidden or shown sign clears both, and emphasis off clears them on both signs");

            Program.Check(settle.Contains("_emphasisShown = 0f;") &&
                          settle.Contains("_emphasisBloomShown = 0f;") &&
                          settle.Contains("_emphasisGhostShown = 0f;") &&
                          settle.Contains("_sign.SetEmphasisGhost(0f);") &&
                          settle.Contains("_sign.SetEmphasisPose(1f);") &&
                          settle.Contains("_brightSign.SetEmphasisPose(1f);") &&
                          core.Contains("if (playing)") &&
                          core.Contains("_patches[i].UpdateEmphasis(songTime, _hitchFrame, _frameSeconds);") &&
                          core.Contains("_patches[i].SettleEmphasis();") &&
                          core.IndexOf("_patches[i].UpdateEmphasis(songTime", StringComparison.Ordinal) <
                          core.IndexOf("_patches[i].SettleEmphasis();", StringComparison.Ordinal),
                "pause sends every emphasis effect back to rest through SettleEmphasis and stops the per-frame emphasis update while paused, so no ghost copy, bulge or swell stays stuck");
            report.AppendLine("reset: place, release, clear, guard, show and hide reset ghosts; pause settles every piece");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : string.Empty;
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n");
        }
    }
}
