from api import api

base="/channels/space-demo"
def advance(seconds):
    return api(base+"/clock",dict(seconds=seconds))["now"]

def link():
    state=api(base+"/authorizations",dict(destination="demo-jp"))["state"]
    return api(base+"/callbacks",dict(state=state,destination="demo-jp"))

def revoke():
    return api(base+"/connection",method="DELETE")

if __name__=="__main__":
    def start():
        return api(base+"/authorizations",dict(destination="demo-jp"))["state"]
    def callback(state,destination="demo-jp",code=409):
        return api(base+"/callbacks",dict(state=state,destination=destination),code)
    state=start()
    callback("incorrect")
    callback(state,"another")
    callback(state)
    state=start()
    advance(301)
    callback(state)
    state=start()
    connected=callback(state,code=200)
    callback(state)
    assert connected["destination"]=="demo-jp"
    advance(3601)
    assert not api(base+"/connection")["valid"]
    assert api(base+"/refreshes",{})["valid"]
    assert revoke()["destination"] is None
    api(base+"/refreshes",{},409)
    assert link()["grant"]!=connected["grant"]
