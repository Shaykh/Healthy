from .base import RuleContext


def constant(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Replace with configured constant."""
    return params.get("value", "")
