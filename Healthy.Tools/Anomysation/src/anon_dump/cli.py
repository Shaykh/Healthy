"""CLI entrypoint for anon-dump."""

import argparse
import sys
from pathlib import Path

from .orchestrator import run


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Anonymise database dumps for development (PostgreSQL and more)."
    )
    parser.add_argument(
        "--config",
        "-c",
        type=Path,
        required=True,
        help="Path to YAML config file (tables and column rules).",
    )
    parser.add_argument(
        "--input",
        "-i",
        type=Path,
        required=True,
        help="Path to input dump file.",
    )
    parser.add_argument(
        "--output",
        "-o",
        type=Path,
        required=True,
        help="Path to output anonymised dump file.",
    )
    parser.add_argument(
        "--seed",
        "-s",
        type=int,
        default=None,
        help="Override seed for reproducibility (overrides config).",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Validate config and parse dump only; do not write output.",
    )
    parser.add_argument(
        "--encoding",
        type=str,
        default="utf-8",
        help="File encoding (default: utf-8).",
    )
    args = parser.parse_args()

    if not args.config.exists():
        print(f"Error: config file not found: {args.config}", file=sys.stderr)
        sys.exit(1)
    if not args.input.exists():
        print(f"Error: input file not found: {args.input}", file=sys.stderr)
        sys.exit(1)
    if not args.dry_run and args.output.exists() and args.output.resolve() == args.input.resolve():
        print("Error: output path must differ from input path.", file=sys.stderr)
        sys.exit(1)

    try:
        run(
            config_path=args.config,
            input_path=args.input,
            output_path=args.output,
            seed=args.seed,
            dry_run=args.dry_run,
            encoding=args.encoding,
        )
    except Exception as e:
        print(f"Error: {e}", file=sys.stderr)
        sys.exit(1)

    if args.dry_run:
        print("Dry run completed successfully (config and dump parsed).")
    else:
        print(f"Anonymised dump written to {args.output}.")


if __name__ == "__main__":
    main()
