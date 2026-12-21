from api import api
import json
from copy import deepcopy

story = json.load(open("examples/story.json"))
url = "/stories/validate"
assert api(url, story) == []
for field, value in [("start",4),("start",6),("end",3),("end",31),("asset","?"),("caption"," ")]:
    bad = deepcopy(story)
    bad["scenes"][1][field] = value
    assert "scenes[1]."+field in api(url,bad,400)
story["scenes"].pop()
assert "scenes[4].end" in api(url,story,400)
