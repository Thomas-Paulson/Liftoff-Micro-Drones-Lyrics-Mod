using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LiftoffLyrics.Core
{
    public enum SafeFileState
    {
        Missing,
        Empty,
        Ok,
        Corrupt,
        Busy,
        Unreadable
    }

    public sealed class SafeFileReadResult
    {
        public SafeFileState State;
        public string Text = string.Empty;
        public string Message = string.Empty;
        public string BackupPath = string.Empty;
    }

    /// <summary>
    /// Small file helpers shared by every file the mod reads or writes. A missing, empty,
    /// corrupt, wrong-encoding or read-only file gives a plain result and never throws.
    /// A corrupt file is copied to name.bad-&lt;time&gt; before it is replaced. 1.89.0.
    /// </summary>
    public static class FileResilience
    {
        public const string BadTag = ".bad-";
        public const int DefaultMaxBytes = 4 * 1024 * 1024;
        private const int SharedWriteAttempts = 6;
        private const int MoveFileReplaceExisting = 0x1;
        private const int MoveFileWriteThrough = 0x8;
        private static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileExW(string existingFileName, string newFileName, int flags);

        // 1.161.16: Render a new file under the target name with no moment where the name
        // is missing. File.Replace on Windows can remove the old name first, which makes a
        // reader that checks File.Exists see a missing file during another save.
        private static void ReplaceWholeFile(string temp, string path)
        {
            if (IsWindows)
            {
                if (!MoveFileExW(temp, path, MoveFileReplaceExisting | MoveFileWriteThrough))
                {
                    var code = Marshal.GetLastWin32Error();
                    throw new IOException("the file could not be replaced (error " +
                                          code.ToString(CultureInfo.InvariantCulture) + ")");
                }

                return;
            }

            File.Replace(temp, path, null);
        }

        /// <summary>Read a text file as strict UTF-8. Never throws.</summary>
        public static SafeFileReadResult ReadText(string path, int maxBytes = DefaultMaxBytes)
        {
            var result = new SafeFileReadResult();
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    result.State = SafeFileState.Missing;
                    result.Message = "file path is empty";
                    return result;
                }

                if (!File.Exists(path))
                {
                    result.State = SafeFileState.Missing;
                    result.Message = "file not found";
                    return result;
                }

                byte[] bytes;
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (maxBytes > 0 && stream.Length > maxBytes)
                        {
                            result.State = SafeFileState.Corrupt;
                            result.Message = "file is too large";
                            return result;
                        }

                        var length = (int)Math.Min(stream.Length, maxBytes > 0 ? maxBytes : int.MaxValue);
                        bytes = new byte[length];
                        var read = 0;
                        while (read < length)
                        {
                            var got = stream.Read(bytes, read, length - read);
                            if (got <= 0)
                            {
                                break;
                            }

                            read += got;
                        }

                        if (read != length)
                        {
                            Array.Resize(ref bytes, read);
                        }
                    }
                }
                catch (UnauthorizedAccessException exception)
                {
                    result.State = SafeFileState.Unreadable;
                    result.Message = "file is read-only or locked: " + exception.Message;
                    return result;
                }
                catch (IOException exception)
                {
                    result.State = SafeFileState.Busy;
                    result.Message = "file is busy: " + exception.Message;
                    return result;
                }

                if (bytes.Length == 0)
                {
                    result.State = SafeFileState.Empty;
                    result.Message = "file is empty";
                    return result;
                }

                if (bytes.Length >= 2 &&
                    ((bytes[0] == 0xFF && bytes[1] == 0xFE) ||
                     (bytes[0] == 0xFE && bytes[1] == 0xFF)))
                {
                    result.State = SafeFileState.Corrupt;
                    result.Message = "file is not UTF-8 text";
                    return result;
                }

                if (bytes.Length >= 4)
                {
                    var zeroEven = 0;
                    var zeroOdd = 0;
                    for (var i = 0; i < bytes.Length; i++)
                    {
                        if (bytes[i] == 0)
                        {
                            if ((i & 1) == 0)
                            {
                                zeroEven++;
                            }
                            else
                            {
                                zeroOdd++;
                            }
                        }
                    }

                    if (zeroEven > bytes.Length / 4 || zeroOdd > bytes.Length / 4)
                    {
                        result.State = SafeFileState.Corrupt;
                        result.Message = "file is not UTF-8 text";
                        return result;
                    }
                }

                string text;
                try
                {
                    text = new UTF8Encoding(false, true).GetString(bytes);
                }
                catch (DecoderFallbackException)
                {
                    result.State = SafeFileState.Corrupt;
                    result.Message = "file is not UTF-8 text";
                    return result;
                }

                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text.Substring(1);
                }

                for (var i = 0; i < text.Length; i++)
                {
                    var ch = text[i];
                    if (ch == '\0' || (ch < ' ' && ch != '\r' && ch != '\n' && ch != '\t'))
                    {
                        result.State = SafeFileState.Corrupt;
                        result.Message = "file has broken characters";
                        return result;
                    }
                }

                result.State = SafeFileState.Ok;
                result.Text = text;
                return result;
            }
            catch (Exception exception)
            {
                result.State = SafeFileState.Unreadable;
                result.Message = "file could not be read: " + exception.Message;
                return result;
            }
        }

        /// <summary>
        /// Read a lyric or playlist file. Strict UTF-8 is used first; a file with old
        /// one-byte accents is read as Latin-1 and the caller is told. Never throws.
        /// </summary>
        public static SafeFileReadResult ReadTextWithLatin1Fallback(string path, int maxBytes = DefaultMaxBytes)
        {
            // 1.113.0: Windows Notepad and some lyric editors save lyric files as UTF-16
            // with a byte-order mark. Those are valid lyric files, not corrupt text.
            var utf16 = TryReadUtf16(path, maxBytes);
            if (utf16 != null)
            {
                return utf16;
            }

            var result = ReadText(path, maxBytes);
            if (result.State != SafeFileState.Corrupt ||
                result.Message != "file is not UTF-8 text")
            {
                return result;
            }

            try
            {
                byte[] bytes;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    if (maxBytes > 0 && stream.Length > maxBytes)
                    {
                        return result;
                    }

                    bytes = new byte[stream.Length];
                    var read = 0;
                    while (read < bytes.Length)
                    {
                        var got = stream.Read(bytes, read, bytes.Length - read);
                        if (got <= 0)
                        {
                            break;
                        }

                        read += got;
                    }

                    if (read != bytes.Length)
                    {
                        Array.Resize(ref bytes, read);
                    }
                }

                var chars = new char[bytes.Length];
                for (var i = 0; i < bytes.Length; i++)
                {
                    chars[i] = (char)bytes[i];
                }

                var text = new string(chars);
                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text.Substring(1);
                }

                for (var i = 0; i < text.Length; i++)
                {
                    var ch = text[i];
                    if (ch == '\0' || (ch < ' ' && ch != '\r' && ch != '\n' && ch != '\t'))
                    {
                        result.Message = "file has broken characters";
                        return result;
                    }
                }

                result.State = SafeFileState.Ok;
                result.Text = text;
                result.Message = "file is not UTF-8 text; read as Latin-1";
                return result;
            }
            catch (Exception exception)
            {
                result.State = SafeFileState.Unreadable;
                result.Message = "file could not be read: " + exception.Message;
                return result;
            }
        }

        private static SafeFileReadResult TryReadUtf16(string path, int maxBytes)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    return null;
                }

                byte[] bytes;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    if (maxBytes > 0 && stream.Length > maxBytes)
                    {
                        return null;
                    }

                    bytes = new byte[stream.Length];
                    var read = 0;
                    while (read < bytes.Length)
                    {
                        var got = stream.Read(bytes, read, bytes.Length - read);
                        if (got <= 0)
                        {
                            break;
                        }

                        read += got;
                    }

                    if (read != bytes.Length)
                    {
                        Array.Resize(ref bytes, read);
                    }
                }

                if (bytes.Length < 2 || bytes.Length % 2 != 0)
                {
                    return null;
                }

                var bigEndian = bytes[0] == 0xFE && bytes[1] == 0xFF;
                var littleEndian = bytes[0] == 0xFF && bytes[1] == 0xFE;
                if (!bigEndian && !littleEndian)
                {
                    return null;
                }

                string text;
                try
                {
                    text = new UnicodeEncoding(bigEndian, false, true).GetString(bytes, 2, bytes.Length - 2);
                }
                catch (DecoderFallbackException)
                {
                    return null;
                }

                var looksLikeText = false;
                for (var i = 0; i < text.Length; i++)
                {
                    var ch = text[i];
                    if (ch == '\0' || (ch < ' ' && ch != '\r' && ch != '\n' && ch != '\t'))
                    {
                        return null;
                    }

                    if (ch == '\r' || ch == '\n' || ch == '[' || ch == ']' || ch == '\t' ||
                        (ch < 128 && (char.IsLetterOrDigit(ch) || ch == ' ')))
                    {
                        looksLikeText = true;
                    }
                }

                // 1.113.0: two garbage bytes after a fake BOM must not pass as lyrics.
                if (!looksLikeText)
                {
                    return null;
                }

                var result = new SafeFileReadResult();
                result.State = SafeFileState.Ok;
                result.Text = text;
                result.Message = "file is UTF-16; read as Unicode";
                return result;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool IsReadOnly(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path) &&
                       (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Copy a file to name.bad-&lt;time&gt;. Returns the backup path or empty.</summary>
        public static string BackupBad(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return string.Empty;
                }

                var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var backup = path + BadTag + stamp;
                var number = 2;
                while (File.Exists(backup))
                {
                    backup = path + BadTag + stamp + "-" +
                             number.ToString(CultureInfo.InvariantCulture);
                    number++;
                }

                File.Copy(path, backup, false);
                return File.Exists(backup) ? backup : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Back up a corrupt file and remove it so the caller starts fresh. A read-only
        /// file is backed up but left in place; the caller uses defaults in memory.
        /// </summary>
        public static bool QuarantineBad(string path, out string backupPath, out string message)
        {
            backupPath = BackupBad(path);
            message = string.Empty;
            if (string.IsNullOrEmpty(backupPath))
            {
                message = "the old file could not be copied";
                return false;
            }

            if (IsReadOnly(path))
            {
                message = "the old file is kept as " + Path.GetFileName(backupPath) +
                          " but could not be removed; defaults are used in memory";
                return false;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                message = "the old file is kept as " + Path.GetFileName(backupPath);
                return true;
            }
            catch (Exception)
            {
                message = "the old file is kept as " + Path.GetFileName(backupPath) +
                          " but could not be removed; defaults are used in memory";
                return false;
            }
        }

        /// <summary>
        /// Write a text file through a temp file. A corrupt old file is backed up first;
        /// a read-only old file is left alone and reported. Never throws.
        /// </summary>
        public static bool WriteAtomic(string path, string text, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    error = "file path is empty";
                    return false;
                }

                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                if (File.Exists(path))
                {
                    if (IsReadOnly(path))
                    {
                        error = "file is read-only";
                        return false;
                    }

                    var old = ReadText(path);
                    if (old.State == SafeFileState.Busy || old.State == SafeFileState.Unreadable)
                    {
                        error = "file is busy or locked: " + old.Message;
                        return false;
                    }

                    if (old.State == SafeFileState.Corrupt || old.State == SafeFileState.Empty)
                    {
                        var backup = BackupBad(path);
                        if (string.IsNullOrEmpty(backup))
                        {
                            error = "the corrupt file could not be backed up";
                            return false;
                        }
                    }
                }

                // 1.119.0: write the temp file, flush it to disk, then swap it in. The old
                // file is never deleted before the new one is ready, so a game quit or power
                // cut mid-save leaves either the complete old file or the complete new file.
                var temp = path + ".tmp";
                var bytes = new UTF8Encoding(false).GetBytes(text ?? string.Empty);
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (!File.Exists(path))
                {
                    File.Move(temp, path);
                    return true;
                }

                try
                {
                    ReplaceWholeFile(temp, path);
                }
                catch (Exception)
                {
                    // Some file systems do not support replacing the file. Copy over the old
                    // file instead of deleting it first, so a full file is always there.
                    File.Copy(temp, path, true);
                    try
                    {
                        File.Delete(temp);
                    }
                    catch (Exception)
                    {
                        // A leftover temp file is overwritten by the next save.
                    }
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                try
                {
                    var temp = path + ".tmp";
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception)
                {
                    // The write error is the one the caller reports.
                }

                return false;
            }
        }

        /// <summary>
        /// 1.161.16: read all bytes with read/write/delete sharing and retry, so a companion
        /// read does not fail or block a game save that replaces the same file.
        /// </summary>
        public static byte[] ReadBytesShared(string path, int maxBytes, out string error)
        {
            error = null;
            for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (maxBytes > 0 && stream.Length > maxBytes)
                        {
                            error = "file is too large";
                            return null;
                        }

                        var length = (int)stream.Length;
                        var bytes = new byte[length];
                        var read = 0;
                        while (read < length)
                        {
                            var got = stream.Read(bytes, read, length - read);
                            if (got <= 0)
                            {
                                break;
                            }

                            read += got;
                        }

                        if (read != length)
                        {
                            Array.Resize(ref bytes, read);
                        }

                        return bytes;
                    }
                }
                catch (FileNotFoundException exception)
                {
                    error = "file not found: " + exception.Message;
                    return null;
                }
                catch (DirectoryNotFoundException exception)
                {
                    error = "file not found: " + exception.Message;
                    return null;
                }
                catch (Exception exception)
                {
                    if (!(exception is IOException) && !(exception is UnauthorizedAccessException))
                    {
                        error = exception.Message;
                        return null;
                    }

                    if (attempt == SharedWriteAttempts - 1)
                    {
                        error = exception.Message;
                        return null;
                    }

                    Thread.Sleep(1 + attempt * 2);
                }
            }

            error = "the file is busy";
            return null;
        }

        /// <summary>
        /// 1.161.16: copy a file while the game may be saving it. The source is opened with
        /// read/write/delete sharing and the copy is retried when another writer swaps the
        /// file at that moment. Used for backup copies before clear and import.
        /// </summary>
        public static bool CopyShared(string source, string destination, out string error)
        {
            error = null;
            for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
            {
                var partial = false;
                try
                {
                    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read,
                               FileShare.ReadWrite | FileShare.Delete))
                    using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        partial = true;
                        input.CopyTo(output);
                        output.Flush(true);
                    }

                    return true;
                }
                catch (Exception exception)
                {
                    if (!(exception is IOException) && !(exception is UnauthorizedAccessException))
                    {
                        error = exception.Message;
                        return false;
                    }

                    if (partial)
                    {
                        try
                        {
                            File.Delete(destination);
                        }
                        catch (Exception)
                        {
                        }
                    }

                    if (attempt == SharedWriteAttempts - 1)
                    {
                        error = exception.Message;
                        return false;
                    }

                    Thread.Sleep(1 + attempt * 2);
                }
            }

            error = "the file is busy";
            return false;
        }

        /// <summary>
        /// 1.156.19: the same atomic save with a unique temp name. Two writers on one path
        /// never share a temp file, so the last complete write wins and no reader sees a half file.
        /// </summary>
        public static bool WriteAtomicShared(string path, string text, out string error)
        {
            return WriteAtomicSharedBytes(path, new UTF8Encoding(false).GetBytes(text ?? string.Empty), out error);
        }

        /// <summary>
        /// 1.161.16: the same shared atomic save for bytes, so files that keep a BOM or
        /// other exact bytes (data backup, clear and restore) never expose a half file.
        /// </summary>
        public static bool WriteAtomicSharedBytes(string path, byte[] bytes, out string error)
        {
            error = null;
            var temp = string.Empty;
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    error = "file path is empty";
                    return false;
                }

                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                if (File.Exists(path))
                {
                    if (IsReadOnly(path))
                    {
                        error = "file is read-only";
                        return false;
                    }

                    // Another writer's replace can hold the file for a moment. Retry the
                    // check instead of dropping this save on a transient busy result.
                    SafeFileReadResult old = null;
                    for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
                    {
                        old = ReadText(path);
                        if (old.State != SafeFileState.Busy && old.State != SafeFileState.Unreadable)
                        {
                            break;
                        }

                        if (attempt == SharedWriteAttempts - 1)
                        {
                            error = "file is busy or locked: " + old.Message;
                            return false;
                        }

                        Thread.Sleep(1 + attempt * 2);
                    }

                    if (old != null && (old.State == SafeFileState.Corrupt || old.State == SafeFileState.Empty))
                    {
                        var backup = BackupBad(path);
                        if (string.IsNullOrEmpty(backup))
                        {
                            error = "the corrupt file could not be backed up";
                            return false;
                        }
                    }
                }

                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                if (bytes == null)
                {
                    bytes = new byte[0];
                }

                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (!File.Exists(path))
                {
                    for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
                    {
                        try
                        {
                            File.Move(temp, path);
                            return true;
                        }
                        catch (IOException)
                        {
                            if (File.Exists(path))
                            {
                                // Another writer made the file after the check; replace it below.
                                break;
                            }

                            if (attempt == SharedWriteAttempts - 1)
                            {
                                throw;
                            }

                            Thread.Sleep(1 + attempt * 2);
                        }
                    }
                }

                // Two writers can reach the replace at the same moment. Windows then throws a
                // sharing violation instead of replacing; retry a few times so both saves
                // complete whole and the last one wins. Copy is used only where atomic
                // replace is not supported at all.
                var replaced = false;
                var copyFallback = false;
                for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
                {
                    try
                    {
                        ReplaceWholeFile(temp, path);
                        replaced = true;
                        break;
                    }
                    catch (PlatformNotSupportedException)
                    {
                        copyFallback = true;
                        break;
                    }
                    catch (NotSupportedException)
                    {
                        copyFallback = true;
                        break;
                    }
                    catch (Exception exception)
                    {
                        if (!(exception is IOException) && !(exception is UnauthorizedAccessException))
                        {
                            throw;
                        }

                        if (attempt == SharedWriteAttempts - 1)
                        {
                            throw;
                        }

                        Thread.Sleep(1 + attempt * 2);
                    }
                }

                if (!replaced && copyFallback)
                {
                    File.Copy(temp, path, true);
                    for (var attempt = 0; attempt < SharedWriteAttempts; attempt++)
                    {
                        try
                        {
                            File.Delete(temp);
                            break;
                        }
                        catch (Exception)
                        {
                            if (attempt == SharedWriteAttempts - 1)
                            {
                                // A leftover temp file is harmless and can be removed later.
                            }
                            else
                            {
                                Thread.Sleep(1 + attempt * 2);
                            }
                        }
                    }
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                try
                {
                    if (!string.IsNullOrEmpty(temp) && File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception)
                {
                    // The write error is the one the caller reports.
                }

                return false;
            }
        }
    }
}
