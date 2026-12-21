using Npgsql;

static class Comparisons {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapGet("/analytics/comparisons",async ()=>{
            var o=await store.Read<Operations>(Operations.Key);
            var ledger=await store.Read<Ledger>("budget:"+Scope.Id);
            var videos=new List<object>();
            foreach(var v in o.Samples)
                videos.Add(new {v.Id,v.Title,v.PublishAt,v.Mode,v.Seconds,v.CaptionWidth,
                    cost=ledger.Find(v.Id,0)?.Actual,observations=o.Metrics.Values.Where(m=>m.Slot==v.Id)});
            var metadata=new Dictionary<Guid,(int Width,Guid? Charge)>();
            var published=o.Slots.Values.Where(s=>s.State=="published" && s.Production.HasValue).ToArray();
            if(published.Length>0) {
                await using var cmd=db.Sql("SELECT id,caption_width,recipe->>'charge' FROM productions WHERE channel=$1 AND id=ANY($2)",
                    Scope.Id,published.Select(s=>s.Production!.Value).ToArray());
                await using var rows=await cmd.ExecuteReaderAsync();
                while(await rows.ReadAsync())
                    metadata[rows.GetGuid(0)]=(rows.GetInt32(1),Guid.TryParse(rows.GetValue(2) as string,out var edit)?edit:null);
            }
            foreach(var s in published.OrderByDescending(s=>s.PublishAt)) {
                if(s.State!="published" || s.PublishAt==null || s.Production is not Guid job || s.Bound==null) continue;
                if(!metadata.TryGetValue(job,out var production)) continue;
                var motion=ledger.Motions.GetValueOrDefault(job);
                var ids=new HashSet<Guid>{job};
                if(motion!=null) ids.Add(motion.Draft);
                if(production.Charge is Guid edit) ids.Add(edit);
                var costs=ledger.Entries.Where(e=>ids.Contains(e.Job)).ToList();
                videos.Add(new {s.Id,s.Bound.Data.Title,s.PublishAt,captionWidth=production.Width,mode=motion?.Mode??"still",seconds=motion?.Seconds??0,
                    cost=costs.Count==0 || costs.Any(e=>e.Actual==null)?(decimal?)null:costs.Sum(e=>e.Actual),
                    observations=o.Metrics.Values.Where(m=>m.Slot==s.Id)});
            }
            return Results.Ok(new {videos,sample=o.Samples.Count>0,now=o.Now(store),consented=o.Valid(store,Scope.Revision) && o.AnalyticsGrant==o.Link!.Id});
        });
    }
}
