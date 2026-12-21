record Observation(DateTimeOffset ObservedAt,long? ViewCount,bool Hidden);
record Growth(Observation Observation,long? Delta,double? Seconds,string Status);

class History {
    public List<Observation> Samples {get;set;}=[];
    public void Prune(DateTimeOffset now)=>Samples.RemoveAll(s=>s.ObservedAt<now.AddDays(-30));
    public Growth[] Read(DateTimeOffset now) {
        Prune(now);
        Observation? previous=null;
        var rows=new List<Growth>();
        foreach (var s in Samples.OrderBy(s=>s.ObservedAt)) {
            var delta=s.ViewCount-previous?.ViewCount;
            var status=s.Hidden ? "private" : s.ViewCount==null ? "missing" :
                previous==null ? "first" : delta<0 ? "correction" : "observed";
            rows.Add(new(s,delta,delta.HasValue ? (s.ObservedAt-previous!.ObservedAt).TotalSeconds : null,status));
            if (s.Hidden) previous=null;
            else if (s.ViewCount!=null) previous=s;
        }
        return rows.ToArray();
    }
}

static class Views {
    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/videos/{id}/observations";
        app.MapGet(path,(string id)=>store.Update<History>("views:"+id,h=>Results.Ok(h.Read(store.Now))));
        app.MapPost(path,(string id,Observation sample)=>store.Update<History>("views:"+id,h=>{
            var now=store.Now;
            if (sample.ViewCount<0 || sample.ObservedAt>now || sample.Hidden && sample.ViewCount!=null)
                return Results.BadRequest(new {code="invalidObservation",message="観測日時と再生数を確認してください"});
            h.Samples.RemoveAll(s=>s.ObservedAt==sample.ObservedAt);
            h.Samples.Add(sample);
            var row=h.Read(now).SingleOrDefault(s=>s.Observation.ObservedAt==sample.ObservedAt);
            return row==null ? Results.Ok(new {status="expired"}) : Results.Ok(row);
        }));
    }
}
