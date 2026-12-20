"""Check the repository-local ECC integration offline (Python 3.11+)."""
import re
import tomllib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def require(condition, target):
    if not condition:
        raise ValueError(f"Invalid ECC integration: {target}")


def read(path):
    return (ROOT / path).read_text(encoding="utf-8")


def check():
    docs = read("docs/ecc.md")
    guide = read("AGENTS.md")
    rev = re.search(r"affaan-m/ECC/tree/([a-f0-9]{40})", docs)
    require(rev and "Affaan Mustafa" in read("third_party/ecc/LICENSE"), "source")
    for role in ("explorer", "reviewer", "docs-researcher"):
        path = f".codex/agents/{role}.toml"
        text = read(path)
        data = tomllib.loads(text)
        require(set(data) == {"name", "description", "developer_instructions"}, path)
        require(data["name"] == "ecc_" + role.replace("-", "_"), role)
        require("Read only." in data["developer_instructions"], role)
        require(data["description"] and rev[1] in text and path in docs, role)
    for name in ("autotube-resume", "ecc-verification-loop", "ecc-tdd-workflow",
                 "ecc-api-design", "ecc-e2e-testing"):
        path = f".agents/skills/{name}/SKILL.md"
        text = read(path)
        front, sep, body = text.removeprefix("---\n").partition("\n---\n")
        require(text.startswith("---\n") and sep and body.strip(), path)
        require(f"name: {name}" in front.splitlines(), name)
        require(re.search(r"^description: \S[^\n]+$", front, re.M), name)
        require(name in guide and path in docs, name)
        if name.startswith("ecc-"):
            require(rev[1] in body, name)
    for file in ("docs/ecc.md", "docs/progress.md"):
        for target in re.findall(r"\]\(([^)]+)\)", read(file)):
            if not target.startswith("https://"):
                dest = (ROOT / file).parent.joinpath(target).resolve()
                require(dest.is_relative_to(ROOT) and dest.is_file(), target)
    print("OK: ECC 3 roles, 5 skills, upstream revision, license and local links")


if __name__ == "__main__":
    check()
