"""Package the zh-cn build and keep its five most recent GitHub releases."""
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time
from xml.etree import ElementTree
from zipfile import ZipFile


def prepare():
    package = Path("release-assets/latest.zip")
    with ZipFile(package) as archive:
        plugin = json.loads(archive.read("Corruption.json"))
        for filename in ("Corruption.dll", "Corruption.Core.dll", "balance.json"):
            archive.getinfo(filename)
    version = plugin["AssemblyVersion"]
    expected = ElementTree.parse("Corruption/Corruption.csproj").findtext("./PropertyGroup/Version")
    if (plugin["InternalName"] != "Corruption" or not re.fullmatch(r"\d+\.\d+\.\d+\.\d+", version)
            or version != expected):
        raise ValueError("Unexpected plugin or project version")
    tag = f"zh-cn-{version}"
    repo = f'https://github.com/{os.environ["GITHUB_REPOSITORY"]}'
    url = f"{repo}/releases/download/{tag}/Corruption.zip"
    path = Path("repo.json")
    entries = json.loads(path.read_text(encoding="utf-8-sig"))
    entry = next(e for e in entries if e["InternalName"] == "Corruption")
    if tuple(map(int, version.split("."))) < tuple(map(int, entry["AssemblyVersion"].split("."))):
        raise ValueError("Refusing to publish an older version")
    for key in ("AssemblyVersion", "DalamudApiLevel", "Name", "Description", "Punchline", "IconUrl", "Tags"):
        entry[key] = plugin[key]
    entry.update(RepoUrl=f"{repo}/tree/zh-cn", DownloadLinkInstall=url, DownloadLinkUpdate=url, LastUpdate=str(int(time.time())))
    path.write_text(json.dumps(entries, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    shutil.copyfile(package, package.with_name("Corruption.zip"))
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        print(f"tag={tag}", file=output)


def obsolete(releases, current):
    # gh release list --order desc supplies newest first. Never touch upstream or testing tags.
    tags = [r["tagName"] for r in releases if not r["isPrerelease"]
            and re.fullmatch(r"zh-cn-\d+\.\d+\.\d+\.\d+", r["tagName"])]
    if current not in tags[:5]:
        raise ValueError("Current release missing from five newest releases")
    return tags[5:]


if __name__ == "__main__":
    if sys.argv[1:] == ["--cleanup"]:
        for tag in obsolete(json.load(sys.stdin), os.environ["CURRENT_TAG"]):
            subprocess.run(["gh", "release", "delete", tag, "--yes", "--cleanup-tag"], check=True)
    else:
        prepare()
