"""Orchestrator: wire config, reader, engine, writer and run the pipeline."""

from collections.abc import Iterator
from pathlib import Path

from .config import load_config
from .dumps import get_reader, get_writer
from .dumps.base import DataStatement, DumpStatement
from .engine import AnonEngine


def run(
    config_path: Path,
    input_path: Path,
    output_path: Path,
    seed: int | None = None,
    dry_run: bool = False,
    encoding: str = "utf-8",
) -> None:
    """Load config, run reader -> engine -> writer. If dry_run, only validate and parse (no write)."""
    config = load_config(config_path)
    effective_seed = seed if seed is not None else config.seed
    reader_cls = get_reader(config.dump_format)
    writer_cls = get_writer(config.dump_format)
    engine = AnonEngine(config, seed=effective_seed)
    reader = reader_cls()

    def statement_stream() -> Iterator[DumpStatement]:
        for stmt in reader.read(input_path, encoding=encoding):
            if isinstance(stmt, DataStatement):
                yield engine.anonymise_data_statement(stmt)
            else:
                yield stmt

    if dry_run:
        for _ in statement_stream():
            pass
        return

    writer = writer_cls()
    writer.write(output_path, statement_stream(), encoding=encoding)
