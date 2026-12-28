"""Rebase OpenCover source paths from another runner onto this checkout."""
import argparse
from pathlib import Path, PurePosixPath, PureWindowsPath
from xml.etree import ElementTree


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reports", type=Path)
    parser.add_argument("original_root")
    args = parser.parse_args()

    original_root = args.original_root.strip()
    path_type = PureWindowsPath if PureWindowsPath(original_root).drive else PurePosixPath
    source_root = path_type(original_root)
    if not source_root.is_absolute():
        parser.error("The original checkout root must be absolute")
    checkout = Path.cwd()
    reports = sorted(args.reports.rglob("coverage.opencover.xml"))
    if not reports:
        parser.error(f"No OpenCover reports in {args.reports}")

    for report in reports:
        document = ElementTree.parse(report)
        for file in document.findall("./Modules/Module/Files/File"):
            source = path_type(file.attrib["fullPath"])
            if source.is_relative_to(source_root):
                relative = source.relative_to(source_root)
                file.set("fullPath", str(checkout.joinpath(*relative.parts)))
        document.write(report, encoding="utf-8", xml_declaration=True)


if __name__ == "__main__":
    main()
