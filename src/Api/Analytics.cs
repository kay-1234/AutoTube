record ReadConsent(bool Read);
record DailyQuery(DateOnly Day,string Mode);
record Metric(Guid Slot,string Video,DateOnly Day,DateTimeOffset Retrieved,
    int? EngagedViews,decimal? AveragePercentage,int? SubscribersGained);
partial class Operations {
    public Guid? AnalyticsGrant {get;set;}
    public Dictionary<string,Metric> Metrics {get;set;}=[];
}
static class Analytics {
    public static void Map(WebApplication app,FixtureStore store) {
        app.MapGet("/analytics",async ()=>Results.Ok((await store.Read<Operations>(Operations.Key)).Metrics.Values));
        app.MapPost("/analytics/consents",(ReadConsent input)=>store.Update<Operations>(Operations.Key,o=>{
            if(input.Read && !o.Valid(store,Scope.Revision)) return Results.Conflict();
            o.AnalyticsGrant=input.Read?o.Link!.Id:null;
            return Results.Ok(input);
        }));
        app.MapPost("/analytics/sync",(DailyQuery input)=>store.Update<Operations>(Operations.Key,o=>{
            if(!o.Valid(store,Scope.Revision) || o.AnalyticsGrant!=o.Link!.Id) return Results.Conflict();
            var now=o.Now(store);
            if(input.Mode is not ("pending" or "zero" or "updated") ||
                input.Day>DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(9)).Date)) return Results.UnprocessableEntity();
            void Record(Guid id,string video,DateTimeOffset at) {
                if(DateOnly.FromDateTime(at.ToOffset(TimeSpan.FromHours(9)).Date)>input.Day) return;
                var key=$"{video}/{input.Day:yyyy-MM-dd}";
                if(input.Mode=="pending" && o.Metrics.GetValueOrDefault(key)?.EngagedViews!=null) return;
                int? factor=input.Mode switch {"pending"=>null,"zero"=>0,_=>at.UtcDateTime.Hour+1};
                o.Metrics[key]=new(id,video,input.Day,now,100*factor,3.5m*factor,factor);
            }
            foreach(var s in o.Slots.Values)
                if(s.State=="published" && s.Video!=null && s.Bound?.Data.Destination==o.Link.Destination &&
                    s.PublishAt is {} at) Record(s.Id,s.Video,at);
            if(o.Link.Destination=="demo-alt")
                foreach(var sample in o.Samples) Record(sample.Id,"sample-"+sample.Id,sample.PublishAt);
            return Results.Ok(o.Metrics.Values.Where(m=>m.Day==input.Day));
        }));
    }
}
