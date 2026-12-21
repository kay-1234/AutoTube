from api import api
from concurrent.futures import ThreadPoolExecutor

path = "/channels/space-demo/searches"
query = dict(region="JP", term="月", since="2026-01-01T00:00:00Z", until="2026-02-01T00:00:00Z")
api(path, dict(query,region=""),400)
with ThreadPoolExecutor(4) as pool:
    results = list(pool.map(lambda _:api(path,query),range(4)))
assert all(r==results[0] for r in results)
items = results[0]["items"]
assert len(items)==2 and items[0]["routes"]==["date","viewCount"]
assert items[0]["shortCandidate"] and not items[1]["shortCandidate"]
assert results[0]["calls"]==2
partial=api(path,dict(query,term="星"))
assert partial["calls"]==3 and partial["limited"] and partial["nextAt"]
api(path,dict(query,region="US"),429)
