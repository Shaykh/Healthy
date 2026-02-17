"""Core anonymisation engine: apply config rules to data statements."""

from ..config import AnonConfig
from ..dumps.base import DataStatement
from .rules import get_rule_handler
from .rules.base import RuleContext


class AnonEngine:
    """Applies config rules to data statements."""

    def __init__(self, config: AnonConfig, seed: int | None = None):
        self.config = config
        self.seed = seed if seed is not None else config.seed
        self.context = RuleContext(seed=self.seed or 0)

    def anonymise_data_statement(self, stmt: DataStatement) -> DataStatement:
        """Return a new DataStatement with anonymised rows."""
        table_name = stmt.table_name
        column_names = stmt.column_names
        new_rows: list[list[str | None]] = []
        for row in stmt.rows:
            new_row: list[str | None] = []
            for col_idx, col_name in enumerate(column_names):
                rule_type, params = self.config.get_column_rule(table_name, col_name)
                value = row[col_idx] if col_idx < len(row) else None
                handler = get_rule_handler(rule_type)
                new_value = handler(value, table_name, col_name, params, self.context)
                new_row.append(new_value)
            new_rows.append(new_row)
        return DataStatement(
            table_name=table_name,
            column_names=column_names,
            rows=new_rows,
        )
