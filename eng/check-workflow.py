#!/usr/bin/env python3
"""Check Woodpecker step dependencies for missing references and cycles.

Uses the product's simple step/depends_on YAML shape; no third-party parser is required.
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
STEP = re.compile(r"^  ([A-Za-z0-9_-]+):\s*$")
DEPENDS = re.compile(r"^    depends_on:\s*\[([^]]*)\]\s*$")


def check(path):
    dependencies = {}
    current = None
    for line_number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if match := STEP.match(line):
            current = match.group(1)
            if current in dependencies:
                raise RuntimeError(f"{path}: duplicate step {current} at line {line_number}")
            dependencies[current] = []
        elif match := DEPENDS.match(line):
            if current is None:
                raise RuntimeError(f"{path}: depends_on outside a step at line {line_number}")
            dependencies[current] = [item.strip() for item in match.group(1).split(",") if item.strip()]
    if not dependencies:
        raise RuntimeError(f"{path}: no steps found")
    if "install-prerequisites" in dependencies:
        for step, required in dependencies.items():
            if step != "install-prerequisites" and "install-prerequisites" not in required:
                raise RuntimeError(
                    f"{path}: {step} must depend on install-prerequisites"
                )
    for step, required in dependencies.items():
        missing = set(required) - set(dependencies)
        if missing:
            raise RuntimeError(f"{path}: {step} depends on missing step(s): {sorted(missing)}")

    ordered = []
    visiting = set()
    visited = set()

    def visit(step):
        if step in visited:
            return
        if step in visiting:
            raise RuntimeError(f"{path}: cycle detected through {step}")
        visiting.add(step)
        for required in dependencies[step]:
            visit(required)
        visiting.remove(step)
        visited.add(step)
        ordered.append(step)

    for step in dependencies:
        visit(step)
    print(f"{path.name}: {len(ordered)} steps; dependency graph is acyclic")
    return ordered


def main():
    paths = [Path(argument) for argument in sys.argv[1:]] or sorted((ROOT / ".woodpecker").glob("*.yaml"))
    if not paths:
        raise RuntimeError("No workflow files supplied")
    for path in paths:
        check(path)
    print("Woodpecker dependency graph validation passed")


if __name__ == "__main__":
    main()
