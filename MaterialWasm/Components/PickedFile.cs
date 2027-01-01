namespace MaterialWasm;

/// <summary>One file that the user chose, with its name, size in bytes and type.</summary>
public sealed class PickedFile
{
    public string Name { get; }

    public long Size { get; }

    public string Type { get; }

    public PickedFile(string name, long size, string type)
    {
        Name = name;
        Size = size;
        Type = type;
    }

    /// <summary>Reads one line of the file list: name, size and type, told apart by a tab.</summary>
    internal static PickedFile Parse(string line)
    {
        var parts = line.Split('\t');
        long size = 0;
        if (parts.Length > 1) long.TryParse(parts[1], out size);

        return new PickedFile(
            parts.Length > 0 ? parts[0] : string.Empty,
            size,
            parts.Length > 2 ? parts[2] : string.Empty);
    }
}
