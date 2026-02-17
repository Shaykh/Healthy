"""Unit tests for anonymisation rules."""

import pytest
from anon_dump.engine.rules import get_rule_handler
from anon_dump.engine.rules.base import RuleContext


@pytest.fixture
def context() -> RuleContext:
    return RuleContext(seed=42)


def test_leave(context: RuleContext) -> None:
    h = get_rule_handler("leave")
    assert h("hello", "t", "c", {}, context) == "hello"
    assert h(None, "t", "c", {}, context) is None


def test_redact(context: RuleContext) -> None:
    h = get_rule_handler("redact")
    assert h("secret", "t", "c", {}, context) == "REDACTED"
    assert h("x", "t", "c", {"value": "X"}, context) == "X"


def test_constant(context: RuleContext) -> None:
    h = get_rule_handler("constant")
    assert h("anything", "t", "c", {"value": "fixed"}, context) == "fixed"


def test_mask(context: RuleContext) -> None:
    h = get_rule_handler("mask")
    assert h("12345678", "t", "c", {}, context) == "****5678"
    assert h("ab", "t", "c", {"visible_chars": 2}, context) == "**"
    assert h(None, "t", "c", {}, context) is None


def test_pseudonymise_deterministic(context: RuleContext) -> None:
    h = get_rule_handler("pseudonymise")
    a = h("user-1", "users", "id", {}, context)
    b = h("user-1", "users", "id", {}, context)
    assert a == b
    c = h("user-2", "users", "id", {}, context)
    assert a != c
    assert h(None, "t", "c", {}, context) is None


def test_pseudonymise_same_scope_same_value(context: RuleContext) -> None:
    h = get_rule_handler("pseudonymise")
    a = h("id1", "users", "id", {"scope": "user_id"}, context)
    b = h("id1", "orders", "user_id", {"scope": "user_id"}, context)
    assert a == b


def test_pseudonymise_integer_format(context: RuleContext) -> None:
    h = get_rule_handler("pseudonymise")
    out = h("1", "users", "id", {"scope": "user_id", "output_format": "integer"}, context)
    assert out is not None
    assert out.isdigit()
    assert int(out) <= 2**31 - 1
    # Same value same output
    assert h("1", "orders", "user_id", {"scope": "user_id", "output_format": "integer"}, context) == out


def test_fake_email(context: RuleContext) -> None:
    h = get_rule_handler("fake_email")
    out = h("real@example.com", "t", "c", {}, context)
    assert out is not None
    assert "@" in out
    assert "example.com" != out


def test_get_rule_handler_unknown_raises() -> None:
    with pytest.raises(ValueError, match="Unknown rule"):
        get_rule_handler("nonexistent")
