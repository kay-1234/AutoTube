using Npgsql;

record ConsentInput(Guid[] Ids,string Destination,int Daily,DateTimeOffset Until,string Visibility,bool Terms);
record Consent(ConsentInput Input,Guid Grant,int Revision,Dictionary<Guid,string> Targets,DateTimeOffset Given);
partial class Operations {
    public Consent? Consent {get;set;}
    public List<Consent> Consents {get;set;}=[];
    public List<DateTimeOffset> Revoked {get;set;}=[];
    public bool DistinctProductions(Guid[] ids) {
        var seen=new HashSet<Guid>();
        return ids is {Length:>0 and <=3} && ids.All(id=>
            Slots.GetValueOrDefault(id)?.Production is Guid job && seen.Add(job));
    }
    public bool Enabled(FixtureStore store)=>Consent is {Input.Terms:true,Input.Visibility:"private"} c &&
        c.Grant==Link?.Id && c.Input.Destination==Link.Destination && c.Revision==Scope.Revision &&
        DistinctProductions(c.Input.Ids) && Valid(store,c.Revision) && c.Input.Until>Now(store);
}

static class Automation {
    public static string Stamp(LibraryItem item)=>$"{item.Id}/{item.Edition}/{item.Fingerprint}";
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        const string path="/automation";
        app.MapGet(path,async ()=>{
            var ops=await store.Read<Operations>(Operations.Key);
            return Results.Ok(new {enabled=ops.Enabled(store),ops.Consent,ops.Revoked,ops.Consents});
        });
        app.MapDelete(path,()=>store.Update<Operations>(Operations.Key,o=>{
            if(o.Consent!=null) o.Revoked.Add(o.Now(store));
            o.Consent=null;
            return Results.Ok(new {enabled=false});
        }));
        app.MapPost(path,async (ConsentInput input)=>{
            if(!input.Terms || input.Visibility!="private" || input.Daily is <1 or >3 ||
                input.Ids is not {Length:>0 and <=3} || input.Ids.Distinct().Count()!=input.Ids.Length)
                return Results.UnprocessableEntity();
            var items=new Dictionary<Guid,LibraryItem>();
            foreach(var id in input.Ids) {
                if(await Uploads.Item(id,store,db) is not {Ready:true} item) return Results.UnprocessableEntity();
                items[id]=item;
            }
            return await store.Update<Operations>(Operations.Key,o=>{
                if(!o.Valid(store,Scope.Revision) || o.Link?.Destination!=input.Destination ||
                   input.Until<=o.Now(store) || input.Until>o.Now(store).AddDays(7) ||
                   items.Any(x=>o.Slots[x.Key].Production!=x.Value.Id)) return Results.Conflict();
                if(!o.DistinctProductions(input.Ids)) return Results.UnprocessableEntity();
                o.Consent=new(input,o.Link!.Id,Scope.Revision,items.ToDictionary(x=>x.Key,x=>Stamp(x.Value)),o.Now(store));
                o.Consents.Add(o.Consent);
                return Results.Ok(o.Consent);
            });
        });
        app.MapPost(path+"/runs",async ()=>{
            var prior=await store.Read<Operations>(Operations.Key);
            var c=(await store.Channel(Scope.Id))!;
            var ledger=await store.Read<Ledger>("budget:"+Scope.Id);
            var held=!ledger.CanSend(c,store.Now) || (await store.Read<Operations>("operations:space-demo")).Stopped;
            var items=new Dictionary<Guid,LibraryItem>();
            if(!held && prior.Enabled(store) && prior.Consent!=null)
                foreach(var id in prior.Consent.Input.Ids)
                    if(await Uploads.Item(id,store,db) is {Ready:true} item) items[id]=item;
            return await store.Update<Operations>(Operations.Key,o=>{
                var scheduled=0;
                if(held || !o.Enabled(store) || o.Consent==null || items.Count!=o.Consent.Input.Ids.Length ||
                    items.Any(x=>o.Consent.Targets.GetValueOrDefault(x.Key)!=Stamp(x.Value))) return Results.Ok(new {state="manual",scheduled});
                foreach(var (id,item) in items) {
                    var s=o.Slots[id];
                    // Timer-managed jobs require an independent manual review.
                    if(s.DailyJob!=null) continue;
                    if(o.Consent.Targets.GetValueOrDefault(id)!=Stamp(item) || o.Paused(s) || s.Production!=item.Id ||
                       s.State!="planned" || s.Revision!=c.Revision || s.At<=o.Now(store) || s.At>o.Consent.Input.Until ||
                       o.Day(s.Date).Count(x=>x.Session!=null)>=o.Consent.Input.Daily ||
                       o.History.GetValueOrDefault(item.Id)?.LastOrDefault()?.Data.Action is "return" or "edit") continue;
                    // Scope is deliberately restricted to validated, self-drawn fixture assets.
                    var data=new DecisionInput(item.Edition,item.Title,"自作テスト用図形",o.Link!.Destination,
                        s.At,"private",false,true,"approve","模擬運転への明示同意",o.Link.Id);
                    s.Bound=new(data,item.Fingerprint,o.Link.Id,o.Now(store),"fixture-policy");
                    if(!o.History.ContainsKey(item.Id)) o.History[item.Id]=[];
                    o.History[item.Id].Add(s.Bound);
                    s.Session=Guid.NewGuid();
                    s.Starts=1;
                    s.RemoteId=s.Video="fixture-"+s.Session;
                    s.Processed=true;
                    s.ScheduleCalls=1;
                    o.Receiver[id]=new("scheduled",s.At);
                    o.Observe(s,o.Now(store));
                    scheduled++;
                }
                return Results.Ok(new {state=scheduled>0?"scheduled":"manual",scheduled});
            });
        });
    }
}
