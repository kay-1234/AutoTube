using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

record DecisionInput(int Edition,string Title,string Description,string Destination,DateTimeOffset At,
    string Visibility,bool? Kids,bool? Disclosed,string Action,string Reason,Guid? ExpectedGrant=null);
record Approval(DecisionInput Data,string Fingerprint,Guid? Grant,DateTimeOffset Recorded,string Actor);
record LibraryItem(Guid Id,int Edition,string Title,bool Ready,string Fingerprint,string State) {
    public int Revision {get;init;}
    public bool Repairable {get;init;}
}
partial class Operations {
    public Dictionary<Guid,List<Approval>> History {get;set;}=[];
    public Approval? Current(LibraryItem item,FixtureStore store) {
        var last=History.GetValueOrDefault(item.Id)?.LastOrDefault();
        return item.Ready && last?.Data.Action=="approve" && last.Fingerprint==item.Fingerprint &&
            last.Data.Edition==item.Edition && last.Grant==Link?.Id && Valid(store,Scope.Revision) &&
            last.Data.Destination==Link?.Destination && last.Data.At>Now(store) ? last:null;
    }
}

static class Library {
    public static async Task<LibraryItem?> Find(NpgsqlDataSource db,Guid id) {
        await using var cmd=db.Sql("""
            SELECT state,coalesce(recipe->'plan'->'story'->>'title','図形サンプル'),evidence::text,quality_revision,revision,stage,recipe IS NOT NULL
            FROM productions WHERE id=$1 AND channel=$2
            """,id,Scope.Id);
        await using var row=await cmd.ExecuteReaderAsync();
        if (!await row.ReadAsync()) return null;
        var edition=await Productions.Current(db,id);
        var files=Fixture.Store.List(edition);
        var evidence=row.IsDBNull(2)?null:JsonSerializer.Deserialize<Evidence>(row.GetString(2),JsonSerializerOptions.Web);
        var ready=row.GetString(0)=="complete" && evidence is {SourceVerified:true,RightsKnown:true,Disclosed:true}
            && files.All(f=>!f.Missing);
        var repairable=false;
        var fingerprint=new List<string>{row.GetInt32(3).ToString()};
        foreach(var name in new[]{"video.mp4","video.srt","quality.json","story.json"}) {
            var file=files.FirstOrDefault(f=>f.Name==name);
            if (file==null || file.Missing) {ready=false; continue;}
            using var stream=File.OpenRead(Fixture.Store.Resolve(edition,name));
            var hash=Convert.ToHexString(await SHA256.HashDataAsync(stream));
            if (hash!=file.Hash) ready=false;
            fingerprint.Add(hash);
        }
        if (ready) {
            var media=JsonSerializer.Deserialize<Media>(File.ReadAllText(Fixture.Store.Resolve(edition,"quality.json")),JsonSerializerOptions.Web);
            repairable=media is {Audio:false} && row.GetInt32(5)==3 && row.GetBoolean(6)
                && row.GetInt32(4)==Scope.Revision;
            ready=media is {Audio:true,Black:false,VolumeOk:true,DurationOk:true};
        }
        return new(id,edition.Version,row.GetString(1),ready,string.Join("-",fingerprint),row.GetString(0)) {
            Revision=row.GetInt32(4), Repairable=repairable
        };
    }

    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapGet("/library",async (string? q,int? offset)=>{
            var ops=await store.Read<Operations>(Operations.Key);
            var result=new List<object>();
            var matching=ops.History.Where(x=>x.Value.LastOrDefault()?.Data.Title
                .Contains(q??"",StringComparison.OrdinalIgnoreCase)==true).Select(x=>x.Key).ToArray();
            await using var cmd=db.Sql("""
                SELECT id FROM productions WHERE channel=$4 AND (id=ANY($3) OR
                  strpos(lower(id::text||coalesce(recipe->'plan'->'story'->>'title','図形サンプル')),lower($1))>0)
                ORDER BY (recipe IS NOT NULL) DESC,id LIMIT 50 OFFSET $2
                """,q??"",Math.Max(0,offset??0),matching,Scope.Id);
            await using var rows=await cmd.ExecuteReaderAsync();
            while(await rows.ReadAsync()) {
                var item=await Find(db,rows.GetGuid(0));
                if(item==null) continue;
                var last=ops.History.GetValueOrDefault(item.Id)?.LastOrDefault();
                var compatible=last!=null && last.Grant==ops.Link?.Id && last.Data.Destination==ops.Link?.Destination
                    && last.Data.Edition==item.Edition && last.Fingerprint==item.Fingerprint && ops.Valid(store,Scope.Revision);
                result.Add(new {item.Id,item.Revision,item.Repairable,title=last?.Data.Title??item.Title,item.Edition,item.State,item.Ready,compatible,
                    approved=ops.Current(item,store)!=null,last});
            }
            return Results.Ok(result);
        });
        const string path="/productions/{id:guid}/reviews";
        app.MapGet(path,async (Guid id)=>Results.Ok((await store.Read<Operations>(Operations.Key)).History.GetValueOrDefault(id)??[]));
        app.MapPost(path,async (Guid id,DecisionInput data)=>{
            var item=await Find(db,id);
            if(item==null) return Results.NotFound();
            if(data.Edition!=item.Edition || (await store.Channel(Scope.Id))?.Revision!=Scope.Revision) return Results.Conflict();
            if(data.Action is not ("approve" or "edit" or "return") || string.IsNullOrWhiteSpace(data.Reason)
                || string.IsNullOrWhiteSpace(data.Title) || string.IsNullOrWhiteSpace(data.Description))
                return Results.UnprocessableEntity();
            return await store.Update<Operations>(Operations.Key,ops=>{
                if(data.ExpectedGrant!=null && data.ExpectedGrant!=ops.Link?.Id) return Results.Conflict();
                if(data.Action=="approve") {
                    if(!item.Ready || data.Visibility!="private" || data.Kids==null || data.Disclosed!=true ||
                       data.At<=ops.Now(store)) return Results.UnprocessableEntity();
                    if(!ops.Valid(store,Scope.Revision) || data.Destination!=ops.Link?.Destination ||
                        ops.Current(item,store)!=null) return Results.Conflict();
                }
                if(!ops.History.TryGetValue(id,out var history)) ops.History[id]=history=[];
                var record=new Approval(data,item.Fingerprint,ops.Link?.Id,ops.Now(store),"admin");
                history.Add(record);
                return Results.Ok(record);
            });
        });
    }
}
