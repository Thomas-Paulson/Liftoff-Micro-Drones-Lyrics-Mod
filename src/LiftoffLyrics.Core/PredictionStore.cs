using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// One small text cache file per song and map. Missing or broken files load as an empty
    /// model, so the plugin always starts and the normal placement still runs.
    /// </summary>
    public static class PredictionStore
    {
        public const string FolderName = "prediction";
        public const string Extension = ".pred";
        public const string Header = "# LiftoffLyrics prediction cache v1";

        public static string Folder(string baseFolder)
        {
            if (string.IsNullOrEmpty(baseFolder))
            {
                return string.Empty;
            }

            return Path.Combine(baseFolder, FolderName);
        }

        /// <summary>Stable file path for one song and one map. Safe for any title.</summary>
        public static string FilePath(string baseFolder, string songKey, string mapKey)
        {
            if (string.IsNullOrEmpty(baseFolder))
            {
                return string.Empty;
            }

            var song = SafeName(songKey);
            var map = SafeName(mapKey);
            var hash = StableHash((songKey ?? string.Empty) + "|" + (mapKey ?? string.Empty));
            var name = song + "-" + map + "-" + hash + Extension;
            if (name.Length > 120)
            {
                name = name.Substring(0, 110) + "-" + hash + Extension;
            }

            return Path.Combine(Folder(baseFolder), name);
        }

        public static string SafeName(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "none";
            }

            var sb = new StringBuilder(text.Length);
            var lastDash = false;
            for (var i = 0; i < text.Length && sb.Length < 32; i++)
            {
                var c = char.ToLowerInvariant(text[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    lastDash = false;
                }
                else if (!lastDash && sb.Length > 0)
                {
                    sb.Append('-');
                    lastDash = true;
                }
            }

            var value = sb.ToString().Trim('-');
            return value.Length == 0 ? "none" : value;
        }

        private static string StableHash(string text)
        {
            unchecked
            {
                var hash = 5381u;
                for (var i = 0; i < text.Length; i++)
                {
                    hash = (hash * 33u) ^ text[i];
                }

                return hash.ToString("x8", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>1.156.38: build the cache text. The format is the same as before.</summary>
        public static string BuildText(string songKey, string mapKey, PredictionCache cache)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(4096);
                sb.AppendLine(Header);
                sb.AppendLine("song\t" + OneLine(songKey));
                sb.AppendLine("map\t" + OneLine(mapKey));
                sb.AppendLine("# cells: cell x y z dir visits moves");
                sb.AppendLine("# spots: line cellx celly cellz dir key text kind name type collider surface point normal right up count quality cap row pitch freeW freeH width height");

                var cells = new List<KeyValuePair<CellKey, CellStats>>();
                if (cache != null)
                {
                    cells.AddRange(cache.Cells);
                }

                cells.Sort(delegate(KeyValuePair<CellKey, CellStats> a, KeyValuePair<CellKey, CellStats> b)
                {
                    var cmp = a.Key.X.CompareTo(b.Key.X);
                    if (cmp != 0) return cmp;
                    cmp = a.Key.Y.CompareTo(b.Key.Y);
                    if (cmp != 0) return cmp;
                    cmp = a.Key.Z.CompareTo(b.Key.Z);
                    if (cmp != 0) return cmp;
                    return a.Key.Dir.CompareTo(b.Key.Dir);
                });

                for (var i = 0; i < cells.Count; i++)
                {
                    var key = cells[i].Key;
                    var stats = cells[i].Value;
                    var moves = new StringBuilder(32);
                    for (var m = 0; m < MoveKinds.Count; m++)
                    {
                        if (m > 0)
                        {
                            moves.Append(',');
                        }

                        moves.Append(stats.Moves[m].ToString(inv));
                    }

                    sb.Append("cell\t").Append(key.X.ToString(inv)).Append('\t')
                        .Append(key.Y.ToString(inv)).Append('\t')
                        .Append(key.Z.ToString(inv)).Append('\t')
                        .Append(key.Dir.ToString(inv)).Append('\t')
                        .Append(stats.Visits.ToString(inv)).Append('\t')
                        .Append(moves).AppendLine();

                    for (var s = 0; s < stats.Spots.Count; s++)
                    {
                        var spot = stats.Spots[s];
                        if (spot == null)
                        {
                            continue;
                        }

                        sb.Append("line\t")
                            .Append(key.X.ToString(inv)).Append('\t')
                            .Append(key.Y.ToString(inv)).Append('\t')
                            .Append(key.Z.ToString(inv)).Append('\t')
                            .Append(key.Dir.ToString(inv)).Append('\t')
                            .Append(OneLine(spot.LineKey)).Append('\t')
                            .Append(OneLine(spot.Text)).Append('\t')
                            .Append(OneLine(spot.Kind)).Append('\t')
                            .Append(OneLine(spot.Name)).Append('\t')
                            .Append(((int)spot.SurfaceType).ToString(inv)).Append('\t')
                            .Append(spot.ColliderId.ToString(inv)).Append('\t')
                            .Append(Point(spot.SurfacePoint, inv)).Append('\t')
                            .Append(Point(spot.Point, inv)).Append('\t')
                            .Append(Point(spot.Normal, inv)).Append('\t')
                            .Append(Point(spot.Right, inv)).Append('\t')
                            .Append(Point(spot.Up, inv)).Append('\t')
                            .Append(spot.Count.ToString(inv)).Append('\t')
                            .Append(spot.QualitySum.ToString("0.###", inv)).Append('\t')
                            .Append(spot.CapHeight.ToString("0.###", inv)).Append('\t')
                            .Append(spot.RowHeight.ToString("0.###", inv)).Append('\t')
                            .Append(spot.LinePitch.ToString("0.###", inv)).Append('\t')
                            .Append(spot.FreeWidth.ToString("0.###", inv)).Append('\t')
                            .Append(spot.FreeHeight.ToString("0.###", inv)).Append('\t')
                            .Append(spot.Width.ToString("0.###", inv)).Append('\t')
                            .Append(spot.Height.ToString("0.###", inv)).AppendLine();
                    }
                }

                return sb.ToString();
        }

        public static bool Save(string path, string songKey, string mapKey, PredictionCache cache, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path))
            {
                error = "no path";
                return false;
            }

            try
            {
                return SaveText(path, BuildText(songKey, mapKey, cache), out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>1.156.38: render and write on the background writer, in the same format.</summary>
        public static void SaveBackground(string path, string songKey, string mapKey, PredictionCache snapshot)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            BackgroundFileWriter.Queue(delegate
            {
                string error;
                try
                {
                    if (!SaveText(path, BuildText(songKey, mapKey, snapshot), out error))
                    {
                        BackgroundFileWriter.ReportError(error);
                    }
                }
                catch (Exception exception)
                {
                    // A failed cache write is never allowed to stop the background worker.
                    BackgroundFileWriter.ReportError(exception.Message);
                }
            });
        }

        private static bool SaveText(string path, string text, out string error)
        {
            error = string.Empty;
            try
            {
                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                var temp = path + ".tmp";
                File.WriteAllText(temp, text, Encoding.UTF8);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Load a cache file. Never throws; a missing or bad file gives an empty cache and a note.</summary>
        public static PredictionCache Load(string path, out string note)
        {
            var cache = new PredictionCache();
            note = "cache file missing; new model";
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return cache;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (Exception exception)
            {
                note = "bad cache file: " + exception.Message + "; new model";
                return cache;
            }

            if (lines.Length == 0)
            {
                note = "bad cache file: empty; new model";
                return cache;
            }

            var headerOk = false;
            var bad = 0;
            var cells = 0;
            var spots = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                var raw = lines[i] == null ? string.Empty : lines[i].Trim();
                if (raw.Length == 0)
                {
                    continue;
                }

                if (raw[0] == '#')
                {
                    if (string.Equals(raw, Header, StringComparison.Ordinal))
                    {
                        headerOk = true;
                    }

                    continue;
                }

                if (!headerOk)
                {
                    note = "bad cache file: wrong header; new model";
                    return new PredictionCache();
                }

                var parts = raw.Split('\t');
                if (parts.Length == 0)
                {
                    bad++;
                    continue;
                }

                if (string.Equals(parts[0], "song", StringComparison.Ordinal) ||
                    string.Equals(parts[0], "map", StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.Equals(parts[0], "cell", StringComparison.Ordinal))
                {
                    CellKey key;
                    int visits;
                    int[] moves;
                    if (parts.Length >= 7 && TryKey(parts, 1, out key) &&
                        int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out visits) &&
                        TryMoves(parts[6], out moves))
                    {
                        cache.Put(key, ClampCount(visits), moves, null);
                        cells++;
                    }
                    else
                    {
                        bad++;
                    }

                    continue;
                }

                if (string.Equals(parts[0], "line", StringComparison.Ordinal))
                {
                    LineSpot spot;
                    CellKey key;
                    if (parts.Length >= 25 && TryKey(parts, 1, out key) && TryLine(parts, out spot))
                    {
                        var stats = cache.Get(key);
                        var list = new List<LineSpot>(1);
                        list.Add(spot);
                        if (stats == null)
                        {
                            cache.Put(key, 0, null, list);
                        }
                        else
                        {
                            stats.Spots.Add(spot);
                        }

                        spots++;
                    }
                    else
                    {
                        bad++;
                    }

                    continue;
                }

                bad++;
            }

            if (!headerOk)
            {
                note = "bad cache file: wrong header; new model";
                return new PredictionCache();
            }

            note = bad > 0
                ? "cache loaded with " + bad.ToString(CultureInfo.InvariantCulture) + " bad line(s) skipped"
                : "cache loaded: " + cells.ToString(CultureInfo.InvariantCulture) + " cell(s), " +
                  spots.ToString(CultureInfo.InvariantCulture) + " line spot(s)";
            return cache;
        }

        private static bool TryKey(string[] parts, int start, out CellKey key)
        {
            key = new CellKey();
            int x, y, z, dir;
            if (!int.TryParse(parts[start], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) ||
                !int.TryParse(parts[start + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y) ||
                !int.TryParse(parts[start + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out z) ||
                !int.TryParse(parts[start + 3], NumberStyles.Integer, CultureInfo.InvariantCulture, out dir))
            {
                return false;
            }

            if (dir < 0 || dir > 7 || Math.Abs(x) > 1000000 || Math.Abs(y) > 1000000 || Math.Abs(z) > 1000000)
            {
                return false;
            }

            key = new CellKey { X = x, Y = y, Z = z, Dir = dir };
            return true;
        }

        private static bool TryMoves(string text, out int[] moves)
        {
            moves = new int[MoveKinds.Count];
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }

            var pieces = text.Split(',');
            for (var i = 0; i < pieces.Length && i < MoveKinds.Count; i++)
            {
                int count;
                if (!int.TryParse(pieces[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                {
                    return false;
                }

                moves[i] = ClampCount(count);
            }

            return true;
        }

        private static bool TryLine(string[] p, out LineSpot spot)
        {
            spot = null;
            try
            {
                var inv = CultureInfo.InvariantCulture;
                var key = p[5];
                var text = p[6];
                var kind = p[7];
                var name = p[8];
                int typeValue, collider;
                if (!int.TryParse(p[9], NumberStyles.Integer, inv, out typeValue) ||
                    !int.TryParse(p[10], NumberStyles.Integer, inv, out collider))
                {
                    return false;
                }

                Vec3 surface, point, normal, right, up;
                if (!TryPoint(p[11], out surface) || !TryPoint(p[12], out point) ||
                    !TryPoint(p[13], out normal) || !TryPoint(p[14], out right) ||
                    !TryPoint(p[15], out up))
                {
                    return false;
                }

                int count;
                double quality, cap, row, pitch, freeW, freeH, width, height;
                if (!int.TryParse(p[16], NumberStyles.Integer, inv, out count) ||
                    !TryDouble(p[17], out quality) || !TryDouble(p[18], out cap) ||
                    !TryDouble(p[19], out row) || !TryDouble(p[20], out pitch) ||
                    !TryDouble(p[21], out freeW) || !TryDouble(p[22], out freeH) ||
                    !TryDouble(p[23], out width) || !TryDouble(p[24], out height))
                {
                    return false;
                }

                if (typeValue < 0 || typeValue > (int)SurfaceType.Air ||
                    normal.SqrLength < 0.5 || right.SqrLength < 0.5 || up.SqrLength < 0.5)
                {
                    return false;
                }

                spot = new LineSpot
                {
                    LineKey = CleanTextField(key),
                    Text = CleanTextField(text),
                    Kind = CleanTextField(kind),
                    Name = CleanTextField(name),
                    SurfaceType = (SurfaceType)typeValue,
                    ColliderId = collider,
                    SurfacePoint = surface,
                    Point = point,
                    Normal = Vec3.Normalize(normal),
                    Right = Vec3.Normalize(right),
                    Up = Vec3.Normalize(up),
                    Count = Math.Max(0, Math.Min(1000000, count)),
                    QualitySum = Math.Max(0.0, Math.Min(1000000.0, quality)),
                    CapHeight = Math.Max(0.02, Math.Min(10.0, cap)),
                    RowHeight = Math.Max(0.02, Math.Min(10.0, row)),
                    LinePitch = Math.Max(1.0, Math.Min(4.0, pitch)),
                    FreeWidth = Math.Max(0.0, Math.Min(100.0, freeW)),
                    FreeHeight = Math.Max(0.0, Math.Min(100.0, freeH)),
                    Width = Math.Max(0.02, Math.Min(100.0, width)),
                    Height = Math.Max(0.02, Math.Min(100.0, height))
                };
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryPoint(string text, out Vec3 point)
        {
            point = Vec3.Zero;
            var parts = (text ?? string.Empty).Split(',');
            if (parts.Length != 3)
            {
                return false;
            }

            double x, y, z;
            if (!TryDouble(parts[0], out x) || !TryDouble(parts[1], out y) || !TryDouble(parts[2], out z))
            {
                return false;
            }

            if (Math.Abs(x) > 100000.0 || Math.Abs(y) > 100000.0 || Math.Abs(z) > 100000.0)
            {
                return false;
            }

            point = new Vec3(x, y, z);
            return true;
        }

        private static bool TryDouble(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static int ClampCount(int value)
        {
            return value < 0 ? 0 : (value > 100000000 ? 100000000 : value);
        }

        private static string Point(Vec3 value, CultureInfo inv)
        {
            return value.X.ToString("0.####", inv) + "," +
                   value.Y.ToString("0.####", inv) + "," +
                   value.Z.ToString("0.####", inv);
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length && sb.Length < 200; i++)
            {
                var c = text[i];
                sb.Append(c == '\t' || c == '\r' || c == '\n' ? ' ' : c);
            }

            return sb.ToString().Trim();
        }

        private static string CleanTextField(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.Length > 200 ? text.Substring(0, 200) : text;
        }
    }
}
