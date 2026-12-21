using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

public record Edition(string Channel, Guid Production, int Version);
public record Asset(string Name, string Hash, long Bytes, string Source, string License,
                    string[] Parents, bool Missing=false);

public interface IAssets {
    Task Save(Edition edition, Func<string,Task> render);
    Asset[] List(Edition edition);
    string Resolve(Edition edition, string name);
}

public class LocalAssets(string root) : IAssets {
    static string Child(string parent, string name) {
        if (!Regex.IsMatch(name, @"\A[a-zA-Z0-9_-]+(\.[a-z0-9]+)?\z"))
            throw new ArgumentException("Invalid storage key");
        var path = Path.Combine(parent,name);
        if (new FileInfo(path).LinkTarget != null) throw new IOException("Links forbidden");
        return path;
    }

    string Folder(Edition e) {
        if (e.Version < 1) throw new ArgumentOutOfRangeException();
        return Child(Child(Child(root,e.Channel),e.Production.ToString()),e.Version.ToString());
    }

    public string Resolve(Edition e, string name) => Child(Folder(e),name);

    public async Task Save(Edition e, Func<string,Task> render) {
        var final = Folder(e);
        if (Directory.Exists(final)) return;
        var temp = final+"-"+Guid.NewGuid();
        Directory.CreateDirectory(temp);
        try {
            await render(temp);
            var names = Directory.GetFiles(temp).Select(p => Path.GetFileName(p)).Order().ToArray();
            var assets = names.Select(name => {
                using var file = File.OpenRead(Child(temp,name));
                string[] parents = name switch {
                    "story.json" => [],
                    "video.mp4" => names.Where(n => n.EndsWith(".png") || n is "video.ass" or "mix.wav").ToArray(),
                    _ => ["story.json"]
                };
                return new Asset(name,Convert.ToHexString(SHA256.HashData(file)),file.Length,
                    name=="story.json" ? "examples/story.json" : "local fixture",
                    "テスト専用・投稿禁止",parents);
            }).ToArray();
            File.WriteAllText(Child(temp,"manifest.json"),JsonSerializer.Serialize(assets));
            Directory.Move(temp,final);
        } finally {
            if (Directory.Exists(temp)) Directory.Delete(temp,true);
        }
    }

    public Asset[] List(Edition e) {
        var manifest = Resolve(e,"manifest.json");
        if (!File.Exists(manifest)) return [];
        var assets = JsonSerializer.Deserialize<Asset[]>(File.ReadAllText(manifest))!;
        return assets.Select(a => a with {Missing=!File.Exists(Resolve(e,a.Name))}).ToArray();
    }
}

public static class Fixture {
    public static Edition Edition(Guid id) => new("space-demo",id,1);
    static string Root => Environment.GetEnvironmentVariable("MEDIA_ROOT") ?? "/media";
    public static IAssets Store => Environment.GetEnvironmentVariable("MEDIA_BACKEND")=="private"
        ? new PrivateObjects(Root,TimeProvider.System) : new LocalAssets(Root);
}
