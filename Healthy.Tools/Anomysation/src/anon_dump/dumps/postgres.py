"""PostgreSQL pg_dump plain SQL format: COPY ... FROM stdin and INSERT."""

import re
from pathlib import Path
from typing import Iterator

from .base import (
    DumpStatement,
    DataStatement,
    PassThroughStatement,
    DumpReader,
    DumpWriter,
)


# COPY table_name (col1, col2, ...) FROM stdin;
_COPY_FROM_RE = re.compile(
    r"^\s*COPY\s+(.+?)\s+\((.+?)\)\s+FROM\s+stdin\s*;\s*$",
    re.IGNORECASE,
)


def _unescape_copy_value(s: str) -> str | None:
    # In COPY format, \N as the whole value means NULL
    if s == "\\N":
        return None
    out: list[str] = []
    i = 0
    while i < len(s):
        if s[i] == "\\" and i + 1 < len(s):
            n = s[i + 1]
            if n == "N":
                return None  # \N only valid as whole value
            if n == "\\":
                out.append("\\")
            elif n == "t":
                out.append("\t")
            elif n == "n":
                out.append("\n")
            elif n == "r":
                out.append("\r")
            else:
                out.append(n)
            i += 2
        else:
            out.append(s[i])
            i += 1
    return "".join(out)


def _escape_copy_value(v: str | None) -> str:
    if v is None:
        return "\\N"
    out: list[str] = []
    for c in v:
        if c == "\\":
            out.append("\\\\")
        elif c == "\t":
            out.append("\\t")
        elif c == "\n":
            out.append("\\n")
        elif c == "\r":
            out.append("\\r")
        else:
            out.append(c)
    return "".join(out)


def _parse_insert_table_columns(line: str) -> tuple[str, list[str]] | None:
    # INSERT INTO "table" (a, b, c) VALUES ...
    # or INSERT INTO table (a, b, c) VALUES ...
    m = re.match(r"^\s*INSERT\s+INTO\s+(.+?)\s+\((.+?)\)\s+VALUES\s*", line, re.IGNORECASE | re.DOTALL)
    if not m:
        return None
    table_part = m.group(1).strip().strip('"')
    cols_part = m.group(2).strip()
    # Parse column list: "a","b" or a, b, c
    col_names: list[str] = []
    in_quote = False
    current: list[str] = []
    i = 0
    while i < len(cols_part):
        c = cols_part[i]
        if c == '"' and (i == 0 or cols_part[i - 1] != "\\"):
            in_quote = not in_quote
            i += 1
        elif in_quote:
            current.append(c)
            i += 1
        elif c in ", \t\n":
            if current:
                col_names.append("".join(current).strip('"'))
                current = []
            i += 1
        else:
            current.append(c)
            i += 1
    if current:
        col_names.append("".join(current).strip('"'))
    return table_part, col_names


def _parse_values_row(s: str) -> list[str | None]:
    """Parse one VALUES (...) row; returns list of raw SQL value strings (unquoted)."""
    out: list[str | None] = []
    i = 0
    n = len(s)
    while i < n:
        while i < n and s[i] in " \t,":
            i += 1
        if i >= n:
            break
        if s[i] == "N" and i + 4 <= n and s[i : i + 4].upper() == "NULL":
            # NULL (no quotes)
            j = i + 4
            while j < n and s[j] in " \t":
                j += 1
            if j < n and s[j] in ",)":
                out.append(None)
                i = j
                continue
        if s[i] == "'":
            # quoted string
            i += 1
            val: list[str] = []
            while i < n:
                if s[i] == "'":
                    if i + 1 < n and s[i + 1] == "'":
                        val.append("'")
                        i += 2
                    else:
                        i += 1
                        break
                elif s[i] == "\\":
                    if i + 1 < n:
                        val.append(s[i + 1])
                        i += 2
                    else:
                        val.append(s[i])
                        i += 1
                else:
                    val.append(s[i])
                    i += 1
            out.append("".join(val))
            continue
        # number or other token
        j = i
        while j < n and s[j] not in ",)":
            j += 1
        tok = s[i:j].strip()
        if tok.upper() == "NULL":
            out.append(None)
        else:
            out.append(tok)
        i = j
    return out


class PostgresReader(DumpReader):
    """Read pg_dump plain SQL: COPY ... FROM stdin and INSERT INTO ... VALUES."""

    def read(self, path: Path, encoding: str = "utf-8") -> Iterator[DumpStatement]:
        with path.open(encoding=encoding, errors="replace") as f:
            for stmt in self._read_stream(f):
                yield stmt

    def _read_stream(self, f: Iterator[str]) -> Iterator[DumpStatement]:
        lines: list[str] = []
        for line in f:
            if line.endswith("\n"):
                line = line[:-1]
            # COPY ... FROM stdin;
            m = _COPY_FROM_RE.match(line)
            if m:
                # Emit any previous pass-through
                if lines:
                    yield PassThroughStatement(raw_lines=lines)
                    lines = []
                table_name = m.group(1).strip().strip('"')
                cols_str = m.group(2).strip()
                col_names = [c.strip().strip('"') for c in re.split(r"\s*,\s*", cols_str)]
                data_rows: list[list[str | None]] = []
                for data_line in f:
                    if data_line.endswith("\n"):
                        data_line = data_line[:-1]
                    if data_line.strip() == "\\.":
                        break
                    parts = data_line.split("\t")
                    row: list[str | None] = []
                    for p in parts:
                        row.append(_unescape_copy_value(p))
                    data_rows.append(row)
                yield DataStatement(table_name=table_name, column_names=col_names, rows=data_rows)
                continue

            # INSERT INTO ... (cols) VALUES (...), (...);
            insert_info = _parse_insert_table_columns(line)
            if insert_info:
                if lines:
                    yield PassThroughStatement(raw_lines=lines)
                    lines = []
                table_name, col_names = insert_info
                # Collect full statement (may be multi-line)
                stmt_lines = [line]
                paren_depth = line.count("(") - line.count(")")
                while paren_depth > 0:
                    next_line = next(f, "")
                    if next_line.endswith("\n"):
                        next_line = next_line[:-1]
                    stmt_lines.append(next_line)
                    paren_depth += next_line.count("(") - next_line.count(")")
                full = " ".join(stmt_lines)
                # Extract VALUES (...), (...)
                vals_start = full.upper().find("VALUES") + 6
                rest = full[vals_start:].strip()
                if not rest.startswith("("):
                    continue
                rows: list[list[str | None]] = []
                i = 0
                while i < len(rest):
                    if rest[i] == "(":
                        i += 1
                        depth = 1
                        start = i
                        while i < len(rest) and depth > 0:
                            c = rest[i]
                            if c == "(":
                                depth += 1
                            elif c == ")":
                                depth -= 1
                            elif c == "'":
                                i += 1
                                while i < len(rest):
                                    if rest[i] == "'" and (i == 0 or rest[i - 1] != "'"):
                                        break
                                    if rest[i] == "\\":
                                        i += 1
                                    i += 1
                            i += 1
                        row_str = rest[start : i - 1]
                        rows.append(_parse_values_row(row_str))
                    else:
                        i += 1
                if rows:
                    yield DataStatement(table_name=table_name, column_names=col_names, rows=rows)
                continue

            lines.append(line + "\n")
        if lines:
            yield PassThroughStatement(raw_lines=lines)


class PostgresWriter(DumpWriter):
    """Write pg_dump-style output: pass-through as-is, data as COPY ... FROM stdin."""

    def write(
        self,
        path: Path,
        statements: Iterator[DumpStatement],
        encoding: str = "utf-8",
    ) -> None:
        with path.open("w", encoding=encoding, newline="") as out:
            for stmt in statements:
                if isinstance(stmt, PassThroughStatement):
                    for line in stmt.raw_lines:
                        out.write(line if line.endswith("\n") else line + "\n")
                elif isinstance(stmt, DataStatement):
                    # Emit COPY table (cols) FROM stdin; then data then \.
                    cols = ", ".join(f'"{c}"' for c in stmt.column_names)
                    out.write(f'COPY {stmt.table_name} ({cols}) FROM stdin;\n')
                    for row in stmt.rows:
                        out.write("\t".join(_escape_copy_value(v) for v in row) + "\n")
                    out.write("\\.\n")
