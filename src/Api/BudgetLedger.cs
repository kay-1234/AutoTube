record Quote(Guid Job,int Revision,int Units,string Product,int Attempt=0);
record Settlement(decimal? Actual);
record Entry(Guid Job,int Attempt,int Revision,string Product,int Units,string Month,
    string RateVersion,decimal UnitPrice,decimal JpyPerUnit,decimal Estimate,string State,decimal? Actual);
partial class Ledger {
    public bool Paused {get;set;}
    public List<Entry> Entries {get;set;}=[];
    public Dictionary<Guid,Draft> Drafts {get;set;}=[];
    public Dictionary<Guid,Motion> Motions {get;set;}=[];
    public DateTimeOffset? XRetryAt {get;set;}
    public Dictionary<Guid,XRequest> XRequests {get;set;}=[];
    public List<Topic> XTopics {get;set;}=[];
    public bool CanSend(Channel c,DateTimeOffset now) {
        var month=now.ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
        return !Paused && Entries.Where(e=>e.Month==month).Sum(e=>e.Actual??e.Estimate)<c.Budget.MonthlyLimit;
    }
    public Entry? Find(Guid job,int attempt)=>Entries.SingleOrDefault(e=>e.Job==job && e.Attempt==attempt);

    public Entry? Reserve(Quote q,Channel channel,DateTimeOffset now) {
        var previous=Find(q.Job,q.Attempt);
        if (previous!=null)
            return previous.Units==q.Units && previous.Product==q.Product && previous.Revision==q.Revision ? previous : null;
        if (q.Attempt>0 && (Find(q.Job,q.Attempt-1) is not {State:"settled"} prior ||
            prior.Product!=q.Product || prior.Revision!=q.Revision)) return null;
        var month=now.ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
        var price=q.Product switch {"fixture"=>1m,"x-region"=>2m,"x-count"=>3m,_=>throw new ArgumentException()};
        const decimal conversion=1m; // JPY fixture prices only
        var estimate=price*conversion*q.Units;
        var used=Entries.Where(e=>e.Month==month).Sum(e=>e.Actual??e.Estimate);
        var entry=new Entry(q.Job,q.Attempt,q.Revision,q.Product,q.Units,month,"fixture-jpy-v1",
            price,conversion,estimate,used+estimate>channel.Budget.MonthlyLimit?"budget":"reserved",null);
        if (entry.State=="reserved") Entries.Add(entry);
        return entry;
    }

    public Entry? Settle(Guid job,int attempt,decimal? actual) {
        var entry=Find(job,attempt);
        if (entry==null || entry.State=="settled" && entry.Actual!=actual) return null;
        var updated=entry with {Actual=actual,State=actual==null?"unknown":"settled"};
        Entries[Entries.IndexOf(entry)]=updated;
        return updated;
    }
}

static class BudgetLedger {
    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/channels/{id}/reservations";
        app.MapGet(path,async (string id)=>Results.Ok((await store.Read<Ledger>("budget:"+id)).Entries));
        app.MapPost(path,async (string id,Quote quote)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            if (quote.Revision!=c.Revision) return Results.Conflict();
            if (quote.Job==Guid.Empty || quote.Attempt<0 || quote.Attempt>c.Budget.MaxRetries ||
                quote.Units is <1 or >1000000 || quote.Product!="fixture") return Results.BadRequest();
            return await store.Update<Ledger>("budget:"+id,ledger=>
                ledger.Reserve(quote,c,store.Now) is Entry e ? Results.Ok(e):Results.Conflict());
        });
        app.MapPut(path+"/{job:guid}",async (string id,Guid job,int? attempt,Settlement input)=>{
            if (input.Actual is <0 or >1000000000) return Results.BadRequest();
            return await store.Update<Ledger>("budget:"+id,ledger=>
                ledger.Settle(job,attempt??0,input.Actual) is Entry e ? Results.Ok(e):Results.Conflict());
        });
    }
}
