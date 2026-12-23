using System;
using System.Buffers;
using System.Collections.Frozen;
using System.IO;
using System.Text;

namespace Siphonophore.Stolon;

/// <summary>
/// Replaces characters and patterns that are illegal in cross-platform file names.
/// The same fixed set is replaced on every OS, so a name made on Linux is still valid on Windows.
/// </summary>
public static class FileNameSanitizer
{
    // Linux and macOS count a name in bytes, up to 255. This leaves room for what a temp file or a numbered copy adds.
    private const int MaxFileNameBytes = 200;

    private const int MaxTempFileNameBytes = 250;

    // Both separators and everything Windows rejects, whatever the host OS. Control characters are caught by char.IsControl.
    private static readonly SearchValues<char> InvalidChars = SearchValues.Create("/\\:*?\"<>|\0");

    private static readonly FrozenSet<string> ReservedNames = new[]
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Makes a file name safe on every OS.
    /// </summary>
    /// <remarks>
    /// Invalid characters become the replacement, runs of it collapse to one, and leading and trailing spaces and dots are removed.
    /// A Windows reserved name such as <c>CON</c> gets an underscore added, and a name over 200 bytes of UTF-8 is cut between characters while keeping its extension.
    /// An empty, <c>null</c>, or blank result becomes <c>unnamed_</c> and a new random GUID, so that output differs on every call.
    /// The replacement itself is not checked, so an invalid replacement character is not removed.
    /// </remarks>
    /// <param name="fileName">The file name, not a path. A separator in it is replaced.</param>
    /// <param name="replacement">The character that stands in for each invalid one. An underscore by default.</param>
    /// <returns>The safe file name.</returns>
    public static string Sanitize(string? fileName, char replacement = '_')
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return $"unnamed_{Guid.NewGuid():N}";
        }

        var sb = new StringBuilder(fileName.Length);
        foreach (var c in fileName)
        {
            var kept = InvalidChars.Contains(c) || char.IsControl(c) ? replacement : c;
            if (kept != replacement || sb.Length == 0 || sb[^1] != replacement)
            {
                sb.Append(kept);
            }
        }

        var sanitized = sb.ToString().Trim(' ', '.');
        sanitized = HandleReservedNames(sanitized);
        sanitized = Shorten(sanitized, MaxFileNameBytes);

        if (string.IsNullOrWhiteSpace(sanitized))
        {
            return $"unnamed_{Guid.NewGuid():N}";
        }

        return sanitized;
    }

    /// <summary>
    /// Builds a temp file name from an item id and an original path, as "{sanitized-id}_{sanitized-file-name}".
    /// </summary>
    /// <remarks>Only the file name part of the path is used, and the result is held to 250 bytes of UTF-8. A missing path gives a random <c>unnamed_</c> name, as <see cref="Sanitize"/> does.</remarks>
    /// <param name="sourceItemId">The id of the item the file belongs to.</param>
    /// <param name="originalPath">The original path or file name, or <c>null</c> when it is unknown.</param>
    /// <returns>The temp file name.</returns>
    public static string SanitizeTempFileName(string sourceItemId, string? originalPath)
    {
        var originalName = !string.IsNullOrEmpty(originalPath)
            ? Path.GetFileName(originalPath)
            : null;

        var sanitizedName = Sanitize(originalName);
        var sanitizedId = Sanitize(sourceItemId);

        return Shorten($"{sanitizedId}_{sanitizedName}", MaxTempFileNameBytes);
    }

    private static string HandleReservedNames(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        return ReservedNames.Contains(name) ? $"{name}_{Path.GetExtension(fileName)}" : fileName;
    }

    private static string Shorten(string fileName, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(fileName) <= maxBytes)
        {
            return fileName;
        }

        var extension = Path.GetExtension(fileName);
        var room = maxBytes - Encoding.UTF8.GetByteCount(extension);

        // An extension that fills the limit is a title with a dot in it.
        return room < 1
            ? Cut(fileName, maxBytes)
            : Cut(Path.GetFileNameWithoutExtension(fileName), room) + extension;
    }

    private static string Cut(string text, int maxBytes)
    {
        var bytes = 0;
        var length = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > maxBytes)
            {
                break;
            }

            length += rune.Utf16SequenceLength;
        }

        // Windows drops a dot or a space at the end of a name.
        return text[..length].TrimEnd(' ', '.');
    }
}
