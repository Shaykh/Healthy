"""Load and validate YAML config."""

import yaml
from pathlib import Path

from .schema import AnonConfig, TableConfig, ColumnRule

VALID_RULES = {
    "leave",
    "redact",
    "constant",
    "mask",
    "pseudonymise",
    "fake_email",
    "fake_name",
}


def load_config(path: Path) -> AnonConfig:
    """Load and validate config from a YAML file."""
    raw = path.read_text(encoding="utf-8")
    data = yaml.safe_load(raw)
    if not data:
        raise ValueError("Config file is empty")
    if not isinstance(data, dict):
        raise ValueError("Config root must be a mapping (dict)")
    return _parse_config(data)


def _parse_config(data: dict) -> AnonConfig:
    tables: list[TableConfig] = []
    for t in data.get("tables", []):
        name = t.get("name")
        if not name:
            raise ValueError("Table config missing 'name'")
        columns: list[ColumnRule] = []
        for c in t.get("columns", []):
            col_name = c.get("name")
            rule = c.get("rule")
            if not col_name or not rule:
                raise ValueError(f"Column config missing 'name' or 'rule' in table {name}")
            if rule not in VALID_RULES:
                raise ValueError(f"Unknown rule '{rule}' for column {col_name} in table {name}")
            columns.append(
                ColumnRule(name=col_name, rule=rule, params=c.get("params") or {})
            )
        tables.append(TableConfig(name=name, columns=columns))

    default_rule = data.get("default_rule", "leave")
    if default_rule not in VALID_RULES:
        raise ValueError(f"Unknown default_rule '{default_rule}'")
    return AnonConfig(
        dump_format=data.get("dump_format", "postgres"),
        seed=data.get("seed"),
        default_rule=default_rule,
        tables=tables,
    )
