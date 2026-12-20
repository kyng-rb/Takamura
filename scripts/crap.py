#!/usr/bin/env python3
"""CRAP gate (NFR-TEST-06): fails when any method has CRAP >= the threshold.

CRAP = complexity^2 * (1 - coverage)^3 + complexity, where coverage is the lower of the
method's line and branch coverage in a merged Cobertura report (ReportGenerator output).
Usage: crap.py <Cobertura.xml> [threshold, default 10]
"""
import sys
import xml.etree.ElementTree as ET


def crap(complexity: float, coverage: float) -> float:
    return complexity ** 2 * (1 - coverage) ** 3 + complexity


def methods(report_path: str):
    for cls in ET.parse(report_path).getroot().iter("class"):
        for method in cls.iter("method"):
            coverage = min(float(method.get("line-rate", 0)), float(method.get("branch-rate", 0)))
            complexity = float(method.get("complexity", 1))
            yield f'{cls.get("name")}.{method.get("name")}', complexity, coverage, crap(complexity, coverage)


def main() -> int:
    report_path = sys.argv[1]
    threshold = float(sys.argv[2]) if len(sys.argv) > 2 else 10
    rows = sorted(methods(report_path), key=lambda row: -row[3])
    failing = [row for row in rows if row[3] >= threshold]
    for name, complexity, coverage, score in rows[:10]:
        print(f"CRAP {score:6.2f}  complexity {complexity:4.0f}  coverage {coverage:6.1%}  {name}")
    print(f"{len(rows)} methods, {len(failing)} at or above CRAP {threshold:g}")
    return 1 if failing else 0


if __name__ == "__main__":
    sys.exit(main())
