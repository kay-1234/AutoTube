// Suggestions only. A selection never writes an editorial decision or a production.
record TopicRules(long MinViews=100000,long MinGain=10000,int MaxMinutes=120,int RepeatDays=7) {
    public bool Valid() => MinViews>0 && MinGain>0 && MaxMinutes is >=1 and <=1440 && RepeatDays is >=1 and <=30;
}

record Recommendation(string Id,string[] Reasons,string[] Sources);
record SelectionReport(int Revision,string[] Selected,Recommendation[] Rows,string? SkipReason) {
    public bool Skip => Selected.Length==0;
    public bool Matches(SelectionReport live) =>
        Revision==live.Revision && SkipReason==live.SkipReason && Selected.SequenceEqual(live.Selected) && Rows.Length==live.Rows.Length &&
        Rows.Zip(live.Rows).All(pair=>pair.First.Id==pair.Second.Id &&
            pair.First.Reasons.SequenceEqual(pair.Second.Reasons) && pair.First.Sources.SequenceEqual(pair.Second.Sources));
}

static class TopicSelection {
    public static async Task<SelectionReport> Evaluate(Channel c,Topic[] items,FixtureStore store,bool excluded) {
        var ledger=await store.Read<Ledger>("budget:"+c.Id);
        return Rank(c,items,ledger,store.Now,excluded);
    }

    public static SelectionReport Rank(Channel c,Topic[] items,Ledger ledger,DateTimeOffset now,bool excluded) {
        var rule=c.Selection??new TopicRules();
        var recent=ledger.Drafts.Values.Where(d=>d.Plan!=null &&
            (d.CreatedAt==null || d.CreatedAt>now.AddDays(-rule.RepeatDays)))
            .Select(d=>d.Plan!.Angle).ToHashSet(StringComparer.Ordinal);
        var rows=new List<Recommendation>();
        var eligible=new List<Topic>();
        foreach(var t in items.Where(t=>t.Source=="youtube").OrderBy(t=>t.Id,StringComparer.Ordinal)) {
            var reasons=new List<string>();
            var plan=Lessons.Match(t);
            if(t.Genre!=c.Genre || c.Genre!="science.space") reasons.Add("genre");
            else if(!c.Keywords.Any(word=>t.Term.Contains(word,StringComparison.OrdinalIgnoreCase))) reasons.Add("keyword");
            else if(t.Last?.Action=="hold") reasons.Add("held");
            else if(plan==null) reasons.Add("unsupported");
            else if(recent.Contains(plan.Angle)) reasons.Add("repeat");
            else if(t.Last?.Action=="accept") reasons.Add("accepted");
            else if(t.Growth!=null && t.Growth.Observation.ObservedAt<=now.AddHours(-24)) reasons.Add("stale");
            else {
                if(t.Growth is {Status:"observed",Seconds:>0,Delta:>0} growth &&
                    growth.Seconds<=rule.MaxMinutes*60 && growth.Delta>=rule.MinGain)
                    reasons.Add("growth");
                if(t.Views>=rule.MinViews) reasons.Add("popular");
                if(reasons.Count==0) reasons.Add("below");
                else eligible.Add(t);
            }
            // Keep links to distinct evidence, without copying observations into the decision log.
            var sources=items.Where(x=>x.Source is "rss" or "x-count" or "x-region")
                .Where(x=>x.Term.Equals(t.Term,StringComparison.OrdinalIgnoreCase))
                .Select(x=>x.Id).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            rows.Add(new(t.Id,reasons.ToArray(),sources));
        }
        var growing=rows.Where(x=>x.Reasons.Contains("growth")).Select(x=>x.Id).ToHashSet();
        var selected=eligible.OrderByDescending(t=>growing.Contains(t.Id))
            .ThenByDescending(t=>growing.Contains(t.Id)?t.Growth!.Delta:t.Views)
            .ThenByDescending(t=>t.At).ThenBy(t=>t.Id,StringComparer.Ordinal)
            .Take(3).Select(t=>t.Id).ToArray();
        string? skipReason=selected.Length>0 ? null : rows.Count>0 ? "ineligible" : excluded ? "excluded" : "empty";
        return new(c.Revision,selected,rows.ToArray(),skipReason);
    }
}
