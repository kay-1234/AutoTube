var aId=Guid.NewGuid();
var dir = Directory.CreateTempSubdirectory();
try {
foreach(var store in new IAssets[]{new LocalAssets(dir.FullName),new PrivateObjects(dir.FullName,TimeProvider.System)}) {
    var a = new Edition("space-demo",aId,1);
    foreach (var e in new[]{a,a with { Production=Guid.NewGuid() },a with {Version=2}}) {
        await store.Save(e, p => File.WriteAllTextAsync(Path.Combine(p,"story.json"),e.ToString()));
        await store.Save(e, _ => throw new Exception("overwritten"));
    }
    var asset = store.List(a).Single();
    if (asset.Missing || asset.Bytes<=0 || asset.Hash.Length!=64 ||
        File.ReadAllText(store.Resolve(a,asset.Name))!=a.ToString()) throw new Exception();
    var restore=new LocalAssets(Path.Combine(dir.FullName,Guid.NewGuid().ToString()));
    await PrivateObjects.Copy(store,restore,a);
    if(restore.List(a).Single().Hash!=asset.Hash) throw new Exception();
    File.Delete(store.Resolve(a,asset.Name));
    if (!store.List(a).Single().Missing) throw new Exception();
    foreach (var path in new[]{"../x","..","/tmp","a/b",@"..\x"}) {
        try { store.Resolve(a,path); throw new Exception(); } catch (ArgumentException) {}
    }
    File.CreateSymbolicLink(store.Resolve(a,"link"),"/tmp");
    try { store.Resolve(a,"link"); throw new Exception(); } catch (IOException) {}
}
    var expired=new PrivateObjects(dir.FullName,new Later());
    if(expired.List(new("space-demo",aId,1)).Length!=0) throw new Exception();
} finally {
    dir.Delete(true);
}
class Later:TimeProvider {public override DateTimeOffset GetUtcNow()=>DateTimeOffset.UtcNow.AddDays(31);}
