#!/usr/bin/env python3
"""slowest-tests.py <folder>: reads the results of dotnet test (*.trx), and says which tests take longest. For the summary of a workflow."""
import collections
import pathlib
import sys
import xml.etree.ElementTree as xml

NAMESPACE = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
HOW_MANY = 10


def seconds(duration: str) -> float:
    hours, minutes, rest = duration.split(":")
    return int(hours) * 3600 + int(minutes) * 60 + float(rest)


classes: collections.Counter = collections.Counter()
tests: collections.Counter = collections.Counter()
for file in pathlib.Path(sys.argv[1]).rglob("*.trx"):
    results = xml.parse(file).getroot()
    methods = [(test.get("id"), test.find("t:TestMethod", NAMESPACE)) for test in results.iterfind(".//t:UnitTest", NAMESPACE)]
    owners = {test: method.get("className") for test, method in methods}
    for result in results.iterfind(".//t:UnitTestResult", NAMESPACE):
        time = seconds(result.get("duration") or "0:0:0")
        classes[owners[result.get("testId")]] += time
        tests[result.get("testName")] += time

for title, times in ("Test", tests), ("Class", classes):
    print(f"\n| {title} | Seconds |\n| --- | ---: |")
    for name, time in times.most_common(HOW_MANY):
        print(f"| `{name.removeprefix('OpenPolytopia.')}` | {time:.1f} |")
