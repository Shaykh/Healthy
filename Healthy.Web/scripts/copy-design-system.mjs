// Copie dans `.design-system/` les ressources statiques de Healthy.DesignSystem que l'application Angular publie en
// `assets` (polices web, logos). La CLI Angular refuse une entrée `assets` hors de l'espace de travail
// (« asset path must be within the workspace root »), d'où cette copie (Task 6, Step 1 ; README de la charte, point 1).
// Les feuilles de style (`dist/css`, `dist/scss`) sont lues directement dans Healthy.DesignSystem.
// Exécuté par `postinstall` (donc par `npm ci`) et avant chaque `build`, `start`, `test`.
import { cpSync, existsSync, mkdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const workspace = join(dirname(fileURLToPath(import.meta.url)), '..');
const designSystem = join(workspace, '..', 'Healthy.DesignSystem');
const target = join(workspace, '.design-system');

const copies = [
  [join(designSystem, 'fonts', 'web'), join(target, 'fonts')],
  [join(designSystem, 'assets', 'logos'), join(target, 'logos')],
];

for (const [source] of copies) {
  if (!existsSync(source)) {
    console.error(`Healthy.DesignSystem resource not found: ${source}`);
    process.exit(1);
  }
}

rmSync(target, { recursive: true, force: true });
mkdirSync(target, { recursive: true });
for (const [source, destination] of copies) {
  cpSync(source, destination, { recursive: true });
}
console.log('Healthy.DesignSystem resources copied to .design-system/');
