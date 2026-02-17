"""Dump format adapters: reader and writer per format."""

from .base import (
    DumpStatement,
    DataStatement,
    PassThroughStatement,
    DumpReader,
    DumpWriter,
)
from .postgres import PostgresReader, PostgresWriter


def get_reader(format_name: str) -> type[DumpReader]:
    if format_name == "postgres":
        return PostgresReader
    raise ValueError(f"Unknown dump format: {format_name}")


def get_writer(format_name: str) -> type[DumpWriter]:
    if format_name == "postgres":
        return PostgresWriter
    raise ValueError(f"Unknown dump format: {format_name}")


__all__ = [
    "DumpStatement",
    "DataStatement",
    "PassThroughStatement",
    "DumpReader",
    "DumpWriter",
    "PostgresReader",
    "PostgresWriter",
    "get_reader",
    "get_writer",
]
