"""Rule handlers: one per anonymisation strategy."""

from .base import RuleHandler
from .leave import leave
from .redact import redact
from .constant import constant
from .mask import mask
from .pseudonymise import pseudonymise
from .faker_rules import fake_email, fake_name

_REGISTRY: dict[str, RuleHandler] = {
    "leave": leave,
    "redact": redact,
    "constant": constant,
    "mask": mask,
    "pseudonymise": pseudonymise,
    "fake_email": fake_email,
    "fake_name": fake_name,
}


def get_rule_handler(rule_name: str) -> RuleHandler:
    if rule_name not in _REGISTRY:
        raise ValueError(f"Unknown rule: {rule_name}")
    return _REGISTRY[rule_name]


__all__ = ["RuleHandler", "get_rule_handler"]
