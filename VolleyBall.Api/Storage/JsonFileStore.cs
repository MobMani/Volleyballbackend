using System.Text.Json;

namespace VolleyBall.Api.Storage;

/// <summary>
/// One JSON file, kept in memory. This is what replaces a database table.
///
/// Reading: the file is read once, when the store is created. After that, <see cref="Value"/>
/// is served from memory.
///
/// Writing: <see cref="UpdateAsync"/> takes a lock so only one change happens at a time, applies
/// the change to a copy, writes the copy to a temporary file and then swaps it in place of the
/// real one. A crash half-way through leaves the old file whole. The previous version is kept
/// next to it as "name.json.bak".
///
/// Readers never see a half-made change: they keep the old copy until the new one is saved.
/// So treat what <see cref="Value"/> returns as read-only; change data through UpdateAsync.
///
/// Works for one running copy of the API only: the lock is inside this process.
/// </summary>
public sealed class JsonFileStore<T> where T : class
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly JsonSerializerOptions _json;
    private T _value;

    public JsonFileStore(string path, Func<T> createEmpty, JsonSerializerOptions json)
    {
        FilePath = path;
        _json = json;
        if (File.Exists(path))
        {
            _value = Read(path);
        }
        else
        {
            // A missing file starts empty, and is created so it can be edited.
            _value = createEmpty();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Write(_value);
        }
    }

    public string FilePath { get; }

    /// <summary>The data as last saved. Do not change it: use UpdateAsync.</summary>
    public T Value => Volatile.Read(ref _value);

    /// <summary>
    /// Changes the data and saves it. <paramref name="change"/> gets a copy it may edit freely.
    /// If it throws, nothing is saved.
    /// </summary>
    public async Task<T> UpdateAsync(Action<T> change, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var copy = Clone(_value);
            change(copy);
            Write(copy);
            Volatile.Write(ref _value, copy);
            return copy;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Reads the file again, e.g. after it was edited by hand while the API was running.</summary>
    public async Task ReloadAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            Volatile.Write(ref _value, Read(FilePath));
        }
        finally
        {
            _lock.Release();
        }
    }

    private T Read(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, _json)
            ?? throw new InvalidDataException($"{path} is empty or null.");
    }

    private T Clone(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(value, _json), _json)!;

    private void Write(T value)
    {
        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(value, _json));
        if (File.Exists(FilePath))
            File.Replace(temp, FilePath, FilePath + ".bak");
        else
            File.Move(temp, FilePath);
    }
}
