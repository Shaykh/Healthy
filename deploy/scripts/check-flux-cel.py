#!/usr/bin/env python3
"""Garde-fou des règles CEL (x-kubernetes-validations) des CRD de Flux que kubeconform n'évalue pas.

Règles contrôlées (CRD du image-reflector-controller, Flux 2.10) : une ImagePolicy qui déclare `spec.digestReflectionPolicy: Always`
doit porter `spec.interval` (« spec.interval must be set … »), et `spec.interval` n'est accepté qu'avec `Always` (« spec.interval is only accepted … »).

Usage : python3 check-flux-cel.py <fichier YAML multi-documents, par exemple la sortie de `kustomize build deploy/k8s/flux`>
"""
import re
import sys


def check(text):
    """Retourne (nombre d'ImagePolicy, noms des politiques en infraction)."""
    count = 0
    bad = []
    for doc in re.split(r'^---\s*$', text, flags=re.M):
        if not re.search(r'^kind:\s*ImagePolicy\s*$', doc, re.M):
            continue
        count += 1
        name = re.search(r'^  name:\s*(\S+)', doc, re.M)
        spec = doc.split('\nspec:', 1)[1] if '\nspec:' in doc else ''
        always = re.search(r'^  digestReflectionPolicy:\s*Always\s*$', spec, re.M)
        interval = re.search(r'^  interval:\s*\S+', spec, re.M)
        if interval and not always:
            bad.append((name.group(1) if name else '?') + ' (interval without Always)')
        if always and not interval:
            bad.append(name.group(1) if name else '?')
    return count, bad


def main():
    count, bad = check(open(sys.argv[1], encoding='utf-8').read())
    if bad:
        print("ImagePolicy violating the CEL rules (interval required with digestReflectionPolicy Always, and only then): " + ", ".join(bad), file=sys.stderr)
        return 1
    if count == 0:
        print("No ImagePolicy found: the guard is not exercised", file=sys.stderr)
        return 1
    print(f"{count} ImagePolicy checked: interval present when digestReflectionPolicy is Always")
    return 0


if __name__ == '__main__':
    sys.exit(main())
