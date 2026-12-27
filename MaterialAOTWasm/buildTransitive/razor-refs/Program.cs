using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

// Reads the stub list and the reference DLLs of the Razor pass, and writes
// Stubs.props for RazorPass.csproj.
// Arguments: <stubs.props> <stub-list.txt> <ref-list.txt>.
var arguments = args.SkipWhile(argument => argument != "--").Skip(1).ToList();
if (arguments.Count == 0) arguments = args.ToList();

if (arguments.Count < 3)
{
    Console.Error.WriteLine("Usage: MaterialRazorRefs <stubs.props> <stub-list.txt> <ref-list.txt>");
    return 2;
}

var stubsPath = arguments[0];
var stubListPath = arguments[1];
var refListPath = arguments[2];

// Every top-level type the reference DLLs declare.
var referenceTypes = new HashSet<string>(StringComparer.Ordinal);
if (File.Exists(refListPath))
{
    foreach (var line in File.ReadAllLines(refListPath))
    {
        var path = line.Trim();
        if (path.Length == 0 || !File.Exists(path)) continue;

        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) continue;

            var reader = pe.GetMetadataReader();
            foreach (var handle in reader.TypeDefinitions)
            {
                var type = reader.GetTypeDefinition(handle);
                if (!type.GetDeclaringType().IsNil) continue;

                var name = reader.GetString(type.Name);
                var ns = reader.GetString(type.Namespace);
                referenceTypes.Add(ns.Length == 0 ? name : ns + "." + name);
            }
        }
        catch (Exception error) when (error is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("MaterialRazorRefs: cannot read the reference DLL \"" + path + "\": " + error.Message);
            return 1;
        }
    }
}

// A stub file is left out of the pass compile when the reference DLLs declare
// every type the stub file declares. A stub file with no type stays.
var removed = new List<string>();
if (File.Exists(stubListPath))
{
    foreach (var line in File.ReadAllLines(stubListPath))
    {
        var bar = line.IndexOf('|');
        if (bar <= 0) continue;

        var file = line.Substring(0, bar);
        var types = line.Substring(bar + 1).Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (types.Length == 0) continue;

        var all = true;
        foreach (var type in types)
        {
            if (!referenceTypes.Contains(type))
            {
                all = false;
                break;
            }
        }

        if (all) removed.Add(file);
    }
}

var text = new StringBuilder();
text.AppendLine("<Project>");
text.AppendLine("<ItemGroup>");
foreach (var file in removed) text.AppendLine("<Compile Remove=\"" + file + "\" />");
text.AppendLine("</ItemGroup>");
text.AppendLine("</Project>");
File.WriteAllText(stubsPath, text.ToString());
return 0;
