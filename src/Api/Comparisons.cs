using Npgsql;

static class Comparisons {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapGet("/analytics/comparisons",async ()=>{
            var o=await store.Read<Operations>(Operations.Key);
            var ledger=await store.Read<Ledger>("budget:"+Scope.Id);
            var videos=new List<object>();
            foreach(var s in o.Slots.Values.OrderByDescending(s=>s.PublishAt)) {
                if(s.State!="published" || s.PublishAt==null || s.Production is not Guid job || s.Bound==null) continue;
                await using var cmd=db.Sql("SELECT recipe->>'charge' FROM productions WHERE id=$1 AND channel=$2",job,Scope.Id);
                var charge=await cmd.ExecuteScalarAsync();
                if(charge==null) continue;
                var motion=ledger.Motions.GetValueOrDefault(job);
                var ids=new HashSet<Guid>{job};
                if(motion!=null) ids.Add(motion.Draft);
                if(Guid.TryParse(charge as string,out var edit)) ids.Add(edit);
                var costs=ledger.Entries.Where(e=>ids.Contains(e.Job)).ToList();
                videos.Add(new {s.Id,s.Bound.Data.Title,s.PublishAt,mode=motion?.Mode??"still",seconds=motion?.Seconds??0,
                    cost=costs.Count==0 || costs.Any(e=>e.Actual==null)?(decimal?)null:costs.Sum(e=>e.Actual),
                    observations=o.Metrics.Values.Where(m=>m.Slot==s.Id)});
            }
            return Results.Ok(new {videos,now=o.Now(store),consented=o.Valid(store,Scope.Revision) && o.AnalyticsGrant==o.Link!.Id});
        });
    }
}
