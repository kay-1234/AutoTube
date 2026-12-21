using System.Text.Json.Serialization;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
record TrialCommand(int Version,string Action,string? Hypothesis=null,int Days=0);
record Trial(string Hypothesis,int Before,int After,int Days,int Revision,string State,
    DateTimeOffset Recorded,DateTimeOffset? Started=null,DateTimeOffset? Until=null);

partial class Ledger {
    public int CaptionWidth {get;set;}=12;
    public List<Trial> Trials {get;set;}=[];
    public object Report()=>new {width=CaptionWidth,version=Trials.Count,current=Trials.LastOrDefault(),history=Trials.TakeLast(12)};
}

static class Experiments {
    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/analytics/experiments";
        app.MapGet(path,async ()=>Results.Ok((await store.Read<Ledger>("budget:"+Scope.Id)).Report()));
        app.MapPost(path,async (TrialCommand input)=>{
            var now=(await store.Read<Operations>(Operations.Key)).Now(store);
            return await store.Update<Ledger>("budget:"+Scope.Id,l=>{
                if(input.Version!=l.Trials.Count) return Results.Conflict();
                var t=l.Trials.LastOrDefault();
                if(input.Action=="preview") {
                    if(input.Hypothesis?.Trim().Length is not (>=1 and <=160) || input.Days is <1 or >90)
                        return Results.UnprocessableEntity();
                    if(t?.State is "approve" or "defer") return Results.Conflict();
                    l.Trials.Add(new(input.Hypothesis.Trim(),l.CaptionWidth,l.CaptionWidth==12?6:12,
                        input.Days,Scope.Revision,"preview",now));
                } else {
                    if(t==null || input.Hypothesis!=null || input.Days!=0) return Results.Conflict();
                    switch(input.Action) {
                        case "hold" when t.State=="preview": break;
                        case "approve" when t.State is "preview" or "hold" && t.Revision==Scope.Revision:
                            l.CaptionWidth=t.After;
                            t=t with {Started=now,Until=now.AddDays(t.Days)};
                            break;
                        case "defer" when t.State=="approve": break;
                        case "adopt" when t.State is "approve" or "defer" && now>=t.Until: break;
                        case "rollback" when t.State is "approve" or "adopt" or "defer":
                            l.CaptionWidth=t.Before;
                            break;
                        default: return Results.Conflict();
                    }
                    l.Trials.Add(t with {State=input.Action,Recorded=now});
                }
                return Results.Ok(l.Report());
            });
        });
    }
}
