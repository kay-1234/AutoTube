from api import api

url="/feeds/JP"
feed="<rss><channel><item><title> 月 </title><link>https://example.invalid/moon</link></item></channel></rss>"
for _ in range(2):
    result=api(url,dict(xml=feed))
    assert len(result["items"])==1 and result["items"][0]["term"]=="月"
for xml in ["<", "<!DOCTYPE rss SYSTEM 'file:///missing'>"+feed,feed.replace("https:","file:")]:
    api(url,dict(xml=xml),400)
api(url,dict(xml="a"*65537),413)
assert api(url)==result
assert api("/channels/space-demo")["revision"]>=1
