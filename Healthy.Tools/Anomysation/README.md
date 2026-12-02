# Anon-Dump : anonymisation de dumps de base de données pour le développement

Outil Python en ligne de commande (`anon-dump`) qui anonymise des dumps de base de données PostgreSQL (et, à terme, d'autres formats) pour pouvoir les utiliser en développement. Le projet est autonome : il ne fait pas partie des solutions .NET et aucun workflow de la CI ne l'exécute. Le code Python, ses commentaires et ses messages restent en anglais.

## Fonctionnalités

- **Piloté par la configuration** : un fichier YAML décrit les tables et les colonnes à anonymiser et la règle de chaque colonne ;
- **PostgreSQL d'abord** : format texte de `pg_dump` (instructions `COPY … FROM stdin` et `INSERT INTO … VALUES`) ;
- **Extensible** : motif d'adaptateurs pour d'autres formats (par exemple MySQL) avec peu de changements ;
- **Pseudonymisation déterministe** : la règle `pseudonymise` donne la même sortie pour la même entrée, la même graine et la même portée, ce qui préserve la cohérence des clés étrangères ;
- **Traitement au fil de l'eau** : le dump est lu instruction par instruction (les données sont traitées ligne à ligne), pour les fichiers volumineux.

## Prérequis

Python 3.10 ou plus récent (`requires-python` dans `pyproject.toml`). Dépendances d'exécution : `PyYAML` (6.0 ou plus) et `Faker` (22.0 ou plus). Dépendances de développement (extra `dev`) : `pytest` et `pytest-cov`.

## Installation

Depuis la racine du dépôt :

```bash
cd Healthy.Tools/Anomysation
pip install -e .
# ou avec les dépendances de développement : pip install -e ".[dev]"
```

La commande `anon-dump` est alors disponible (point d'entrée `anon_dump.cli:main`).

## Utilisation

```bash
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql
# Graine imposée (remplace celle du fichier de configuration) :
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql --seed 42
# Simulation : valide la configuration et analyse le dump, sans écrire de fichier de sortie
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql --dry-run
# Encodage des fichiers (utf-8 par défaut)
anon-dump --config rules.yaml --input dump.sql --output dump_anon.sql --encoding latin-1
```

| Option | Rôle |
| --- | --- |
| `--config`, `-c` | Fichier de configuration YAML (obligatoire) |
| `--input`, `-i` | Dump en entrée (obligatoire) |
| `--output`, `-o` | Dump anonymisé en sortie (obligatoire, y compris avec `--dry-run`) ; doit différer du fichier d'entrée |
| `--seed`, `-s` | Graine entière, prioritaire sur la clé `seed` du fichier de configuration |
| `--dry-run` | Valide la configuration et analyse le dump sans écrire la sortie |
| `--encoding` | Encodage des fichiers d'entrée et de sortie (`utf-8` par défaut) |

## Format de configuration (YAML)

Un exemple complet est dans `config/example_rules.yaml`.

```yaml
dump_format: postgres   # facultatif, postgres par défaut (seul format pris en charge)
seed: 12345            # facultatif, pour la reproductibilité
default_rule: leave    # facultatif : règle des colonnes non listées (leave par défaut)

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
        rule: pseudonymise   # même portée (scope) pour la cohérence des clés étrangères
      - name: notes
        rule: redact
```

La configuration est validée au chargement : une règle inconnue, une table ou une colonne sans `name`, une colonne sans `rule` ou une `default_rule` inconnue lèvent une erreur. Les noms de tables et de colonnes sont comparés sans tenir compte de la casse.

### Types de règles

| Règle | Description | Paramètres (facultatifs) |
| --- | --- | --- |
| `leave` | Aucun changement | aucun |
| `redact` | Remplace par une valeur fixe | `value` (`REDACTED` par défaut) |
| `constant` | Remplace par la valeur configurée | `value` (chaîne vide par défaut) |
| `mask` | Masque en partie : ne laisse visibles que les derniers caractères | `visible_chars` (4 par défaut), `char` (`*` par défaut) |
| `pseudonymise` | Jeton déterministe (même entrée, même sortie) | `scope` (partagé entre colonnes pour les clés étrangères ; par défaut `<table>.<colonne>`), `output_format` : `hex` (par défaut) ou `integer` |
| `fake_email` | Faux e-mail généré par Faker à partir de la graine | aucun |
| `fake_name` | Faux prénom ou faux nom | `type` : `first_name` (par défaut) ou `last_name` |

**Reproductibilité (à confirmer)** : `pseudonymise` est calculée par SHA-256 sur la graine, la portée et la valeur, donc reproductible d'une exécution à l'autre. Les règles `fake_email` et `fake_name` initialisent Faker avec `hash(...)` de Python sur une chaîne : cette fonction est salée par processus (`PYTHONHASHSEED`), si bien que la sortie de ces deux règles peut différer d'une exécution à l'autre même avec la même graine, sauf à fixer `PYTHONHASHSEED`. Ce comportement est déduit de la lecture du code (`engine/rules/faker_rules.py`) et n'a pas été exécuté lors de la rédaction de ce document.

## Structure du projet

```text
Anomysation/
├── pyproject.toml
├── requirements.txt
├── src/
│   └── anon_dump/
│       ├── cli.py              # Point d'entrée de la ligne de commande
│       ├── orchestrator.py     # Enchaîne configuration, lecteur, moteur, écrivain
│       ├── config/             # Chargement et schéma de la configuration
│       ├── engine/             # Moteur et règles (engine/rules/)
│       └── dumps/              # Adaptateurs de format (base.py, postgres.py)
├── tests/                      # unit/ et integration/ (pytest), jeux d'essai dans fixtures/
└── config/
    └── example_rules.yaml
```

## Tests

```bash
pip install -e ".[dev]"
pytest
```

`pytest` lit sa configuration dans `pyproject.toml` (`testpaths = ["tests"]`, `pythonpath = ["src"]`).

## Ajouter un autre format de base de données

Implémenter les interfaces de lecture et d'écriture de `dumps/base.py` (`DumpReader`, `DumpWriter`) dans un nouveau module (par exemple `dumps/mysql.py`), puis le déclarer dans `get_reader` et `get_writer` de `dumps/__init__.py`. La configuration et le moteur ne changent pas.
