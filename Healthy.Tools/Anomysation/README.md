# Anon-Dump – Database dump anonymisation for dev

Anonymise PostgreSQL (and other) database dumps for use in development. Config-driven, deterministic, and extensible to other dump formats.

## Features

- **Config-driven**: YAML config defines which tables/columns to anonymise and how
- **PostgreSQL first**: Supports `pg_dump` plain SQL format
- **Extensible**: Adapter pattern for other DB dump formats (e.g. MySQL) with minimal changes
- **Deterministic**: Same seed + config → same output; pseudonymisation keeps FKs consistent
- **Streaming-friendly**: Processes dumps statement-by-statement to handle large files

## Installation

From the project root:

```bash
cd Healthy.Tools/Anomysation
pip install -e .
# or with dev deps: pip install -e ".[dev]"
```

## Usage

```bash
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql
# Optional: override seed for reproducibility
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql --seed 42
# Dry run (validate config and parse dump, no output file)
anon-dump --config rules.yaml --input dump.sql --dry-run
```

## Config format (YAML)

```yaml
dump_format: postgres   # optional, default postgres
seed: 12345            # optional, for reproducibility
default_rule: leave    # optional: leave | redact

tables:
  - name: users
    columns:
      - name: email
        rule: fake_email
      - name: first_name
        rule: fake_name
        params:
          type: first_name
      - name: last_name
        rule: fake_name
        params:
          type: last_name
      - name: id
        rule: pseudonymise
  - name: orders
    columns:
      - name: user_id
        rule: pseudonymise   # same scope for FK consistency
      - name: notes
        rule: redact
```

### Rule types

| Rule       | Description                    | Params (optional)                          |
|-----------|---------------------------------|--------------------------------------------|
| leave     | No change                       | -                                          |
| redact    | Replace with fixed value        | value (default "REDACTED")                 |
| constant  | Replace with configured value   | value                                      |
| mask      | Partially mask (e.g. show last 4)| visible_chars (default 4), char (default "*") |
| pseudonymise | Deterministic token (same in → same out) | scope (shared for FKs), output_format: hex \| integer |
| fake_email| Fake email (deterministic with seed) | -                                    |
| fake_name | Fake first/last name            | type: first_name \| last_name             |

## Project structure

```text
Anomysation/
├── pyproject.toml
├── src/
│   └── anon_dump/
│       ├── cli.py
│       ├── orchestrator.py
│       ├── config/
│       ├── engine/
│       └── dumps/
├── tests/
└── config/
    └── example_rules.yaml
```

## Adding another DB format

Implement the reader/writer interfaces in `dumps/base.py` in a new module (e.g. `dumps/mysql.py`) and register the format in `dumps/__init__.py`. Config and engine stay unchanged.
