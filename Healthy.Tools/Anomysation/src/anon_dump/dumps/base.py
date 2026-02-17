"""Abstract reader/writer interfaces for dump formats."""

from abc import ABC, abstractmethod
from dataclasses import dataclass
from pathlib import Path
from typing import Iterator


@dataclass
class DataStatement:
    """A data statement: table name, column names, rows of values (each value string or None)."""
    table_name: str
    column_names: list[str]
    rows: list[list[str | None]]


@dataclass
class PassThroughStatement:
    """Raw content to emit unchanged (e.g. CREATE TABLE, SET, COPY header)."""
    raw_lines: list[str]


# Union type for streamed statements
DumpStatement = DataStatement | PassThroughStatement


class DumpReader(ABC):
    """Reads a dump file and yields statements (data or pass-through)."""

    @abstractmethod
    def read(self, path: Path, encoding: str = "utf-8") -> Iterator[DumpStatement]:
        """Yield statements from the dump. Closes file when done."""
        ...


class DumpWriter(ABC):
    """Writes anonymised statements to a dump file."""

    @abstractmethod
    def write(
        self,
        path: Path,
        statements: Iterator[DumpStatement],
        encoding: str = "utf-8",
    ) -> None:
        """Consume statements and write to path. Data statements are assumed already anonymised."""
        ...
