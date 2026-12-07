// @ts-check
const eslint = require("@eslint/js");
const tseslint = require("typescript-eslint");
const angular = require("angular-eslint");

/**
 * Frontières du workspace (D2) : `shared` ne dépend d'aucune application, et une application n'importe pas une autre
 * application. Seules les bibliothèques partagées (alias `@healthy/shared/*`) sont communes.
 */
const APPS = ["backoffice", "patient-web", "pro-portal"];

const forbidImports = (names) => ({
  "no-restricted-imports": [
    "error",
    {
      patterns: names.map((name) => ({
        group: [`**/${name}`, `**/${name}/**`],
        message:
          "Forbidden import: shared must not depend on an application, and an application must not import another application (D2).",
      })),
    },
  ],
});

const boundaries = [
  { files: ["projects/shared/**/*.ts"], rules: forbidImports(APPS) },
  ...APPS.map((app) => ({
    files: [`projects/${app}/**/*.ts`],
    rules: forbidImports(APPS.filter((other) => other !== app)),
  })),
];

module.exports = tseslint.config(
  {
    // Client d'API généré par ng-openapi-gen (Task 7) : régénéré, jamais relu ni corrigé à la main.
    ignores: ["projects/shared/api/src/generated/**"],
  },
  {
    files: ["**/*.ts"],
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.recommended,
      ...tseslint.configs.stylistic,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      "@angular-eslint/directive-selector": [
        "error",
        {
          type: "attribute",
          prefix: "app",
          style: "camelCase",
        },
      ],
      "@angular-eslint/component-selector": [
        "error",
        {
          type: "element",
          prefix: "app",
          style: "kebab-case",
        },
      ],
    },
  },
  ...boundaries,
  // Les nouvelles applications (itération 10) utilisent le préfixe `hy` (charte, `ng generate application --prefix=hy`).
  ...["patient-web", "pro-portal"].map((app) => ({
    files: [`projects/${app}/**/*.ts`],
    rules: {
      "@angular-eslint/directive-selector": ["error", { type: "attribute", prefix: "hy", style: "camelCase" }],
      "@angular-eslint/component-selector": ["error", { type: "element", prefix: "hy", style: "kebab-case" }],
    },
  })),
  {
    files: ["**/*.html"],
    extends: [
      ...angular.configs.templateRecommended,
      ...angular.configs.templateAccessibility,
    ],
    rules: {},
  }
);
