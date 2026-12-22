import json
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src/Worker"))
from stills import prepare
story=json.loads(Path("examples/story.json").read_text())
with TemporaryDirectory() as tmp:
    root=Path(tmp)
    a,b,c=[root/name for name in "abc"]
    for d in (a,b,c):
        d.mkdir()
    first=prepare(story,a)
    assert len(first)==6 and sum(i["cost"] for i in first)==6
    story["scenes"][1]["asset"]="sky"
    second=prepare(story,b,a)
    assert [x["reused"] for x in second]==[True,False,True,True,True,True]
    assert second[1]["hash"]!=first[1]["hash"]
    before=(b/"frame1.png").read_bytes()
    story["scenes"][1]["asset"]="mask"
    try:
        prepare(story,c,b,lambda asset,path:path.write_bytes(b"invalid"))
        raise AssertionError()
    except OSError:
        assert (b/"frame1.png").read_bytes()==before and not (c/"frame1.png").exists()

# Every lesson references six different locally rendered illustrations.
with TemporaryDirectory() as tmp:
    seen=set()
    for key in ("orbit","stars"):
        d=Path(tmp)/key
        d.mkdir()
        assets=[dict(asset=key+"-"+str(i)) for i in range(1,7)]
        records=prepare(dict(scenes=assets,revision=1),d)
        seen.update(r["hash"] for r in records)
    assert len(seen)==12
