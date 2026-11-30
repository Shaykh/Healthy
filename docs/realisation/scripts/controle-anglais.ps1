<#
.SYNOPSIS
    Signale les marqueurs anglais résiduels dans la documentation Markdown et les commentaires XML (///) du dépôt.

.DESCRIPTION
    Outil local de l'itération 08 (décision D10 du plan) ; il n'est pas branché en CI.
    Périmètre :
      - uniquement les fichiers suivis par git (git ls-files), *.md et *.cs ;
      - exclus : migrations EF (dossiers Migrations), planning/, docs/realisation/, CHANGELOG.md ;
      - Markdown : blocs de code (``` et ~~~), extraits `code`, URL et cibles de liens ignorés ;
      - C# : seules les lignes /// sont examinées ; les balises et leurs attributs (cref, name, langword...)
        et le contenu de <c>...</c> et <code>...</code> sont retirés avant la recherche.
    La recherche porte sur des mots entiers, sans tenir compte de la casse.
    Les occurrences légitimes sont justifiées dans controle-anglais.exceptions.txt (format décrit en tête de ce fichier).

.PARAMETER Path
    Dossier ou fichier à contrôler, absolu ou relatif au dossier courant. Par défaut : racine du dépôt.

.OUTPUTS
    Une ligne « fichier:ligne: texte » par occurrence non justifiée ; code de sortie 1 s'il en reste, 0 sinon.

.EXAMPLE
    pwsh docs/realisation/scripts/controle-anglais.ps1 Healthy.Billing
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string] $Path
)

$ErrorActionPreference = 'Stop'

# Marqueurs : mots anglais qui n'existent pas en français. Liste du plan (the, and, should, which, Gets, Returns,
# Represents, Adds, Creates, when, of), complétée de verbes et mots-outils fréquents des commentaires XML anglais.
$markers = @(
    'the', 'and', 'should', 'which', 'when', 'of',
    'gets', 'returns', 'represents', 'adds', 'creates',
    'sets', 'updates', 'deletes', 'contains', 'provides', 'defines', 'determines', 'configures',
    'registers', 'ensures', 'initializes', 'handles', 'validates', 'executes', 'specifies', 'indicates',
    'uses', 'throws', 'is', 'are', 'with', 'for', 'that', 'this', 'from', 'will', 'must', 'if', 'to', 'by'
)
$markerRegex = [regex]::new('\b(?:' + ($markers -join '|') + ')\b', 'IgnoreCase')

# Racine du dépôt : trois niveaux au-dessus du script (docs/realisation/scripts).
$root = (& git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Not inside a git repository.' }
$root = [IO.Path]::GetFullPath($root)

if ([string]::IsNullOrWhiteSpace($Path)) { $target = $root }
else {
    $resolved = Resolve-Path -LiteralPath $Path -ErrorAction Stop
    $target = [IO.Path]::GetFullPath($resolved.ProviderPath)
}
$relativeTarget = [IO.Path]::GetRelativePath($root, $target).Replace('\', '/')
if ($relativeTarget.StartsWith('..')) { throw "Path '$Path' is outside the repository." }
if ($relativeTarget -eq '.') { $relativeTarget = '' }

# Exclusions du périmètre (chemins relatifs, séparateur '/').
$excluded = [regex]::new('(^|/)Migrations/|^planning/|^docs/realisation/|(^|/)CHANGELOG\.md$')

# Exceptions justifiées : « motif => raison » ou « motif => chemin => raison » (voir le fichier).
$exceptions = @()
$exceptionFile = Join-Path $PSScriptRoot 'controle-anglais.exceptions.txt'
if (Test-Path -LiteralPath $exceptionFile) {
    $number = 0
    foreach ($raw in [IO.File]::ReadAllLines($exceptionFile)) {
        $number++
        $line = $raw.Trim()
        if ($line.Length -eq 0 -or $line.StartsWith('#')) { continue }
        $parts = $line -split ' => '
        if ($parts.Count -lt 2 -or $parts.Count -gt 3 -or ($parts[-1].Trim().Length -eq 0)) {
            throw "Invalid exception at line ${number}: a reason is mandatory ('pattern => [path =>] reason')."
        }
        $exceptions += [pscustomobject]@{
            Pattern = [regex]::new($parts[0].Trim(), 'IgnoreCase')
            Path    = $(if ($parts.Count -eq 3) { $parts[1].Trim() } else { '*' })
        }
    }
}

function Test-Exception([string] $file, [string] $text) {
    foreach ($e in $exceptions) {
        if ($file -like $e.Path -and $e.Pattern.IsMatch($text)) { return $true }
    }
    return $false
}

# Texte à examiner pour une ligne Markdown (hors blocs de code, gérés par l'appelant).
function Get-MarkdownText([string] $line) {
    $t = [regex]::Replace($line, '``[^`]*``|`[^`]*`', ' ')            # extraits de code
    $t = [regex]::Replace($t, '\]\([^)]*\)', ']')                      # cibles de liens
    $t = [regex]::Replace($t, '<?https?://[^\s>)]+>?', ' ')            # URL
    $t = [regex]::Replace($t, '<[^>]+>', ' ')                          # balises HTML
    return $t
}

# Texte à examiner pour une ligne /// ; $state.InCode suit les blocs <c>/<code> sur plusieurs lignes.
function Get-XmlDocText([string] $line, $state) {
    $t = $line -replace '^\s*///', ''
    if ($state.InCode) {
        $close = [regex]::Match($t, '</(?:c|code)>')
        if (-not $close.Success) { return '' }
        $t = $t.Substring($close.Index + $close.Length)
        $state.InCode = $false
    }
    $t = [regex]::Replace($t, '<(c|code)\b[^>]*>.*?</\1>', ' ')        # code sur une ligne
    $open = [regex]::Match($t, '<(?:c|code)\b[^>]*>')
    if ($open.Success) { $t = $t.Substring(0, $open.Index); $state.InCode = $true }
    $t = [regex]::Replace($t, '<[^>]*>', ' ')                          # balises et attributs (cref, name, langword)
    $t = [regex]::Replace($t, '&\w+;', ' ')                            # entités XML
    $t = [regex]::Replace($t, '``[^`]*``|`[^`]*`', ' ')                # éventuels extraits entre accents graves
    return $t
}

$files = & git -C $root ls-files -- $(if ($relativeTarget) { $relativeTarget } else { '.' })
$findings = [System.Collections.Generic.List[string]]::new()

foreach ($file in $files) {
    if ($excluded.IsMatch($file)) { continue }
    $isMarkdown = $file.EndsWith('.md', [StringComparison]::OrdinalIgnoreCase)
    $isCSharp = $file.EndsWith('.cs', [StringComparison]::OrdinalIgnoreCase)
    if (-not ($isMarkdown -or $isCSharp)) { continue }
    $full = Join-Path $root $file
    if (-not (Test-Path -LiteralPath $full)) { continue }

    $lines = [IO.File]::ReadAllLines($full)
    $inFence = $false
    $state = [pscustomobject]@{ InCode = $false }

    for ($i = 0; $i -lt $lines.Length; $i++) {
        $line = $lines[$i]
        if ($isMarkdown) {
            if ($line -match '^\s*(```|~~~)') { $inFence = -not $inFence; continue }
            if ($inFence) { continue }
            $text = Get-MarkdownText $line
        }
        else {
            if ($line -notmatch '^\s*///') { $state.InCode = $false; continue }
            $text = Get-XmlDocText $line $state
        }
        if (-not $markerRegex.IsMatch($text)) { continue }
        if (Test-Exception $file $line) { continue }
        $findings.Add(('{0}:{1}: {2}' -f $file, ($i + 1), $line.Trim()))
    }
}

$findings
if ($findings.Count -gt 0) { exit 1 }
exit 0
