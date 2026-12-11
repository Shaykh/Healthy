"""Contrôles de ci-local.sh sans jq : mêmes règles que .github/scripts/check-coverage.sh et check-audit.sh.

Usage :
  python ci-local-checks.py coverage <coverage-thresholds.json> <nom> <Summary.json>
  python ci-local-checks.py audit <audit-exceptions.md> <dossier-des-rapports>
"""
import datetime
import glob
import json
import math
import os
import re
import sys


def coverage(thresholds_path, name, summary_path):
    """Couverture de lignes (plancher) comparée au seuil ; avertit si le cliquet peut monter."""
    if not os.path.exists(summary_path):
        print(f"{name}: no coverage summary ({summary_path})")
        return 1
    line = json.load(open(summary_path, encoding="utf-8-sig"))["summary"]["linecoverage"]
    if line is None:
        print(f"{name}: no coverage data")
        return 1
    floor = math.floor(line)
    threshold = json.load(open(thresholds_path, encoding="utf-8")).get(name)
    if threshold is None:
        print(f"{name}: no threshold in {thresholds_path}")
        return 1
    if floor < threshold:
        print(f"{name}: {line}% (floor {floor}) below threshold {threshold}%")
        return 1
    hint = " (ratchet: threshold can be raised)" if floor > threshold else ""
    print(f"{name}: {line}% >= {threshold}%{hint}")
    return 0


def active_exceptions(path, today):
    """Exceptions (identifiant, paquet) dont la date de réexamen n'est pas dépassée."""
    active = set()
    for raw in open(path, encoding="utf-8"):
        if not raw.startswith("|"):
            continue
        cells = [c.strip() for c in raw.split("|")]
        if len(cells) > 4 and re.fullmatch(r"\d{4}-\d{2}-\d{2}", cells[4]) and cells[4] >= today:
            active.add((cells[1].lower(), cells[2].lower()))
    return active


def findings(report):
    """Avis High/Critical (identifiant, paquet, gravité) d'un rapport dotnet list ou npm audit."""
    found = set()
    vulns = report.get("vulnerabilities")
    if isinstance(vulns, dict):  # npm audit --json (auditReportVersion 2)
        for name, v in vulns.items():
            if v.get("severity") in ("high", "critical"):
                for via in v.get("via", []):
                    if isinstance(via, dict):
                        found.add((via.get("url", "").rsplit("/", 1)[-1], via.get("name", name), v["severity"]))
    for project in report.get("projects", []):  # dotnet list package --vulnerable --format json
        for fw in project.get("frameworks", []):
            for pkg in fw.get("topLevelPackages", []) + fw.get("transitivePackages", []):
                for v in pkg.get("vulnerabilities", []):
                    if v.get("severity", "").lower() in ("high", "critical"):
                        found.add((v.get("advisoryurl", "").rsplit("/", 1)[-1], pkg["id"], v["severity"]))
    return found


def audit(exceptions_path, folder):
    today = os.environ.get("AUDIT_TODAY") or datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d")
    active = active_exceptions(exceptions_path, today)
    status = 0
    reports = sorted(glob.glob(os.path.join(folder, "*.json")))
    if not reports:
        print("no audit report")
        return 1
    for path in reports:
        try:
            report = json.load(open(path, encoding="utf-8-sig"))
        except (ValueError, OSError) as error:
            print(f"{os.path.basename(path)}: unreadable ({error})")
            status = 1
            continue
        bad = sorted(f for f in findings(report) if (f[0].lower(), f[1].lower()) not in active)
        print(f"{os.path.basename(path)}: {len(bad)} High/Critical outside exceptions {bad if bad else ''}")
        status |= 1 if bad else 0
    return status


if __name__ == "__main__":
    command = sys.argv[1] if len(sys.argv) > 1 else ""
    if command == "coverage" and len(sys.argv) == 5:
        sys.exit(coverage(*sys.argv[2:]))
    if command == "audit" and len(sys.argv) == 4:
        sys.exit(audit(*sys.argv[2:]))
    print(__doc__)
    sys.exit(2)
