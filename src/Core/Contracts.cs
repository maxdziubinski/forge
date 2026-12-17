using System.Text.Json;

namespace Forge;

public record Tool(string Id, string Name, string Icon, string Description, string Keywords, string Module = "");
public record Launch(string? Module, string? Tool, string Mode, bool Portable)
{
    public static Launch Parse(string[] input, Tool[] tools)
    {
        var args = input.Where(a => a != "--portable").ToArray();
        var modules = tools.Select(t => t.Module).Distinct().ToArray();
        string? module = modules.Length == 1 ? modules[0] : null;
        string? id = null;
        string mode = "";
        if (args is ["--tool", var tool])
        {
            id = tool;
            module = tools.SingleOrDefault(t => t.Id == id)?.Module ?? throw new ArgumentException();
        }
        else if (args.Length > 0)
        {
            if (args[0] is "--compact" or "--tray" or "--widget" or "--overlay" or "--dashboard" && module == "Monitor")
                args = ["--monitor", ..args];
            module = modules.SingleOrDefault(m => "--" + m.ToLowerInvariant() == args[0]) ?? throw new ArgumentException();
            if (args.Length > 1)
            {
                if (module != "Monitor" || args.Length != 2 || args[1] is not ("--compact" or "--tray" or "--widget" or "--dashboard" or "--overlay"))
                    throw new ArgumentException();
                mode = args[1][2..];
            }
        }
        return new(module, id, mode, input.Contains("--portable") || File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag")));
    }
}

public static class FileOutput
{
    public static void Publish(string path, bool overwrite, Action<Stream> write)
    {
        var destination = Path.GetFullPath(path);
        if (File.Exists(destination) && (File.GetAttributes(destination) &
                (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("Choose a writable file that is not a link.");
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        var owned = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                write(stream);
                stream.Flush(true);
            }
            File.Move(temporary, destination, overwrite);
            owned = false;
        }
        finally { if (owned) File.Delete(temporary); }
    }
}

public sealed class Settings(string root)
{
    public string Root { get; } = root;

    public static Settings For(bool portable) => new(portable
        ? Path.Combine(AppContext.BaseDirectory, "Settings")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Forge"));

    private sealed record Envelope<T>(int Version, T Value);
    private string FileName(string key)
    {
        if (key.Length == 0 || !key.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) throw new ArgumentException();
        return Path.Combine(Root, key + ".json");
    }

    public T Load<T>(string key, Func<JsonElement,T>? migrateV0 = null) where T : class, new()
    {
        try
        {
            var path = FileName(key);
            if (!File.Exists(path) || new FileInfo(path).Length > 262144) return new();
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path), new JsonDocumentOptions { AllowDuplicateProperties = false });
            var e = doc.RootElement;
            return e.GetProperty("Version").GetInt32() switch
            {
                1 => e.GetProperty("Value").Deserialize<T>() ?? new(),
                0 when migrateV0 != null => migrateV0(e.GetProperty("Value")),
                _ => new()
            };
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return new(); }
    }

    public bool Save<T>(string key, T value)
    {
        var path = FileName(key);
        var tmp = path + "." + Guid.NewGuid().ToString("N");
        bool owned = false;
        try
        {
            Directory.CreateDirectory(Root);
            if ((File.GetAttributes(Root) & FileAttributes.ReparsePoint) != 0) return false;
            var replace = File.Exists(path);
            if (replace)
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                    File.Exists(path+".bak") && (File.GetAttributes(path+".bak") & FileAttributes.ReparsePoint) != 0) return false;
                if (new FileInfo(path).Length > 262144) return false;
                using var doc = JsonDocument.Parse(File.ReadAllBytes(path), new JsonDocumentOptions { AllowDuplicateProperties = false });
                if (doc.RootElement.GetProperty("Version").GetInt32() is not (0 or 1)) return false;
            }
            var data = JsonSerializer.SerializeToUtf8Bytes(new Envelope<T>(1,value));
            if (data.Length > 262144) return false;
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(data);
                stream.Flush(true);
            }
            if (replace) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
            owned = false;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
        finally { try { if (owned) File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
