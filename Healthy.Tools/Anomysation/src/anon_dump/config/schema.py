"""Config data structures (DB-agnostic)."""

from dataclasses import dataclass, field
from typing import Any


@dataclass
class ColumnRule:
    """Rule for a single column."""
    name: str
    rule: str  # leave | redact | constant | mask | pseudonymise | fake_email | fake_name
    params: dict[str, Any] = field(default_factory=dict)


@dataclass
class TableConfig:
    """Config for one table."""
    name: str
    columns: list[ColumnRule] = field(default_factory=list)


@dataclass
class AnonConfig:
    """Full anonymisation config."""
    dump_format: str = "postgres"
    seed: int | None = None
    default_rule: str = "leave"
    tables: list[TableConfig] = field(default_factory=list)

    def get_table_config(self, table_name: str) -> TableConfig | None:
        """Get config for a table (case-insensitive for Postgres)."""
        key = table_name.lower()
        for t in self.tables:
            if t.name.lower() == key:
                return t
        return None

    def get_column_rule(self, table_name: str, column_name: str) -> tuple[str, dict]:
        """Get (rule_type, params) for a column; fallback to default_rule."""
        table = self.get_table_config(table_name)
        if not table:
            return self.default_rule, {}
        key = column_name.lower()
        for col in table.columns:
            if col.name.lower() == key:
                return col.rule, col.params
        return self.default_rule, {}
