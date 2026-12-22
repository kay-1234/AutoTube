"""Offline checks for the AutoTube planning kit. Standard library only."""
import json
import re
from datetime import time
from graphlib import TopologicalSorter
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[1]


def require(valid, message):
    if not valid:
        raise ValueError(message)


def read(path):
    return (ROOT / path).read_text(encoding="utf-8")


def examples():
    channel = json.loads(read("examples/channel.json"))
    story = json.loads(read("examples/story.json"))
    pub = channel["publishing"]
    require(pub["dryRun"] is True and pub["mode"] == "manual", "unsafe publishing defaults")
    require(pub["targetChannelId"] is None and pub["credentialRef"] is None, "live target")
    require(not any(channel["sources"].values()), "external source enabled")
    require(story["fixture"] is True and story["channelId"] == channel["id"], "wrong fixture")
    slots = [time.fromisoformat(value) for value in channel["schedule"]["times"]]
    require(len(slots) == 3 and sorted(set(slots)) == slots, "invalid schedule")
    cursor = 0
    for scene in story["scenes"]:
        require(scene["start"] == cursor < scene["end"], "gap or overlap")
        for key in ("caption", "narration", "asset"):
            require(scene[key].strip(), f"missing {key}")
        cursor = scene["end"]
    require(cursor == story["duration"] == channel["content"]["seconds"], "duration mismatch")


def backlog():
    text = read("docs/backlog.md")
    parts = re.split(r'<a id="at-(\d+)"></a>', text)
    graph = {}
    for key, section in zip(parts[1::2], parts[2::2]):
        require(key not in graph and section.startswith(f"\n\n### AT-{key}　"), key)
        require(section.count("- [ ] ") >= 4 and "**背景**" in section, key)
        graph[key] = re.findall(r'\]\(#at-(\d+)\)', section)
    require(set(graph) >= {f"{n:02}" for n in range(1, 35)}, "missing initial task")
    order = list(TopologicalSorter(graph).static_order())
    require(set(order) == set(graph), "unknown dependency")
    return len(order)


def links():
    for source in [ROOT / "README.md", ROOT / "CONTRIBUTING.md", *ROOT.glob("docs/*.md")]:
        doc = source.read_text(encoding="utf-8")
        require(doc.count("```") % 2 == 0, f"unclosed fence in {source}")
        for link in re.findall(r'\]\(([^)]+)\)', doc):
            if link.startswith("https://"):
                continue
            path, _, anchor = link.partition("#")
            dest = (source.parent / path).resolve() if path else source
            require(dest.is_relative_to(ROOT) and dest.is_file(), f"broken link {link}")
            if anchor:
                require(f'id="{anchor}"' in dest.read_text(encoding="utf-8"), anchor)
    ElementTree.parse(ROOT / "docs/console.svg")


if __name__ == "__main__":
    import subprocess, sys
    subprocess.run([sys.executable, str(ROOT / "tests/test_costs.py")], check=True)
    examples()
    count = backlog()
    links()
    print(f"OK: {count} tasks, dependency graph, fixtures, local links, SVG")
