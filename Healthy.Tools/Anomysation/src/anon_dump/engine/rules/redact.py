from .base import RuleContext


def redact(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Replace with fixed value (default REDACTED)."""
    return params.get("value", "REDACTED")
