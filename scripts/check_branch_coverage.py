"""Verify raw Cobertura branch counts. Rounded percentages can hide missed branches."""
import sys
from xml.etree import ElementTree

report = ElementTree.parse(sys.argv[1]).getroot()
covered = int(report.attrib["branches-covered"])
total = int(report.attrib["branches-valid"])
print(f"Covered branches: {covered}/{total}")
if total <= 0 or covered != total:
    for cls in report.iter("class"):
        for line in cls.findall("./lines/line"):
            rate = line.get("condition-coverage")
            if rate and not rate.startswith("100%"):
                print(f"{cls.get('filename')}:{line.get('number')} {rate}")
    raise SystemExit("Expected complete branch coverage and a nonempty report.")
