from .base import RuleContext


def fake_email(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Replace with deterministic fake email (seed-based)."""
    if value is None or value == "":
        return value
    # Use value as extra seed so same row gets same email across columns if needed
    context.faker.seed_instance(context.seed + hash(value) % (2**32))
    return context.faker.email()


def fake_name(
    value: str | None,
    table_name: str,
    column_name: str,
    params: dict,
    context: RuleContext,
) -> str | None:
    """Replace with fake first_name or last_name (params: type)."""
    if value is None or value == "":
        return value
    name_type = (params.get("type") or "first_name").lower()
    context.faker.seed_instance(context.seed + hash((table_name, column_name, value or "")) % (2**32))
    if name_type == "last_name":
        return context.faker.last_name()
    return context.faker.first_name()
