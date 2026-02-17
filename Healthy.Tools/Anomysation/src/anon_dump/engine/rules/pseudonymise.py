import hashlib
from .base import RuleContext

# Max value for integer output to avoid overflow (e.g. 32-bit signed)
_INTEGER_MAX = 2**31 - 1


def pseudonymise(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Deterministic token: same input -> same output (for IDs/FKs).
    params: scope (optional), output_format: 'hex' (default) or 'integer'.
    """
    if value is None:
        return None
    if value == "":
        return ""
    scope = params.get("scope") or f"{table_name}.{column_name}"
    if scope not in context.pseudonym_cache:
        context.pseudonym_cache[scope] = {}
    cache = context.pseudonym_cache[scope]
    if value in cache:
        return cache[value]
    key = f"{context.seed}:{scope}".encode("utf-8")
    h = hashlib.sha256(key + value.encode("utf-8")).hexdigest()
    output_format = (params.get("output_format") or "hex").lower()
    if output_format == "integer":
        # Deterministic integer for PK/FK columns (stays valid in integer columns)
        token = str(int(h[:16], 16) % _INTEGER_MAX)
    else:
        token = h[:16]
    cache[value] = token
    return token
