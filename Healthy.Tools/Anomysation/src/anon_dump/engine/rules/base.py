"""Base type for rule handlers."""

from typing import Protocol


class RuleHandler(Protocol):
    """Callable (value, table, column, params, context) -> new value."""

    def __call__(
        self,
        value: str | None,
        table_name: str,
        column_name: str,
        params: dict,
        context: "RuleContext",
    ) -> str | None: ...


class RuleContext:
    """Context passed to rules: seed, caches, etc."""
    def __init__(self, seed: int | None = None):
        self.seed = seed or 0
        # For pseudonymise: (scope_key -> { input_value -> output_value })
        self.pseudonym_cache: dict[str, dict[str, str]] = {}
        # Faker instance (lazy) for fake_* rules
        self._faker = None

    @property
    def faker(self):
        if self._faker is None:
            from faker import Faker
            self._faker = Faker()
            if self.seed is not None:
                self._faker.seed_instance(self.seed)
        return self._faker
