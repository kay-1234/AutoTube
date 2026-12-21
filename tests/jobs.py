from api import api
import concurrent.futures
import subprocess
import time
import uuid
import sys

key = str(uuid.uuid4())
order = dict(key=key, channelId="space-demo", revision=1)
with concurrent.futures.ThreadPoolExecutor(8) as pool:
    assert all(r["id"] == key for r in pool.map(lambda _: api("/productions", order), range(12)))

path = "/productions/" + key
first = None
for _ in range(600):
    job = api(path)
    assert job["state"] != "failed", job["stage"]
    if job["stage"] == 1 and not first:
        first = job["steps"][0]
        if len(sys.argv)>1:
            subprocess.run(sys.argv[1:], check=True)
    if job["state"] == "complete":
        assert first and job["steps"][0] == first
        assert job["attempts"] == len(job["steps"]) == job["stage"]
        assert api("/productions", order)["id"] == key
        assert api(path) == job
        break
    time.sleep(.25)
else:
    raise TimeoutError()
