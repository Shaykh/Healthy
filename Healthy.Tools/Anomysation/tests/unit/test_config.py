"""Unit tests for config loader."""

import pytest
from pathlib import Path

from anon_dump.config import load_config, AnonConfig
from anon_dump.config.schema import TableConfig, ColumnRule


def test_load_config_valid(tmp_path: Path) -> None:
    yaml = """
dump_format: postgres
seed: 1
default_rule: leave
tables:
  - name: users
    columns:
      - name: email
        rule: fake_email
      - name: id
        rule: pseudonymise
"""
    (tmp_path / "rules.yaml").write_text(yaml)
    config = load_config(tmp_path / "rules.yaml")
    assert config.dump_format == "postgres"
    assert config.seed == 1
    assert config.default_rule == "leave"
    assert len(config.tables) == 1
    assert config.tables[0].name == "users"
    assert len(config.tables[0].columns) == 2
    assert config.get_column_rule("users", "email") == ("fake_email", {})
    assert config.get_column_rule("users", "id") == ("pseudonymise", {})
    assert config.get_column_rule("users", "other") == ("leave", {})


def test_load_config_empty_raises(tmp_path: Path) -> None:
    (tmp_path / "empty.yaml").write_text("")
    with pytest.raises(ValueError, match="empty"):
        load_config(tmp_path / "empty.yaml")


def test_load_config_invalid_rule_raises(tmp_path: Path) -> None:
    yaml = """
tables:
  - name: t
    columns:
      - name: x
        rule: invalid_rule
"""
    (tmp_path / "bad.yaml").write_text(yaml)
    with pytest.raises(ValueError, match="Unknown rule"):
        load_config(tmp_path / "bad.yaml")


def test_get_table_config_case_insensitive() -> None:
    config = AnonConfig(tables=[TableConfig(name="Users", columns=[])])
    assert config.get_table_config("users") is not None
    assert config.get_table_config("USERS") is not None
