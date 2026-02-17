from .base import RuleContext


def leave(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """No change."""
    return value
