using System.Text.Json;
using System.Text.RegularExpressions;

public record Scene(int Start, int End, string Asset, string Caption, string Narration);
public record Story(string ChannelId, int Revision, string Title, string Description,
                    int Duration, bool Fixture, Scene[] Scenes, int LineWidth=12) {
    public static Story Load() => JsonSerializer.Deserialize<Story>(
        File.ReadAllText("examples/story.json"),
        new JsonSerializerOptions(JsonSerializerDefaults.Web) {RespectRequiredConstructorParameters=true})
        ?? throw new InvalidDataException();

    public IEnumerable<string> Errors(string channel="space-demo",int revision=1) {
        if (ChannelId != channel) yield return "channelId";
        if (Revision != revision) yield return "revision";
        if (!Fixture) yield return "fixture";
        if (string.IsNullOrWhiteSpace(Title)) yield return "title";
        if (string.IsNullOrWhiteSpace(Description)) yield return "description";
        if (Duration is <=0 or >30) yield return "duration";
        if (Scenes is not {Length:>0}) {
            yield return "scenes";
            yield break;
        }
        var cursor = 0;
        for (int i=0; i<Scenes.Length; i++) {
            var scene = Scenes[i];
            var key = $"scenes[{i}]";
            if (scene == null) { yield return key; continue; }
            if (scene.Start != cursor || scene.Start < 0) yield return key+".start";
            if (scene.End <= scene.Start || scene.End > Duration ||
                (i == Scenes.Length-1 && scene.End != Duration)) yield return key+".end";
            if (scene.Asset is not ("circle" or "mask" or "crescent" or "star" or "stars" or "sky")
                && (scene.Asset==null || !Regex.IsMatch(scene.Asset,@"\A(orbit|stars)-[1-6]\z")))
                yield return key+".asset";
            if (string.IsNullOrWhiteSpace(scene.Caption) || scene.Caption.Length > 24 ||
                scene.Caption.Any(c => char.IsControl(c) || c is '{' or '}' or '\\'))
                yield return key+".caption";
            if (string.IsNullOrWhiteSpace(scene.Narration)) yield return key+".narration";
            cursor = scene.End;
        }
    }
}
