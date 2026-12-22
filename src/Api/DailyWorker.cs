using Npgsql;

record DailyInput(int Revision,int Minutes,bool Lessons);
sealed class DailySettings {
    public int Revision {get;set;}
    public int Minutes {get;set;}
    public DateTimeOffset? Collected {get;set;}
    public long Ticks {get;set;}
    public string Status {get;set;}="waiting";
}
partial class Operations {
    public DailySettings? Daily {get;set;}
}
partial class Slot {
    public string? DailyStatus {get;set;}
    public Guid? DailyJob {get;set;}
    public string? DailyTopic {get;set;}
    public string[] DailyReasons {get;set;}=[];
}

// Only self-drawn lessons, the local worker and the local receipt simulator.
sealed class DailyWorker(NpgsqlDataSource db,FixtureStore system,IConfiguration config) : BackgroundService {
    sealed class Snapshot(DateTimeOffset now) : TimeProvider {
        public override DateTimeOffset GetUtcNow()=>now;
    }

    public static void Map(WebApplication app,FixtureStore store) {
        const string path="/operations/daily";
        app.MapPut(path,async (DailyInput input)=>{
            var c=(await store.Channel(Scope.Id))!;
            if(input.Revision!=c.Revision) return Results.Conflict();
            if(!input.Lessons || input.Minutes is <1 or >1440 || c.Genre!="science.space" ||
                c.Schedule.LeadMinutes is <1 or >1440 || !c.Valid(c.Id))
                return Results.UnprocessableEntity(new {code="fixtureSettings",message="宇宙教材・収集間隔・先行時間・制作許可を確認してください"});
            return await store.Update<Operations>(Operations.Key,o=>{
                if(o.Daily?.Revision!=c.Revision) o.Daily=new() {Revision=c.Revision};
                o.Daily.Minutes=input.Minutes;
                return Results.Ok(o.Daily);
            });
        });
        app.MapDelete(path,()=>store.Update<Operations>(Operations.Key,o=>{
            if(o.Daily!=null && o.Consent?.Input.Ids.Any(id=>o.Slots.GetValueOrDefault(id)?.DailyJob!=null)==true) {
                o.Revoked.Add(o.Now(store));
                o.Consent=null;
            }
            o.Daily=null;
            return Results.Ok(new {enabled=false});
        }));
    }

    protected override async Task ExecuteAsync(CancellationToken token) {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(2));
        while(await timer.WaitForNextTickAsync(token)) {
            try {
                var ids=new List<string>();
                await using(var cmd=db.CreateCommand("""
                    SELECT substr(id,12) FROM fixture_state WHERE id LIKE 'operations:%'
                        AND body::jsonb->'Daily'->>'Revision' IS NOT NULL ORDER BY id
                    """))
                await using(var rows=await cmd.ExecuteReaderAsync(token))
                    while(await rows.ReadAsync(token)) ids.Add(rows.GetString(0));
                foreach(var id in ids) {
                    try {
                        await Ordering.Locked(db,id,false,token,async ()=>{
                            if(await system.Channel(id) is not Channel c) return;
                            await Scope.InChannel(c,async ()=>{
                                try { await Step(c); }
                                catch(Exception) when(!token.IsCancellationRequested) {
                                    await system.Update<Operations>(Operations.Key,o=>{
                                        if(o.Daily!=null) o.Daily.Status="error";
                                        return Results.Ok();
                                    });
                                    Console.Error.WriteLine("Daily fixture step failed. Check channel status.");
                                }
                            });
                        });
                    } catch(Exception) when(!token.IsCancellationRequested) {
                        Console.Error.WriteLine("Daily fixture channel unavailable.");
                    }
                }
            } catch(Exception) when(!token.IsCancellationRequested) {
                Console.Error.WriteLine("Daily fixture store unavailable.");
            }
        }
    }

    async Task Step(Channel c) {
        var stopped=(await system.Read<Operations>("operations:space-demo")).Stopped;
        await system.Write<Operations>(Operations.Key,async (o,conn)=>{
            if(o.Daily is not {} daily) return Results.Ok();
            daily.Ticks++;
            if(daily.Revision!=c.Revision || !c.Valid(c.Id)) {
                daily.Status="revision";
                return Results.Ok();
            }
            if(stopped || o.Stopped || (await system.Read<Ledger>("budget:"+c.Id)).Paused) {
                daily.Status="paused";
                return Results.Ok();
            }
            var now=o.Now(system);
            var store=new FixtureStore(db,new Snapshot(now));
            // A test clock must never expire another channel's live search cache.
            var window=o.Virtual==null?"youtube":"virtual-search:"+c.Id;
            daily.Status="running";
            if(daily.Collected==null || daily.Collected.Value.AddMinutes(daily.Minutes)<=now) {
                var limit=Math.Clamp(config.GetValue("SearchLimit",3),1,1000);
                var interval=TimeSpan.FromMinutes(Math.Clamp(config.GetValue("SearchMinutes",60),1,1440));
                foreach(var term in new[]{"月","星"}) {
                    var query=new Query("JP",term,new(2026,1,1,0,0,0,TimeSpan.Zero),new(2026,2,1,0,0,0,TimeSpan.Zero));
                    await Searches.Collect(c,query,store,new FixedVideos(),limit,interval,window);
                }
                daily.Collected=now;
            }
            var date=DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(9)).DateTime);
            Slots.Plan(o,c,date,now);
            if(now.AddMinutes(c.Schedule.LeadMinutes).ToOffset(TimeSpan.FromHours(9)).Date>date.ToDateTime(TimeOnly.MinValue))
                Slots.Plan(o,c,date.AddDays(1),now);
            foreach(var s in o.Slots.Values.OrderBy(x=>x.At)) {
                if(s.DailyJob!=null && s.State is ("unknown" or "schedulePending" or "cancelPending" or "scheduled")) {
                    if(!o.Observe(s,now)) s.Warning="照合不能・再送保留";
                    s.DailyStatus="reconcile";
                    continue;
                }
                if(s.State!="planned" || s.Stopped || s.Start>now || s.Revision!=c.Revision) continue;
                if(s.At<=now) { s.State="missed"; continue; }
                if(s.Production==null && s.DailyJob==null) {
                    await Prepare(c,s,store,window,conn);
                } else if(s.DailyJob!=null && s.DailyJob==s.Production) {
                    await Review(c,s,o,store);
                }
            }
            return Results.Ok();
        });
    }

    async Task Prepare(Channel c,Slot s,FixtureStore store,string window,NpgsqlConnection conn) {
        var board=await store.Read<Board>(Topics.Key(c));
        var (items,excluded)=await Topics.Load(c,store,board,window);
        await FixtureStore.InTransaction<Ledger>("budget:"+c.Id,conn,async (ledger,_)=>{
            var report=TopicSelection.Rank(c,items,ledger,store.Now,excluded);
            var id=report.Selected.FirstOrDefault();
            if(id==null) {
                s.DailyStatus=report.Rows.Any(x=>x.Reasons.Contains("repeat"))?"repeat":report.SkipReason;
                return Results.Ok();
            }
            var plan=Lessons.Match(items.Single(x=>x.Id==id))!;
            plan=plan with {Story=plan.Story with {ChannelId=c.Id,Revision=c.Revision}};
            if(plan.Story.Errors(c.Id,c.Revision).Any()) { s.DailyStatus="quality"; return Results.Ok(); }
            var job=Guid.NewGuid();
            var motion=new Motion(job,s.Id,"intro",5,"ready",store.Now.AddHours(1));
            var charge=Guid.NewGuid();
            // Draft, motion, edit, budget and slot binding commit together, or none do.
            var quotes=new Quote[]{new(s.Id,c.Revision,1,"fixture"),new(job,c.Revision,5,"fixture"),
                new(charge,c.Revision,plan.Story.Scenes.Length+1,"fixture")};
            var reserved=new List<Entry>();
            foreach(var q in quotes) {
                if(ledger.Find(q.Job,0)!=null || ledger.Reserve(q,c,store.Now) is not {State:"reserved"} e) {
                    foreach(var previous in reserved) ledger.Entries.Remove(previous);
                    s.DailyStatus="budget";
                    return Results.Ok();
                }
                reserved.Add(e);
            }
            await using var insert=conn.CreateCommand();
            insert.Parameters.AddWithValue(job);
            insert.Parameters.AddWithValue(c.Id);
            insert.Parameters.AddWithValue(c.Revision);
            if(!await Edits.Insert(insert,plan,motion,charge,new(true,true,true),ledger.CaptionWidth)) {
                foreach(var previous in reserved) ledger.Entries.Remove(previous);
                s.DailyStatus="duplicate";
                return Results.Ok();
            }
            foreach(var e in reserved) ledger.Settle(e.Job,0,e.Estimate);
            ledger.Drafts.Add(s.Id,new(new(s.Id,id,"normal"),c.Revision,"review",1,plan,store.Now));
            ledger.Motions.Add(job,motion);
            s.DailyTopic=id;
            s.DailyReasons=report.Rows.Single(x=>x.Id==id).Reasons;
            s.Production=s.DailyJob=job;
            s.DailyStatus="render";
            return Results.Ok();
        });
    }

    async Task Review(Channel c,Slot s,Operations o,FixtureStore store) {
        var item=await Library.Find(db,s.DailyJob!.Value);
        if(item==null || item.State=="failed") { s.DailyStatus="error"; return; }
        if(item.State!="complete") { s.DailyStatus="render"; return; }
        if(!item.Ready || item.Revision!=c.Revision) { s.DailyStatus="quality"; return; }
        if(!Uploads.Allowed(o,s,item,store,c) || o.Current(item,store) is not {Actor:"admin"} approval) {
            s.DailyStatus="review";
            return;
        }
        if(!o.Enabled(store) || o.Consent is not {} grant || !grant.Input.Ids.Contains(s.Id) ||
           grant.Targets.GetValueOrDefault(s.Id)!=Automation.Stamp(item) || s.At>grant.Input.Until ||
           o.Day(s.Date).Count(x=>x.Session!=null)>=grant.Input.Daily) {
            s.DailyStatus="permission";
            return;
        }
        if(!(await store.Read<Ledger>("budget:"+c.Id)).CanSend(c,store.Now)) {
            s.DailyStatus="budget";
            return;
        }
        if(s.Session!=null || s.Starts!=0 || s.ScheduleCalls!=0 || o.Receiver.ContainsKey(s.Id)) {
            s.DailyStatus="reconcile";
            return;
        }
        // Both local receiver and slot state are saved in this transaction. No network.
        s.Bound=approval;
        s.Session=Guid.NewGuid();
        s.RemoteId="fixture-"+s.Session;
        s.Starts++;
        s.Processed=true;
        s.ScheduleCalls++;
        s.RequestedAt=s.At;
        o.Receiver[s.Id]=new("scheduled",s.At);
        o.Observe(s,store.Now);
        s.DailyStatus="reconcile";
    }
}
