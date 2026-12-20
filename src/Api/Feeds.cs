using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;

record FeedInput(string Xml);
record Trend(string Term,string Link,DateTimeOffset ObservedAt);
class Feed {
    public DateTimeOffset? LastSuccess {get;set;}
    public Trend[] Items {get;set;}=[];
}

static class Feeds {
    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/feeds/{country}";
        app.MapGet(path,(string country)=>store.Update<Feed>("rss:"+country,f=>Results.Ok(f)));
        app.MapPost(path,async (string country,FeedInput input)=>{
            if (!Regex.IsMatch(country,@"\A[A-Z]{2}\z") || input.Xml==null) return Results.BadRequest();
            if (Encoding.UTF8.GetByteCount(input.Xml)>65536)
                return Results.Json(new {code="feedSize",message="64KiBを超えています"},statusCode:413);
            try {
                using var reader=XmlReader.Create(new StringReader(input.Xml),new XmlReaderSettings {
                    DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=65536
                });
                var channel=XDocument.Load(reader).Element("rss")?.Element("channel") ?? throw new XmlException();
                var now=store.Now;
                var items=channel.Elements("item").Select(item=>{
                    var term=item.Element("title")?.Value.Trim().Normalize();
                    if (string.IsNullOrWhiteSpace(term) || term.Length>120 ||
                        !Uri.TryCreate(item.Element("link")?.Value.Trim(),UriKind.Absolute,out var uri) ||
                        uri.Scheme!="https" || uri.UserInfo!="") throw new XmlException();
                    return new Trend(term,uri.AbsoluteUri,now);
                }).DistinctBy(t=>t.Term,StringComparer.OrdinalIgnoreCase).ToArray();
                return await store.Update<Feed>("rss:"+country,feed=>{
                    if (feed.LastSuccess==null || feed.LastSuccess<=now) {
                        feed.Items=items;
                        feed.LastSuccess=now;
                    }
                    return Results.Ok(feed);
                });
            } catch (XmlException) {
                return Results.BadRequest(new {code="invalidFeed",message="RSS形式が不正です"});
            }
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(512000));
    }
}
