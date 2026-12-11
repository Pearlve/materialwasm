using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MaterialTool;

/// <summary>
/// The record of what the tool copied, so a later update leaves your own changes
/// alone and knows which files are still untouched.
/// </summary>
internal sealed class Manifest
{
    private const string Name = "material.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>The version of the tool that made the copy.</summary>
    public string Version { get; set; } = Tool.Version;

    /// <summary>Where the copied files live, from the project folder.</summary>
    public string Folder { get; set; } = "Components/Material";

    /// <summary>One hash for each copied file, taken when it was written.</summary>
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The version the record was written with, kept so the tool can warn when a
    /// different one wrote it. It is not written back: the record names this tool.
    /// </summary>
    [JsonIgnore]
    public string? RecordedVersion { get; set; }

    public static Manifest Load(string root)
    {
        var path = Path.Combine(root, Name);
        if (!File.Exists(path)) return new Manifest();

        var loaded = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path), Options);
        var manifest = loaded ?? new Manifest();
        manifest.Files ??= new Dictionary<string, string>();
        manifest.Files = new Dictionary<string, string>(manifest.Files, StringComparer.OrdinalIgnoreCase);

        // The tool it runs now owns the sources, so the record names this one.
        // The version it was written with stays, so a stale binary can say so.
        manifest.RecordedVersion = loaded?.Version;
        manifest.Version = Tool.Version;
        return manifest;
    }

    public void Save(string root)
    {
        var path = Path.Combine(root, Name);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options) + "\n", new UTF8Encoding(false));
    }

    /// <summary>The hash of one file, so an edit shows as a different value.</summary>
    public static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text)))).ToLowerInvariant();

    /// <summary>
    /// The text with one kind of line ending. A Windows checkout has CRLF and the
    /// tool carries LF, so the two must compare as the same file.
    /// </summary>
    public static string Normalize(string text) =>
        text.IndexOf('\r') < 0 ? text : text.Replace("\r\n", "\n").Replace('\r', '\n');
}
