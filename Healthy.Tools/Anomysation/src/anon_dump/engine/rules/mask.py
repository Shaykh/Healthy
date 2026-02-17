from .base import RuleContext


def mask(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Show only last N chars; rest replaced with char (default *)."""
    if value is None or value == "":
        return value
    visible = int(params.get("visible_chars", 4))
    char = params.get("char", "*")
    if len(value) <= visible:
        return char * len(value)
    return char * (len(value) - visible) + value[-visible:]
