import sys,json,wave
from pathlib import Path
from tempfile import TemporaryDirectory
from array import array
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src/Worker"))
from speech import synthesize

story=json.loads(Path("examples/story.json").read_text())
with TemporaryDirectory() as tmp:
    dest=Path(tmp)/"voice.wav"
    result=synthesize(story,dest,{"夜空":"よぞら"})
    assert len(result["events"])==6
    with wave.open(str(dest)) as f:
        samples=array("h",f.readframes(f.getnframes()))
        for event in result["events"]:
            rate=f.getframerate()
            start=int(event["start"]*rate)
            onset=next(i for i in range(start-rate//5,start+rate//5) if abs(samples[i])>500)
            assert abs(onset/rate-event["start"])<=.2
    assert "よぞら" in result["events"][0]["reading"]
    original=dest.read_bytes()
    story["scenes"][1]["narration"]="月"*200
    result=synthesize(story,dest,{})
    assert result["state"]=="revise" and result["suggestion"] and dest.read_bytes()==original
