using System.Security.Cryptography;

// A private filesystem bucket for exercising the object contract without R2.
public sealed class PrivateObjects(string root,TimeProvider clock,int days=30) : IAssets {
    readonly IAssets bucket=new LocalAssets(Path.Combine(root,"objects"));
    bool Expired(Edition edition) {
        var path=bucket.Resolve(edition,"manifest.json");
        return File.Exists(path) && File.GetLastWriteTimeUtc(path)<=clock.GetUtcNow().UtcDateTime.AddDays(-days);
    }
    public Task Save(Edition edition,Func<string,Task> render)=>bucket.Save(edition,render);
    public Asset[] List(Edition edition)=>Expired(edition)?[]:bucket.List(edition);
    public string Resolve(Edition edition,string name) {
        if(Expired(edition)) throw new FileNotFoundException("Retention expired");
        return bucket.Resolve(edition,name);
    }
    public static async Task Copy(IAssets from,IAssets to,Edition edition) {
        var entries=from.List(edition);
        if(entries.Length==0) throw new InvalidDataException();
        await to.Save(edition,async folder=>{
            foreach(var asset in entries) {
                await using var input=File.OpenRead(from.Resolve(edition,asset.Name));
                if(Convert.ToHexString(await SHA256.HashDataAsync(input))!=asset.Hash) throw new InvalidDataException();
                input.Position=0;
                await using var output=File.Create(Path.Combine(folder,asset.Name));
                await input.CopyToAsync(output);
            }
        });
        if(!entries.Select(a=>(a.Name,a.Hash)).SequenceEqual(to.List(edition).Select(a=>(a.Name,a.Hash))))
            throw new InvalidDataException();
    }
}
