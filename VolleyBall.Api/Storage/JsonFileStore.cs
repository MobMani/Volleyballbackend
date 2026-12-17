using System.Text.Json;

namespace VolleyBall.Api.Storage;

/// <summary>
/// One JSON file, kept in memory. This is what replaces a database table.
///
/// Reading: the file is read once, when the store is created. After that, <see cref="Value"/>
/// is served from memory.
///
/// Writing is done by <see cref="DataStore.ChangeAsync{TResult}"/>, which holds one lock for all
/// the files: it edits a copy (<see cref="Clone"/>) and then calls <see cref="Save"/>. Save writes
/// the copy to a temporary file and then swaps it in place of the real one, so a crash half-way
/// leaves the old file whole. The previous version is kept next to it as "name.json.bak".
///
/// Readers never see a half-made change: they keep the old copy until the new one is saved.
/// So treat what <see cref="Value"/> returns as read-only.
/// </summary>
public sealed class JsonFileStore<T> : IJsonFileStore where T : class
{
    private readonly JsonSerializerOptions _json;
    private readonly Func<T> _createEmpty;
    private T _value;

    public JsonFileStore(string area, string path, Func<T> createEmpty, JsonSerializerOptions json)
    {
        Area = area;
        FilePath = path;
        _json = json;
        _createEmpty = createEmpty;
        if (File.Exists(path))
        {
            _value = Read();
        }
        else
        {
            // A missing file starts empty, and is created so it can be edited.
            _value = createEmpty();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Save(_value);
        }
    }

    /// <summary>The name clients use for this data, e.g. "teams".</summary>
    public string Area { get; }

    public string FilePath { get; }

    /// <summary>The data as last saved. Do not change it.</summary>
    public T Value => Volatile.Read(ref _value);

    object IJsonFileStore.Value => Value;

    /// <summary>A deep copy that may be changed freely.</summary>
    public T Clone() =>
        JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(Value, _json), _json)!;

    object IJsonFileStore.Clone() => Clone();

    /// <summary>
    /// Writes <paramref name="value"/> to the file and makes it the current value. Returns false,
    /// writing nothing, when it is the same as what is saved. Only call it under DataStore's lock.
    /// </summary>
    public bool Save(T value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, _json);
        if (File.Exists(FilePath) && ReferenceEquals(value, _value) is false
            && bytes.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(_value, _json)))
            return false;

        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, bytes);
        if (File.Exists(FilePath))
            File.Replace(temp, FilePath, FilePath + ".bak");
        else
            File.Move(temp, FilePath);
        Volatile.Write(ref _value, value);
        return true;
    }

    bool IJsonFileStore.Save(object value) => Save((T)value);

    /// <summary>Reads the file again. Only call it under DataStore's lock.</summary>
    public void Reload() => Volatile.Write(ref _value, File.Exists(FilePath) ? Read() : _createEmpty());

    private T Read()
    {
        using var stream = File.OpenRead(FilePath);
        return JsonSerializer.Deserialize<T>(stream, _json)
            ?? throw new InvalidDataException($"{FilePath} is empty or null.");
    }
}

/// <summary>What DataStore needs from a file store without knowing its type.</summary>
public interface IJsonFileStore
{
    string Area { get; }
    object Value { get; }
    object Clone();
    bool Save(object value);
    void Reload();
}
