"""End-to-end test: full pipeline on a Postgres dump fixture."""

import pytest
from pathlib import Path

from anon_dump.config import load_config
from anon_dump.dumps import get_reader, get_writer
from anon_dump.engine import AnonEngine
from anon_dump.dumps.base import DataStatement


TESTS_DIR = Path(__file__).resolve().parent.parent
FIXTURES = TESTS_DIR / "fixtures" / "postgres"


@pytest.fixture
def sample_dump_path() -> Path:
    p = FIXTURES / "sample.sql"
    if not p.exists():
        pytest.skip("fixtures/postgres/sample.sql not found")
    return p


@pytest.fixture
def rules_path() -> Path:
    p = FIXTURES / "rules.yaml"
    if not p.exists():
        pytest.skip("fixtures/postgres/rules.yaml not found")
    return p


def test_postgres_reader_parses_fixture(sample_dump_path: Path) -> None:
    reader = get_reader("postgres")()
    statements = list(reader.read(sample_dump_path))
    data_stmts = [s for s in statements if isinstance(s, DataStatement)]
    assert len(data_stmts) >= 1
    users = next(s for s in data_stmts if s.table_name == "users")
    assert users.column_names == ["id", "email", "first_name", "last_name"]
    assert len(users.rows) == 2
    assert users.rows[0][1] == "alice@example.com"


def test_postgres_e2e_anonymises_and_writes(
    sample_dump_path: Path, rules_path: Path, tmp_path: Path
) -> None:
    config = load_config(rules_path)
    reader = get_reader("postgres")()
    writer = get_writer("postgres")()
    engine = AnonEngine(config, seed=config.seed)

    def stream():
        for stmt in reader.read(sample_dump_path):
            if isinstance(stmt, DataStatement):
                yield engine.anonymise_data_statement(stmt)
            else:
                yield stmt

    output = tmp_path / "out.sql"
    writer.write(output, stream())

    content = output.read_text()
    assert "alice@example.com" not in content
    assert "Alice" not in content
    assert "Secret note" not in content
    assert "COPY users" in content
    assert "COPY orders" in content
    assert "\\." in content


def test_cli_dry_run(sample_dump_path: Path, rules_path: Path, tmp_path: Path) -> None:
    from anon_dump.orchestrator import run
    run(
        config_path=rules_path,
        input_path=sample_dump_path,
        output_path=tmp_path / "unused.out",
        dry_run=True,
    )
