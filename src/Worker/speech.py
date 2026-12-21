"""Synthetic syllable tones and word timings. No speech service or real voices."""
import math
import wave
from array import array


def synthesize(story,dest,dictionary):
    rate=24000
    events=[]
    for i,scene in enumerate(story["scenes"]):
        text=scene["narration"]
        for word,reading in dictionary.items():
            text=text.replace(word,reading)
        start=scene["start"]+.25
        end=round(start+.15*len(text),2)
        if end>scene["end"]:
            return dict(state="revise",scene=i,suggestion=f"{int((scene['end']-start)/.15)}文字以内に短縮")
        events.append(dict(start=start,end=end,reading=text))
    audio=array("h",[0])*(story["duration"]*rate)
    for event in events:
        for index,letter in enumerate(event["reading"]):
            offset=round((event["start"]+.15*index)*rate)
            frequency=260+ord(letter)%12*22
            for n in range(3120):
                envelope=min(1,n/200,(3120-n)/200)
                audio[offset+n]=round(5000*envelope*math.sin(2*math.pi*frequency*n/rate))
    with wave.open(str(dest),"wb") as output:
        output.setparams((1,2,rate,0,"NONE","NONE"))
        output.writeframes(audio.tobytes())
    return dict(state="ok",events=events)
