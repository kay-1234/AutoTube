record Proposal(string Term);
record Choice(string Action,string Reason);
record Decision(Choice Choice,DateTimeOffset At);
record Topic(string Id,string Source,string Term,string Reference,DateTimeOffset At,
             string Genre,long? Views=null,Growth? Growth=null,string[]? Routes=null,Choice? Last=null);
class Board {
    public SelectionReport? Selection {get;set;}
    public List<Topic> Manual {get;set;}=[];
    public Dictionary<string,List<Decision>> Decisions {get;set;}=[];
}

static class Topics {
    public static string Key(Channel c)=>$"topics:{c.Id}:{c.Revision}";
    static bool Allowed(Channel c,string term)=>!string.IsNullOrWhiteSpace(term) && term.Length<=120 &&
        !c.Exclude.Any(word=>term.Contains(word,StringComparison.OrdinalIgnoreCase));

    public static async Task<Topic[]> Candidates(Channel c,FixtureStore store,Board board) =>
        (await Load(c,store,board)).Items;

    public static async Task<(Topic[] Items,bool Excluded)> Load(Channel c,FixtureStore store,Board board,string windowKey="youtube") {
        var topics=new List<Topic>(board.Manual);
        var window=await store.Read<SearchWindow>(windowKey);
        if (window.Subscribers.TryGetValue($"{c.Id}:{c.Revision}",out var keys)) {
            foreach (var key in keys) {
                var search=window.Cache[key];
                foreach (var hit in search.Items) {
                    var v=hit.Video;
                    var growth=(await store.Read<History>("views:"+v.Id)).Read(store.Now).LastOrDefault();
                    if (growth?.Status=="private") continue;
                    // Simulated days use the fixed catalog, never a later copy of a live view delta.
                    if(windowKey!="youtube") growth=null;
                    topics.Add(new("yt-"+v.Id,"youtube",v.Title,v.Id,search.ObservedAt,c.Genre,
                        growth==null ? v.Views : growth.Observation.ViewCount,growth,hit.Routes));
                }
            }
        }
        var feed=await store.Read<Feed>("rss:JP");
        foreach (var item in feed.Items.Where(t=>c.Keywords.Any(k=>t.Term.Contains(k,StringComparison.OrdinalIgnoreCase)))) {
            var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(item.Term)));
            topics.Add(new("rss-"+hash,"rss",item.Term,item.Link,item.ObservedAt,c.Genre));
        }
        topics.AddRange((await store.Read<Ledger>("budget:"+c.Id)).XTopics.Where(t=>t.Id.StartsWith($"x-{c.Revision}-")));
        var cutoff=store.Now.AddHours(-24);
        var current=topics.Where(t=>t.Genre==c.Genre && t.At>cutoff).ToArray();
        var excluded=current.Any(t=>t.Source=="youtube" && c.Exclude.Any(
            word=>t.Term.Contains(word,StringComparison.OrdinalIgnoreCase)) &&
            board.Decisions.GetValueOrDefault(t.Id)?.LastOrDefault()?.Choice.Action!="reject");
        var items=current.Where(t=>Allowed(c,t.Term))
            .OrderByDescending(t=>t.At).DistinctBy(t=>t.Id)
            .Select(t=>t with {Last=board.Decisions.GetValueOrDefault(t.Id)?.LastOrDefault()?.Choice})
            .Where(t=>t.Last?.Action!="reject").ToArray();
        return (items,excluded);
    }

    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/channels/{id}/topics";
        const string decisions=path+"/{topic}/decisions";
        app.MapGet(path,async (string id)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            var board=await store.Read<Board>(Key(c));
            var (items,excluded)=await Load(c,store,board);
            var selection=board.Selection;
            if(selection!=null) {
                var live=await TopicSelection.Evaluate(c,items,store,excluded);
                if(!selection.Matches(live)) selection=null;
            }
            return Results.Ok(new {items,skip=items.Length==0,revision=c.Revision,selection});
        });
        app.MapPost("/channels/{id}/selections",async (string id,int revision)=>{
            if(await store.Channel(id) is not Channel c) return Results.NotFound();
            if(c.Revision!=revision) return Results.Conflict();
            return await store.Write<Board>(Key(c),async (board,_)=>{
                var (items,excluded)=await Load(c,store,board);
                board.Selection=await TopicSelection.Evaluate(c,items,store,excluded);
                return Results.Ok(board.Selection);
            });
        });
        app.MapPost(path,async (string id,Proposal input)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            if (!Allowed(c,input.Term)) return Results.BadRequest();
            return await store.Update<Board>(Key(c),board=>{
                var term=input.Term.Trim();
                var item=board.Manual.FirstOrDefault(t=>t.Term==term && t.At>store.Now.AddHours(-24));
                if (item==null) {
                    item=new(Guid.NewGuid().ToString(),"manual",term,"手入力",store.Now,c.Genre);
                    board.Manual.Add(item);
                }
                return Results.Ok(item);
            });
        });
        app.MapGet(decisions,async (string id,string topic)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            return Results.Ok((await store.Read<Board>(Key(c))).Decisions.GetValueOrDefault(topic) ?? []);
        });
        app.MapPost(decisions,async (string id,string topic,Choice choice)=>{
            if (await store.Channel(id) is not Channel c) return Results.NotFound();
            if (choice.Action is not ("accept" or "hold" or "reject") ||
                string.IsNullOrWhiteSpace(choice.Reason) || choice.Reason.Length>300) return Results.BadRequest();
            if (!(await Candidates(c,store,await store.Read<Board>(Key(c)))).Any(t=>t.Id==topic))
                return Results.NotFound();
            return await store.Update<Board>(Key(c),board=>{
                if (!board.Decisions.TryGetValue(topic,out var log)) board.Decisions[topic]=log=[];
                if (log.LastOrDefault()?.Choice.Action=="reject") return Results.Conflict();
                if (log.LastOrDefault()?.Choice!=choice) {
                    log.Add(new(choice,store.Now));
                    board.Selection=null;
                }
                return Results.Ok(log.Last());
            });
        });
    }
}
