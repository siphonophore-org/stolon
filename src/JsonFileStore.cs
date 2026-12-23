using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Siphonophore.Stolon;

/// <summary>
/// A small, thread safe JSON file store for one value of type <typeparamref name="T"/>, for the runtime state a plugin keeps beside its configuration.
/// Usage counters, lockouts, and cursors are examples.
/// </summary>
/// <remarks>
/// A read of a missing or corrupt file returns a fresh value, and <see cref="TryLoad"/> tells the two apart. A file that could not be read is moved aside before anything is written over it, and the newest three such copies are kept.
/// A write goes to a temp file that is then swapped in, so a crash mid-write cannot leave a truncated file.
/// All access is serialized on a lock per instance, so two instances on the same file do not exclude each other.
/// </remarks>
/// <typeparam name="T">The stored type. It must round-trip through JSON and have a public parameterless constructor.</typeparam>
public sealed class JsonFileStore<T>
    where T : class, new()
{
    private const int BackupsKept = 3;

    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    private readonly string _path;
    private readonly ILogger? _logger;
    private readonly object _lock = new();
    private readonly bool _ownerOnly;
    private readonly Func<string, string>? _seal;
    private readonly Func<string, string>? _open;
    private bool _unreadable;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonFileStore{T}"/> class.
    /// </summary>
    /// <param name="path">The absolute path of the backing JSON file. Its directory is created on the first save.</param>
    /// <param name="logger">An optional logger. When given, an unreadable file is logged as a warning before a fresh value is returned.</param>
    public JsonFileStore(string path, ILogger? logger = null)
        : this(path, logger, ownerOnly: false, seal: null, open: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonFileStore{T}"/> class that writes an owner only file and turns the JSON text on its way to and from the disk.
    /// </summary>
    /// <param name="path">The absolute path of the backing JSON file.</param>
    /// <param name="logger">An optional logger for an unreadable file.</param>
    /// <param name="ownerOnly">Whether the file is private to its owner.</param>
    /// <param name="seal">Turns the JSON text into what is written, or <c>null</c> to write it as it is.</param>
    /// <param name="open">Turns what was read back into JSON text, or <c>null</c> to read it as it is.</param>
    internal JsonFileStore(string path, ILogger? logger, bool ownerOnly, Func<string, string>? seal, Func<string, string>? open)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
        _logger = logger;
        _ownerOnly = ownerOnly;
        _seal = seal;
        _open = open;
    }

    /// <summary>
    /// Loads the stored value, or a new <typeparamref name="T"/> when the file is absent, empty, or unreadable.
    /// It does not throw for a missing or corrupt file.
    /// </summary>
    /// <returns>The deserialized value, or a fresh instance.</returns>
    public T Load()
    {
        TryLoad(out var value);
        return value;
    }

    /// <summary>
    /// Loads the stored value and reports whether it is the real one, so a caller can tell a first run from a file it could not read.
    /// </summary>
    /// <param name="value">The deserialized value, or a fresh instance when there is none to read.</param>
    /// <returns><c>true</c> when the file was read or holds nothing yet, or <c>false</c> when it holds something that could not be read.</returns>
    public bool TryLoad(out T value)
    {
        lock (_lock)
        {
            return Read(out value) is null;
        }
    }

    /// <summary>
    /// Persists <paramref name="value"/> by swapping in a temp file, creating the parent directory if needed.
    /// </summary>
    /// <remarks>
    /// When the last read of the file failed, the file is first moved aside as <c>[name].unreadable-[UTC time]</c>, and nothing is written when that move fails.
    /// An I/O failure is not caught. The temp file is removed and the exception propagates.
    /// </remarks>
    /// <param name="value">The value to store.</param>
    public void Save(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        lock (_lock)
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = _seal is null
                ? JsonSerializer.SerializeToUtf8Bytes(value, _options)
                : Encoding.UTF8.GetBytes(_seal(JsonSerializer.Serialize(value, _options)));
            if (_unreadable)
            {
                SetAside();
            }

            AtomicFile.WriteAllBytes(_path, json, ownerOnly: _ownerOnly, logger: _logger);
        }
    }

    /// <summary>
    /// Loads the value, applies <paramref name="mutate"/>, and saves the result under one lock, so a read, change, and write cannot interleave with another caller on this instance.
    /// </summary>
    /// <remarks>
    /// A file whose content is damaged is moved aside and the change is applied to a fresh value.
    /// A file that cannot be opened keeps its content, and the call throws without applying the change.
    /// </remarks>
    /// <param name="mutate">The mutation to apply to the loaded value.</param>
    /// <returns>The mutated value that was saved.</returns>
    /// <exception cref="IOException">The file could not be opened, or could not be moved aside or written.</exception>
    public T Update(Action<T> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        lock (_lock)
        {
            ThrowIfNotOpened(Read(out var value));
            mutate(value);
            Save(value);
            return value;
        }
    }

    /// <summary>
    /// Loads the value, applies <paramref name="mutate"/>, and saves only when it returns <c>true</c>, all under one lock.
    /// Use it when most calls change nothing, such as checking a counter before bumping it.
    /// </summary>
    /// <remarks>A file that cannot be read is treated as in <see cref="Update"/>, but only once there is a change to save.</remarks>
    /// <param name="mutate">The mutation. It returns <c>true</c> to persist the change.</param>
    /// <returns>Whether the value was saved.</returns>
    /// <exception cref="IOException">There was a change to save, and the file could not be opened, moved aside, or written.</exception>
    public bool UpdateIf(Func<T, bool> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        lock (_lock)
        {
            var failure = Read(out var value);
            if (!mutate(value))
            {
                return false;
            }

            ThrowIfNotOpened(failure);
            Save(value);
            return true;
        }
    }

    private Exception? Read(out T value)
    {
        var failure = ReadFile(out value);
        _unreadable = failure is not null;
        if (failure is not null)
        {
            _logger?.LogWarning(failure, "Could not read {Path}, so it counts as empty until it can be read", _path);
        }

        return failure;
    }

    private Exception? ReadFile(out T value)
    {
        value = new T();
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var stored = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(stored))
            {
                return null;
            }

            var json = _open is null ? stored : _open(stored);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new JsonException("The file could not be decrypted.");
            }

            value = JsonSerializer.Deserialize<T>(json) ?? value;
            return null;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return ex;
        }
    }

    // Damaged content stays damaged, but a file that would not open may hold good data on the next try.
    private void ThrowIfNotOpened(Exception? failure)
    {
        if (failure is IOException or UnauthorizedAccessException)
        {
            throw new IOException("Could not read " + _path + ", so it was left as it is.", failure);
        }
    }

    private void SetAside()
    {
        if (File.Exists(_path))
        {
            var backup = _path + ".unreadable-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture);
            try
            {
                File.Move(_path, backup);
            }
            catch (Exception ex) when (ex is not IOException)
            {
                throw new IOException("Could not move " + _path + " aside, so it was left as it is.", ex);
            }

            _logger?.LogWarning("Moved the unreadable file {Path} aside to {Backup}", _path, backup);
            PruneBackups();
        }

        _unreadable = false;
    }

    private void PruneBackups()
    {
        try
        {
            var old = Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(_path))!, Path.GetFileName(_path) + ".unreadable-*")
                .OrderDescending(StringComparer.Ordinal)
                .Skip(BackupsKept);
            foreach (var file in old)
            {
                File.Delete(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger?.LogDebug(ex, "Could not remove old backups of {Path}", _path);
        }
    }
}
