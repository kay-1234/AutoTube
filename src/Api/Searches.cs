using System.Text.RegularExpressions;

record Query(string Region,string Term,DateTimeOffset Since,DateTimeOffset Until);
record Clip(string Id,string Title,DateTimeOffset Published,long Views,int Seconds);
record Page(Clip[] Items,int? Next);
interface IVideoSource { Page Fetch(Query query,string route,int page); }

sealed class FixedVideos : IVideoSource {
    public Page Fetch(Query query,string route,int page) {
        Clip[] clips = [
            new("moon","月",new(2026,1,20,0,0,0,TimeSpan.Zero),120000,60),
            new("orbit","月の軌道",new(2026,1,10,0,0,0,TimeSpan.Zero),180000,300),
            new("stars","星",new(2026,1,11,0,0,0,TimeSpan.Zero),500,40)
        ];
        var matches = clips.Where(c=>query.Region=="JP" && c.Title.Contains(query.Term)
            && c.Published>=query.Since && c.Published<query.Until);
        var sorted = route=="date" ? matches.OrderByDescending(c=>c.Published)
                                   : matches.OrderByDescending(c=>c.Views);
        var batch = sorted.Skip(page*25).Take(26).ToArray();
        return new(batch.Take(25).ToArray(),batch.Length>25 ? page+1 : null);
    }
}

record Hit(Clip Video,bool ShortCandidate,string[] Routes);
record SearchResult(Hit[] Items,int Calls,bool Limited,DateTimeOffset NextAt,DateTimeOffset ObservedAt);
class SearchWindow {
    public DateTimeOffset Reset {get;set;}
    public int Calls {get;set;}
    public Dictionary<string,SearchResult> Cache {get;set;} = [];
    public Dictionary<string,HashSet<string>> Subscribers {get;set;}=[];
}

static class Searches {
    public static void Map(WebApplication app,FixtureStore store,IVideoSource source) {
        var limit = Math.Clamp(app.Configuration.GetValue("SearchLimit",3),1,1000);
        var interval = TimeSpan.FromMinutes(Math.Clamp(app.Configuration.GetValue("SearchMinutes",60),1,1440));
        app.MapPost("/channels/{id}/searches",async (string id, Query query) => {
            if (query.Region==null || !Regex.IsMatch(query.Region,@"\A[A-Z]{2}\z") ||
                string.IsNullOrWhiteSpace(query.Term) || query.Term.Length>100 || query.Since>=query.Until)
                return Results.BadRequest(new {code="invalidQuery",message="地域・語句・期間を確認してください"});
            if (await store.Channel(id) is not Channel channel) return Results.NotFound();
            return await Collect(channel,query,store,source,limit,interval,"youtube");
        });
    }

    public static Task<IResult> Collect(Channel channel,Query query,FixtureStore store,IVideoSource source,
        int limit,TimeSpan interval,string keyName) {
        var id=channel.Id;
        return store.Update<SearchWindow>(keyName, window => {
            var now = store.Now;
            if (now>=window.Reset) {
                window.Reset=now+interval;
                window.Cache.Clear();
                window.Subscribers.Clear();
                window.Calls=0;
            }
            var key = System.Text.Json.JsonSerializer.Serialize(query);
            var subscriber=$"{id}:{channel.Revision}";
            if (!window.Subscribers.TryGetValue(subscriber,out var keys)) window.Subscribers[subscriber]=keys=[];
            if (window.Cache.ContainsKey(key) || window.Calls<limit) keys.Add(key);
            if (window.Cache.TryGetValue(key,out var old)) return Results.Ok(old);
            if (window.Calls>=limit)
                return Results.Json(new {code="searchLimit",message="検索枠を消費しました",nextAt=window.Reset},statusCode:429);
            var found = new List<(Clip Video,string Route)>();
            var limited=false;
            foreach (var route in new[]{"date","viewCount"}) {
                int? cursor=0;
                while (cursor.HasValue) {
                    if (window.Calls>=limit) { limited=true; break; }
                    window.Calls++;
                    var page=source.Fetch(query,route,cursor.Value);
                    found.AddRange(page.Items.Select(v=>(v,route)));
                    cursor=page.Next;
                }
            }
            var hits=found.GroupBy(x=>x.Video.Id).Select(g=>new Hit(g.First().Video,
                g.First().Video.Seconds is >0 and <=180,g.Select(x=>x.Route).Distinct().ToArray())).ToArray();
            var result=new SearchResult(hits,window.Calls,limited,window.Reset,now);
            window.Cache[key]=result;
            return Results.Ok(result);
        });
    }
}
