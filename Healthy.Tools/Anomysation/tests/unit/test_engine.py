"""Unit tests for anonymisation engine."""

import pytest
from anon_dump.config import AnonConfig
from anon_dump.config.schema import TableConfig, ColumnRule
from anon_dump.dumps.base import DataStatement
from anon_dump.engine import AnonEngine


@pytest.fixture
def simple_config() -> AnonConfig:
    return AnonConfig(
        seed=100,
        tables=[
            TableConfig(
                name="users",
                columns=[
                    ColumnRule("id", "pseudonymise"),
                    ColumnRule("email", "redact", {"value": "[EMAIL]"}),
                    ColumnRule("name", "leave"),
                ],
            ),
        ],
    )


def test_engine_anonymises_columns(simple_config: AnonConfig) -> None:
    engine = AnonEngine(simple_config)
    stmt = DataStatement(
        table_name="users",
        column_names=["id", "email", "name"],
        rows=[
            ["1", "a@b.com", "Alice"],
            ["2", "c@d.com", "Bob"],
        ],
    )
    out = engine.anonymise_data_statement(stmt)
    assert out.table_name == "users"
    assert out.column_names == ["id", "email", "name"]
    assert out.rows[0][1] == "[EMAIL]"
    assert out.rows[0][2] == "Alice"
    assert out.rows[1][1] == "[EMAIL]"
    assert out.rows[1][2] == "Bob"
    # Pseudonymise: same id -> same token
    assert out.rows[0][0] != "1"
    assert out.rows[1][0] != "2"
    assert len(out.rows[0][0]) == 16  # sha256 hex first 16


def test_engine_unknown_table_uses_default(simple_config: AnonConfig) -> None:
    simple_config.default_rule = "redact"
    engine = AnonEngine(simple_config)
    stmt = DataStatement(
        table_name="other_table",
        column_names=["x"],
        rows=[["secret"]],
    )
    out = engine.anonymise_data_statement(stmt)
    assert out.rows[0][0] == "REDACTED"
