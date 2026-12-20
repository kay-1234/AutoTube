using Npgsql;
using System.Globalization;

record SlotDate(DateOnly Date);
record Binding(Guid Production);
partial class Slot {
    public Guid Id {get;set;}=Guid.NewGuid();
    public DateOnly Date {get;set;}
    public DateTimeOffset At {get;set;}
    public DateTimeOffset Start {get;set;}
    public int Revision {get;set;}
    public Guid? Production {get;set;}
    public bool Stopped {get;set;}
    public string State {get;set;}="planned";
}

partial class Operations {
    public Dictionary<Guid,Slot> Slots {get;set;}=[];
    public bool Stopped {get;set;}
    public bool Paused(Slot s)=>Stopped || s.Stopped;
    public Slot[] Day(DateOnly day)=>Slots.Values.Where(s=>s.Date==day && s.State!="retired").OrderBy(s=>s.At).ToArray();
}

static class Slots {
    public static void Map(WebApplication app,FixtureStore store,NpgsqlDataSource db) {
        app.MapGet("/slots",async (DateOnly date)=>
            Results.Ok((await store.Read<Operations>(Operations.Key)).Day(date)));
        app.MapPost("/slots",async (SlotDate input)=>{
            if(input.Date.Year is <2000 or >2099) return Results.BadRequest();
            var c=(await store.Channel("space-demo"))!;
            var zone=TimeZoneInfo.FindSystemTimeZoneById(c.Schedule.Zone);
            var times=c.Schedule.Times.Select(t=>input.Date.ToDateTime(TimeOnly.ParseExact(t,"HH:mm",CultureInfo.InvariantCulture)))
                .Select(t=>new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(t,zone))).ToArray();
            return await store.Update<Operations>(Operations.Key,o=>{
                if(o.Stopped) return Results.Conflict();
                foreach(var slot in o.Day(input.Date).Where(s=>s.State=="planned" && !times.Contains(s.At)))
                    slot.State="retired";
                foreach(var at in times) {
                    var slot=o.Slots.Values.SingleOrDefault(s=>s.At==at);
                    if(slot==null) {
                        slot=new Slot {At=at,Date=input.Date};
                        o.Slots.Add(slot.Id,slot);
                    }
                    if(slot.State is not ("planned" or "retired")) continue;
                    if(slot.Revision!=c.Revision) slot.Production=null;
                    slot.Revision=c.Revision;
                    slot.Start=at.AddMinutes(-c.Schedule.LeadMinutes);
                    slot.State=at<=o.Now(store)?"missed":"planned";
                }
                return Results.Ok(o.Day(input.Date));
            });
        });
        app.MapPut("/slots/{id:guid}/production",async (Guid id,Binding input)=>{
            if(await Library.Find(db,input.Production)==null) return Results.NotFound();
            return await store.Update<Operations>(Operations.Key,o=>{
                if(!o.Slots.TryGetValue(id,out var s)) return Results.NotFound();
                if(o.Paused(s) || s.At<=o.Now(store) || s.State!="planned") return Results.Conflict();
                s.Production=input.Production;
                return Results.Ok(s);
            });
        });
    }
}
