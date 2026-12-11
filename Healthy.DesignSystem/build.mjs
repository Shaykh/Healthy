// Génère les sorties de la charte Healthy (Vitalité) à partir des jetons DTCG de tokens/.
// Style Dictionary résout les références ({palette.forest.700}) ; ce script met ensuite en forme
// les sorties pour le web (CSS, SCSS, Angular Material 3) et pour .NET MAUI (XAML).
// Usage : npm run build   (génère dist/)
//         npm run check   (génère puis vérifie les contrastes ; code de sortie 1 en cas d'échec)
import StyleDictionary from 'style-dictionary';
import { mkdir, writeFile, rm } from 'node:fs/promises';

const DIST = 'dist';
const HEADER = 'Fichier généré par Healthy.DesignSystem/build.mjs depuis tokens/ : ne pas modifier à la main.';

/** Résout un jeu de fichiers sources et renvoie la liste à plat des jetons (valeurs résolues). */
async function resolve(sources) {
  const sd = new StyleDictionary({
    source: sources,
    log: { verbosity: 'silent', warnings: 'disabled' },
    platforms: { flat: { transforms: ['name/kebab'] } },
  });
  // getPlatformTokens renvoie { tokens, allTokens } : allTokens est déjà la liste à plat.
  const { allTokens } = await sd.getPlatformTokens('flat');
  return allTokens;
}

const common = ['tokens/primitives/**/*.json'];
const light = await resolve([...common, 'tokens/semantic/light.json', 'tokens/density/comfortable.json']);
const dark = await resolve([...common, 'tokens/semantic/dark.json']);
const compact = await resolve([...common, 'tokens/semantic/light.json', 'tokens/density/compact.json']);

const isSemantic = (t) => t.path[0] === 'color';
const isDensity = (t) => t.path[0] === 'density';
const byPath = (list) => Object.fromEntries(list.map((t) => [t.path.join('.'), t]));
const L = byPath(light);
const D = byPath(dark);

// ---------- Mise en forme des valeurs ----------
const cssValue = (t) => {
  const v = t.$value;
  switch (t.$type) {
    case 'fontFamily':
      return v.map((f) => (/\s/.test(f) ? `'${f}'` : f)).join(', ');
    case 'cubicBezier':
      return `cubic-bezier(${v.join(', ')})`;
    case 'typography':
      return null; // décomposé en propriétés distinctes (voir cssDecls)
    default:
      return String(v);
  }
};
const cssDecls = (list, prefix = '--hy-') =>
  list.flatMap((t) => {
    const name = prefix + t.path.join('-');
    if (t.$type === 'typography') {
      const v = t.$value;
      const fam = Array.isArray(v.fontFamily) ? cssValue({ $type: 'fontFamily', $value: v.fontFamily }) : v.fontFamily;
      return [
        `  ${name}-font-family: ${fam};`,
        `  ${name}-font-size: ${v.fontSize};`,
        `  ${name}-line-height: ${v.lineHeight};`,
        `  ${name}-font-weight: ${v.fontWeight};`,
        `  ${name}-letter-spacing: ${v.letterSpacing};`,
        `  ${name}: ${v.fontWeight} ${v.fontSize}/${v.lineHeight} ${fam};`,
      ];
    }
    return [`  ${name}: ${cssValue(t)};`];
  });

await rm(DIST, { recursive: true, force: true });
for (const d of ['css', 'scss', 'maui', 'json']) await mkdir(`${DIST}/${d}`, { recursive: true });

// ---------- CSS : variables --hy-* ----------
const nonSemantic = light.filter((t) => !isSemantic(t) && !isDensity(t));
const css = `/* ${HEADER} */
/*
 * Thème : clair par défaut ; sombre avec data-theme="dark" sur <html>, ou selon le système
 * (prefers-color-scheme) tant que data-theme="light" n'est pas forcé.
 * Densité : confortable par défaut (grand public) ; compacte avec data-density="compact"
 * (backoffice, applications professionnelles).
 */
:root {
${cssDecls(nonSemantic).join('\n')}
${cssDecls(light.filter(isSemantic)).join('\n')}
${cssDecls(light.filter(isDensity)).join('\n')}
  color-scheme: light;
}

[data-theme='dark'] {
${cssDecls(dark.filter(isSemantic)).join('\n')}
  color-scheme: dark;
}

@media (prefers-color-scheme: dark) {
  :root:not([data-theme='light']) {
${cssDecls(dark.filter(isSemantic)).map((l) => '  ' + l).join('\n')}
    color-scheme: dark;
  }
}

[data-density='compact'] {
${cssDecls(compact.filter(isDensity)).join('\n')}
}

@media (prefers-reduced-motion: reduce) {
  :root {
    --hy-motion-duration-fast: 0ms;
    --hy-motion-duration-base: 0ms;
    --hy-motion-duration-slow: 0ms;
  }
}
`;
await writeFile(`${DIST}/css/healthy-tokens.css`, css);

// ---------- Polices (@font-face), auto-hébergées ----------
const RANGES = {
  latin:
    'U+0000-00FF, U+0131, U+0152-0153, U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-206F, U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD',
  'latin-ext':
    'U+0100-02BA, U+02BD-02C5, U+02C7-02CC, U+02CE-02D7, U+02DD-02FF, U+0304, U+0308, U+0329, U+1D00-1DBF, U+1E00-1E9F, U+1EF2-1EFF, U+2020, U+20A0-20AB, U+20AD-20C0, U+2113, U+2C60-2C7F, U+A720-A7FF',
};
const faces = [
  ['Lexend', 'lexend', [400, 500, 600, 700]],
  ['Atkinson Hyperlegible Next', 'atkinson-hyperlegible-next', [400, 500, 700]],
];
const fontFace = (base) =>
  faces
    .flatMap(([family, file, weights]) =>
      weights.flatMap((w) =>
        Object.entries(RANGES).map(
          ([sub, range]) => `@font-face {
  font-family: '${family}';
  font-style: normal;
  font-weight: ${w};
  font-display: swap;
  src: url('${base}/${file}-${sub}-${w}.woff2') format('woff2');
  unicode-range: ${range};
}`,
        ),
      ),
    )
    .join('\n');
await writeFile(`${DIST}/css/healthy-fonts.css`, `/* ${HEADER} */\n/* Polices sous licence SIL OFL 1.1 (voir fonts/). Chemins relatifs à dist/css/. */\n${fontFace('../../fonts/web')}\n`);
await writeFile(
  `${DIST}/scss/_fonts.scss`,
  `// ${HEADER}\n// Chemin des fichiers woff2, à surcharger : @use '.../fonts' with ($font-path: '/assets/fonts');\n$font-path: '/assets/fonts' !default;\n${fontFace('#{$font-path}')}\n`,
);

// ---------- SCSS : variables statiques (thème clair) ----------
const scssVar = (t) => {
  const name = '$hy-' + t.path.join('-');
  if (t.$type === 'typography') {
    const v = t.$value;
    return `${name}: (font-family: (${cssValue({ $type: 'fontFamily', $value: v.fontFamily })}), font-size: ${v.fontSize}, line-height: ${v.lineHeight}, font-weight: ${v.fontWeight}, letter-spacing: ${v.letterSpacing});`;
  }
  const v = cssValue(t);
  return `${name}: ${t.$type === 'fontFamily' ? `(${v})` : v};`;
};
await writeFile(
  `${DIST}/scss/_tokens.scss`,
  `// ${HEADER}\n// Valeurs statiques du thème clair et de la densité confortable. Pour un thème qui suit\n// le mode sombre à l'exécution, utiliser plutôt les variables CSS --hy-* (dist/css/healthy-tokens.css).\n${light.map(scssVar).join('\n')}\n`,
);

// ---------- SCSS : thème Angular Material 3 ----------
// Les variables système --mat-sys-* sont redirigées vers les variables --hy-* : le mode sombre
// et la densité suivent donc data-theme et data-density sans recompiler le thème.
const sysMap = {
  primary: 'primary-default',
  'on-primary': 'text-on-primary',
  'primary-container': 'primary-container',
  'on-primary-container': 'primary-on-container',
  'inverse-primary': null,
  secondary: 'accent-default',
  'on-secondary': 'text-on-accent',
  'secondary-container': 'accent-container',
  'on-secondary-container': 'accent-on-container',
  tertiary: 'info-solid',
  'on-tertiary': 'text-inverse',
  'tertiary-container': 'info-container',
  'on-tertiary-container': 'info-text',
  error: 'danger-solid',
  'on-error': 'text-inverse',
  'error-container': 'danger-container',
  'on-error-container': 'danger-text',
  background: 'surface-canvas',
  'on-background': 'text-primary',
  surface: 'surface-canvas',
  'on-surface': 'text-primary',
  'surface-variant': 'surface-subtle',
  'on-surface-variant': 'text-secondary',
  'surface-container-lowest': 'surface-default',
  'surface-container-low': 'surface-default',
  'surface-container': 'surface-default',
  'surface-container-high': 'surface-subtle',
  'surface-container-highest': 'surface-sunken',
  'surface-bright': 'surface-default',
  'surface-dim': 'surface-sunken',
  'inverse-surface': 'surface-inverse',
  'inverse-on-surface': 'text-inverse',
  outline: 'border-control',
  'outline-variant': 'border-default',
};
const sysLines = Object.entries(sysMap)
  .filter(([, v]) => v)
  .map(([k, v]) => `    --mat-sys-${k}: var(--hy-color-${v});`)
  .join('\n');
await writeFile(
  `${DIST}/scss/_material.scss`,
  `// ${HEADER}
// Thème Angular Material 3 aux couleurs de la charte Vitalité.
// Usage dans styles.scss :
//   @use '<chemin>/Healthy.DesignSystem/dist/scss/material' as hy;
//   @use '<chemin>/Healthy.DesignSystem/dist/scss/fonts' with ($font-path: '/fonts');
//   @include hy.theme($density: -1);   // -1 à -2 pour le backoffice, 0 pour le grand public
// et importer dist/css/healthy-tokens.css (angular.json, "styles").
@use '@angular/material' as mat;

@mixin theme($density: 0) {
  html {
    // Palette de départ : sert seulement aux nuances dérivées que Material calcule lui-même ;
    // les couleurs de rôle sont redéfinies juste après, à partir des jetons.
    @include mat.theme(
      (
        color: (theme-type: light, primary: mat.$green-palette, tertiary: mat.$blue-palette),
        typography: (
          brand-family: (Lexend, system-ui, 'Segoe UI', Roboto, sans-serif),
          plain-family: ('Atkinson Hyperlegible Next', system-ui, 'Segoe UI', Roboto, sans-serif),
          bold-weight: 600,
          medium-weight: 500,
          regular-weight: 400,
        ),
        density: $density,
      )
    );

${sysLines}
    --mat-sys-corner-extra-small: var(--hy-radius-xs);
    --mat-sys-corner-small: var(--hy-radius-sm);
    --mat-sys-corner-medium: var(--hy-radius-md);
    --mat-sys-corner-large: var(--hy-radius-lg);
    --mat-sys-corner-extra-large: var(--hy-radius-xl);
    // Boutons et onglets : police de marque (Lexend).
    --mat-sys-label-large-font: var(--hy-font-family-brand);
    --mat-sys-label-medium-font: var(--hy-font-family-brand);
    --mat-sys-title-large-font: var(--hy-font-family-brand);
    --mat-sys-title-medium-font: var(--hy-font-family-brand);

    font-family: var(--hy-font-family-data);
    background: var(--hy-color-surface-canvas);
    color: var(--hy-color-text-primary);
  }

  // Montants, identifiants et colonnes de tableau : chiffres tabulaires.
  .mat-mdc-table,
  .hy-numeric {
    font-family: var(--hy-font-family-data);
    font-variant-numeric: tabular-nums;
  }

  // Champ obligatoire : l'astérisque de Material (déduit de Validators.required) et celui des contrôles
  // hors Material (champ fichier, liste de pièces : classe hy-required-marker, aria-hidden) en rouge de danger.
  .mat-mdc-form-field-required-marker,
  .hy-required-marker {
    color: var(--hy-color-danger-text);
  }

  .hy-required-marker {
    margin-inline-start: var(--hy-space-4);
    font-weight: 600;
  }

  // Notifications (NotificationService de Healthy.Web, classes de panneau hd-snack--<gravité>) : une couleur de fond par gravité.
  .hd-snack--success {
    --mat-snack-bar-container-color: var(--hy-color-success-solid);
    --mat-snack-bar-supporting-text-color: var(--hy-color-text-inverse);
    --mat-snack-bar-button-color: var(--hy-color-text-inverse);
  }

  .hd-snack--info {
    --mat-snack-bar-container-color: var(--hy-color-info-solid);
    --mat-snack-bar-supporting-text-color: var(--hy-color-text-inverse);
    --mat-snack-bar-button-color: var(--hy-color-text-inverse);
  }

  .hd-snack--warn {
    --mat-snack-bar-container-color: var(--hy-color-warning-solid);
    --mat-snack-bar-supporting-text-color: var(--hy-color-warning-on-solid);
    --mat-snack-bar-button-color: var(--hy-color-warning-on-solid);
  }

  .hd-snack--error {
    --mat-snack-bar-container-color: var(--hy-color-danger-solid);
    --mat-snack-bar-supporting-text-color: var(--hy-color-text-inverse);
    --mat-snack-bar-button-color: var(--hy-color-text-inverse);
  }

  // Focus visible et épais (3 px), contrasté sur tous les fonds.
  :focus-visible {
    outline: var(--hy-border-width-focus) solid var(--hy-color-border-focus);
    outline-offset: 2px;
  }
}
`,
);

// ---------- .NET MAUI : ResourceDictionary ----------
const xmlEsc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const pascal = (path) => path.map((p) => p.split(/[-.]/).map((s) => s.charAt(0).toUpperCase() + s.slice(1)).join('')).join('');
const px = (v) => parseFloat(String(v)) * (String(v).endsWith('rem') ? 16 : 1);
const XMLNS = `xmlns="http://schemas.microsoft.com/dotnet/2021/maui"\n                    xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"`;

const colors = [];
for (const t of light.filter((x) => x.path[0] === 'palette')) colors.push(`    <Color x:Key="Hy${pascal(t.path.slice(1))}">${t.$value}</Color>`);
for (const t of light.filter(isSemantic)) {
  const k = pascal(t.path.slice(1));
  colors.push(`    <Color x:Key="Hy${k}Light">${t.$value}</Color>`);
  colors.push(`    <Color x:Key="Hy${k}Dark">${D[t.path.join('.')].$value}</Color>`);
}
await writeFile(
  `${DIST}/maui/HealthyColors.xaml`,
  `<?xml version="1.0" encoding="utf-8" ?>
<!-- ${HEADER} -->
<!-- Couleurs de la charte : palette (HyForest700…) et rôles par thème (HyPrimaryDefaultLight / …Dark).
     Dans les vues : {AppThemeBinding Light={StaticResource HyPrimaryDefaultLight}, Dark={StaticResource HyPrimaryDefaultDark}}
     (les styles de HealthyStyles.xaml le font déjà). -->
<ResourceDictionary ${XMLNS}>
${colors.join('\n')}
</ResourceDictionary>
`,
);

// Couleur de marque pour MSBuild : l'icône et l'écran de démarrage MAUI (MauiIcon, MauiSplashScreen) prennent leur couleur dans un
// attribut de projet, qui ne peut pas lire une ressource XAML. Cette propriété garde ces deux éléments liés au jeton (REV-10-004).
await writeFile(
  `${DIST}/maui/HealthyBrand.props`,
  `<?xml version="1.0" encoding="utf-8"?>
<!-- ${HEADER} -->
<!-- Couleur de marque (jeton color.primary.default, thème clair), importée par Healthy.Mobile/build/Maui.props :
     Color="$(HyBrandPrimary)" sur MauiIcon et MauiSplashScreen. -->
<Project>
  <PropertyGroup>
    <HyBrandPrimary>${L['color.primary.default'].$value}</HyBrandPrimary>
  </PropertyGroup>
</Project>
`,
);

const dims = [];
const C = byPath(compact);
for (const t of light.filter((x) => ['space', 'radius', 'border-width', 'icon'].includes(x.path[0])))
  dims.push(`    <x:Double x:Key="Hy${pascal(t.path)}">${px(t.$value)}</x:Double>`);
for (const t of light.filter(isDensity).filter((x) => x.$type === 'dimension')) {
  dims.push(`    <x:Double x:Key="Hy${pascal(t.path)}Comfortable">${px(t.$value)}</x:Double>`);
  dims.push(`    <x:Double x:Key="Hy${pascal(t.path)}Compact">${px(C[t.path.join('.')].$value)}</x:Double>`);
}
const typoTokens = light.filter((x) => x.$type === 'typography' && x.path[0] === 'typography');
for (const t of typoTokens) {
  const v = t.$value;
  dims.push(`    <x:Double x:Key="Hy${pascal(t.path)}FontSize">${px(v.fontSize)}</x:Double>`);
}
const mauiFont = (fam, w) => {
  const base = fam.startsWith('Lexend') ? 'Lexend' : 'Atkinson';
  const name = { 400: 'Regular', 500: 'Medium', 600: 'SemiBold', 700: 'Bold' }[w] ?? 'Regular';
  return base === 'Atkinson' && w === 600 ? 'AtkinsonBold' : `${base}${name}`;
};
await writeFile(
  `${DIST}/maui/HealthyTokens.xaml`,
  `<?xml version="1.0" encoding="utf-8" ?>
<!-- ${HEADER} -->
<!-- Dimensions en unités indépendantes de la densité (1 px de la charte = 1 unité MAUI).
     Densité : suffixe Comfortable (grand public) ou Compact (applications professionnelles). -->
<ResourceDictionary ${XMLNS}>
${dims.join('\n')}
    <x:String x:Key="HyFontBrand">LexendRegular</x:String>
    <x:String x:Key="HyFontBrandMedium">LexendMedium</x:String>
    <x:String x:Key="HyFontBrandSemiBold">LexendSemiBold</x:String>
    <x:String x:Key="HyFontBrandBold">LexendBold</x:String>
    <x:String x:Key="HyFontData">AtkinsonRegular</x:String>
    <x:String x:Key="HyFontDataMedium">AtkinsonMedium</x:String>
    <x:String x:Key="HyFontDataBold">AtkinsonBold</x:String>
</ResourceDictionary>
`,
);

const ab = (k) => `{AppThemeBinding Light={StaticResource Hy${k}Light}, Dark={StaticResource Hy${k}Dark}}`;
const labelStyles = typoTokens
  .map((t) => {
    const v = t.$value;
    const fam = Array.isArray(v.fontFamily) ? v.fontFamily[0] : String(v.fontFamily);
    const lh = (px(v.lineHeight) / px(v.fontSize)).toFixed(2);
    return `    <Style x:Key="Hy${pascal(t.path.slice(1))}" TargetType="Label">
        <Setter Property="FontFamily" Value="${mauiFont(fam, v.fontWeight)}" />
        <Setter Property="FontSize" Value="${px(v.fontSize)}" />
        <Setter Property="LineHeight" Value="${lh}" />
        <Setter Property="TextColor" Value="${ab('TextPrimary')}" />
    </Style>`;
  })
  .join('\n');
await writeFile(
  `${DIST}/maui/HealthyStyles.xaml`,
  `<?xml version="1.0" encoding="utf-8" ?>
<!-- ${HEADER} -->
<!-- Styles de base. Fusionner après HealthyColors.xaml et HealthyTokens.xaml (voir README).
     Les styles implicites (sans x:Key) s'appliquent à tous les contrôles de l'application ;
     les styles nommés (HyH1, HyBody…) s'appliquent avec Style="{StaticResource HyH1}". -->
<ResourceDictionary ${XMLNS}>
${labelStyles}

    <Style TargetType="ContentPage" ApplyToDerivedTypes="True">
        <Setter Property="BackgroundColor" Value="${ab('SurfaceCanvas')}" />
    </Style>

    <Style TargetType="Label">
        <Setter Property="FontFamily" Value="LexendRegular" />
        <Setter Property="FontSize" Value="16" />
        <Setter Property="TextColor" Value="${ab('TextPrimary')}" />
    </Style>

    <!-- Bouton principal : une seule action principale par écran. -->
    <Style TargetType="Button">
        <Setter Property="FontFamily" Value="LexendSemiBold" />
        <Setter Property="FontSize" Value="16" />
        <Setter Property="TextColor" Value="${ab('TextOnPrimary')}" />
        <Setter Property="BackgroundColor" Value="${ab('PrimaryDefault')}" />
        <Setter Property="CornerRadius" Value="10" />
        <Setter Property="Padding" Value="20,0" />
        <Setter Property="MinimumHeightRequest" Value="{StaticResource HyDensityTouchTargetComfortable}" />
        <Setter Property="MinimumWidthRequest" Value="{StaticResource HyDensityTouchTargetComfortable}" />
        <Setter Property="VisualStateManager.VisualStateGroups">
            <VisualStateGroupList>
                <VisualStateGroup x:Name="CommonStates">
                    <VisualState x:Name="Normal" />
                    <VisualState x:Name="Pressed">
                        <VisualState.Setters>
                            <Setter Property="BackgroundColor" Value="${ab('PrimaryPressed')}" />
                        </VisualState.Setters>
                    </VisualState>
                    <VisualState x:Name="Disabled">
                        <VisualState.Setters>
                            <Setter Property="BackgroundColor" Value="${ab('SurfaceSunken')}" />
                            <Setter Property="TextColor" Value="${ab('TextMuted')}" />
                        </VisualState.Setters>
                    </VisualState>
                </VisualStateGroup>
            </VisualStateGroupList>
        </Setter>
    </Style>

    <Style x:Key="HySecondaryButton" TargetType="Button">
        <Setter Property="FontFamily" Value="LexendSemiBold" />
        <Setter Property="FontSize" Value="16" />
        <Setter Property="TextColor" Value="${ab('PrimaryDefault')}" />
        <Setter Property="BackgroundColor" Value="Transparent" />
        <Setter Property="BorderColor" Value="${ab('PrimaryDefault')}" />
        <Setter Property="BorderWidth" Value="2" />
        <Setter Property="CornerRadius" Value="10" />
        <Setter Property="Padding" Value="20,0" />
        <Setter Property="MinimumHeightRequest" Value="{StaticResource HyDensityTouchTargetComfortable}" />
    </Style>

    <Style x:Key="HyDangerButton" TargetType="Button">
        <Setter Property="FontFamily" Value="LexendSemiBold" />
        <Setter Property="FontSize" Value="16" />
        <Setter Property="TextColor" Value="${ab('TextInverse')}" />
        <Setter Property="BackgroundColor" Value="${ab('DangerSolid')}" />
        <Setter Property="CornerRadius" Value="10" />
        <Setter Property="Padding" Value="20,0" />
        <Setter Property="MinimumHeightRequest" Value="{StaticResource HyDensityTouchTargetComfortable}" />
    </Style>

    <Style TargetType="Entry">
        <Setter Property="FontFamily" Value="AtkinsonRegular" />
        <Setter Property="FontSize" Value="16" />
        <Setter Property="TextColor" Value="${ab('TextPrimary')}" />
        <Setter Property="PlaceholderColor" Value="${ab('TextMuted')}" />
        <Setter Property="MinimumHeightRequest" Value="{StaticResource HyDensityControlHeightComfortable}" />
    </Style>

    <Style TargetType="Border" x:Key="HyCard">
        <Setter Property="BackgroundColor" Value="${ab('SurfaceDefault')}" />
        <Setter Property="Stroke" Value="${ab('BorderSubtle')}" />
        <Setter Property="StrokeThickness" Value="1" />
        <Setter Property="StrokeShape" Value="RoundRectangle 16" />
        <Setter Property="Padding" Value="16" />
    </Style>
</ResourceDictionary>
`,
);

// ---------- JSON à plat (outils, Design System navigable) ----------
const flat = (list) => Object.fromEntries(list.map((t) => [t.path.join('.'), t.$value]));
await writeFile(`${DIST}/json/tokens.light.json`, JSON.stringify(flat(light), null, 2) + '\n');
await writeFile(`${DIST}/json/tokens.dark.json`, JSON.stringify(flat(dark.filter(isSemantic)), null, 2) + '\n');

// ---------- Vérification des contrastes (WCAG 2.2) ----------
const lin = (c) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
const lum = (hex) => {
  const [r, g, b] = [1, 3, 5].map((i) => lin(parseInt(hex.slice(i, i + 2), 16) / 255));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const ratio = (a, b) => {
  const [x, y] = [lum(a), lum(b)].sort((m, n) => n - m);
  return (x + 0.05) / (y + 0.05);
};
// [premier plan, arrière-plan, seuil] : 7 = AAA (usage en extérieur), 4.5 = AA texte, 3 = composants d'interface.
const PAIRS = [
  ['text.primary', 'surface.canvas', 7], ['text.primary', 'surface.default', 7], ['text.primary', 'surface.subtle', 7],
  ['text.secondary', 'surface.default', 7], ['text.secondary', 'surface.canvas', 7],
  ['text.muted', 'surface.default', 4.5], ['text.muted', 'surface.canvas', 4.5],
  ['text.link', 'surface.default', 7], ['text.accent', 'surface.default', 4.5],
  ['text.on-primary', 'primary.default', 7], ['text.on-primary', 'primary.hover', 7], ['text.on-accent', 'accent.default', 4.5],
  ['primary.on-container', 'primary.container', 7], ['accent.on-container', 'accent.container', 7],
  ['border.control', 'surface.default', 3], ['border.focus', 'surface.default', 3], ['border.focus', 'surface.canvas', 3],
  ['success.text', 'success.container', 4.5], ['warning.text', 'warning.container', 4.5],
  ['danger.text', 'danger.container', 4.5], ['info.text', 'info.container', 4.5],
  ['success.text', 'surface.default', 4.5], ['warning.text', 'surface.default', 4.5],
  ['danger.text', 'surface.default', 4.5], ['info.text', 'surface.default', 4.5],
  ['warning.on-solid', 'warning.solid', 4.5],
  ['text.inverse', 'danger.solid', 4.5], ['text.inverse', 'success.solid', 4.5], ['text.inverse', 'info.solid', 4.5],
];
const report = [];
let failures = 0;
for (const [mode, M] of [['clair', L], ['sombre', D]]) {
  for (const [fg, bg, min] of PAIRS) {
    const r = ratio(M[`color.${fg}`].$value, M[`color.${bg}`].$value);
    const ok = r >= min;
    if (!ok) failures++;
    report.push(`| ${mode} | ${fg} | ${bg} | ${r.toFixed(2)} | ${min} | ${ok ? 'OK' : 'ÉCHEC'} |`);
  }
}
await writeFile(
  `${DIST}/contrastes.md`,
  `<!-- ${HEADER} -->\n# Contrastes vérifiés (WCAG 2.2)\n\n| Thème | Premier plan | Arrière-plan | Ratio | Minimum | Résultat |\n| --- | --- | --- | --- | --- | --- |\n${report.join('\n')}\n`,
);
console.log(`dist/ généré ; contrastes : ${PAIRS.length * 2 - failures}/${PAIRS.length * 2} conformes.`);
if (process.argv.includes('--check') && failures > 0) process.exit(1);
