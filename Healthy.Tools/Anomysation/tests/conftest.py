"""Pytest fixtures and shared test data."""

import pytest
from pathlib import Path

from anon_dump.config import load_config, AnonConfig

# Base paths
TESTS_DIR = Path(__file__).resolve().parent
FIXTURES_DIR = TESTS_DIR / "fixtures"
CONFIG_DIR = TESTS_DIR.parent / "config"


@pytest.fixture
def fixtures_dir() -> Path:
    return FIXTURES_DIR


@pytest.fixture
def postgres_fixtures_dir(fixtures_dir: Path) -> Path:
    return fixtures_dir / "postgres"


@pytest.fixture
def example_config_path() -> Path:
    p = CONFIG_DIR / "example_rules.yaml"
    if not p.exists():
        pytest.skip("example_rules.yaml not found")
    return p


@pytest.fixture
def example_config(example_config_path: Path) -> AnonConfig:
    return load_config(example_config_path)
