/** Spec 014, CA-1 y CA-2: tokens de color completos y contraste WCAG AA en los temas claro y oscuro. */

const REQUIRED = [
  'bg', 'surface', 'surface-2', 'text', 'text-muted', 'border', 'border-strong',
  'primary', 'primary-hover', 'on-primary', 'primary-soft', 'primary-text',
  'accent', 'on-accent',
  'success-bg', 'success-text', 'warning-bg', 'warning-text',
  'danger', 'danger-bg', 'danger-text', 'info-bg', 'info-text', 'neutral-bg', 'neutral-text',
  'sidebar-bg', 'sidebar-text', 'sidebar-muted', 'sidebar-active-bg', 'focus',
];

/** [texto, fondo] que deben dar al menos 4,5:1. */
const TEXT_PAIRS: [string, string][] = [
  ['text', 'bg'], ['text', 'surface'], ['text', 'surface-2'],
  ['text-muted', 'bg'], ['text-muted', 'surface'],
  ['on-primary', 'primary'], ['on-primary', 'primary-hover'],
  ['primary-text', 'surface'], ['primary-text', 'bg'], ['primary-text', 'primary-soft'],
  ['on-accent', 'accent'],
  ['success-text', 'success-bg'], ['warning-text', 'warning-bg'], ['danger-text', 'danger-bg'],
  ['info-text', 'info-bg'], ['neutral-text', 'neutral-bg'], ['danger-text', 'surface'],
  ['sidebar-text', 'sidebar-bg'], ['sidebar-muted', 'sidebar-bg'], ['sidebar-text', 'sidebar-active-bg'],
];

/** [elemento, fondo] de componentes no textuales que deben dar al menos 3:1. */
const UI_PAIRS: [string, string][] = [
  ['border-strong', 'surface'], ['focus', 'surface'], ['focus', 'bg'],
];

async function readTokens(): Promise<string> {
  const mod = 'node:fs';
  const fs = (await import(/* @vite-ignore */ mod)) as { readFileSync(path: string, enc: string): string };
  return fs.readFileSync('src/styles/_tokens.scss', 'utf8');
}

function block(source: string, opener: RegExp): Record<string, string> {
  const match = opener.exec(source);
  if (!match) {
    return {};
  }
  const start = match.index + match[0].length;
  const body = source.slice(start, source.indexOf('}', start));
  const tokens: Record<string, string> = {};
  for (const [, name, value] of body.matchAll(/--ff-([a-z0-9-]+):\s*([^;]+);/g)) {
    tokens[name] = value.trim();
  }
  return tokens;
}

function luminance(hex: string): number {
  const value = hex.replace('#', '');
  const channels = [0, 2, 4].map((i) => parseInt(value.slice(i, i + 2), 16) / 255);
  const [r, g, b] = channels.map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export function contrast(a: string, b: string): number {
  const [l1, l2] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (l1 + 0.05) / (l2 + 0.05);
}

describe('Tokens de diseño (spec 014)', () => {
  let themes: Record<'claro' | 'oscuro', Record<string, string>>;

  beforeAll(async () => {
    const source = await readTokens();
    themes = {
      claro: block(source, /:root\s*\{/),
      oscuro: block(source, /@mixin dark-tokens\s*\{/),
    };
  });

  it('CA1_los temas claro y oscuro definen todos los tokens de color como #rrggbb', () => {
    for (const [name, tokens] of Object.entries(themes)) {
      for (const token of REQUIRED) {
        expect(tokens[token], `${name}: --ff-${token}`).toMatch(/^#[0-9a-fA-F]{6}$/);
      }
    }
  });

  it('CA2_todos los pares de texto cumplen AA (4,5:1) y los bordes y el foco 3:1', () => {
    const failures: string[] = [];
    for (const [name, tokens] of Object.entries(themes)) {
      for (const [pairs, min] of [[TEXT_PAIRS, 4.5], [UI_PAIRS, 3]] as const) {
        for (const [fg, bg] of pairs) {
          const ratio = tokens[fg] && tokens[bg] ? contrast(tokens[fg], tokens[bg]) : 0;
          if (ratio < min) {
            failures.push(`${name}: ${fg} sobre ${bg} = ${ratio.toFixed(2)}`);
          }
        }
      }
    }
    expect(failures).toEqual([]);
  });

  it('CA2_la fórmula de contraste es la de WCAG (negro sobre blanco = 21:1)', () => {
    expect(contrast('#000000', '#ffffff')).toBeCloseTo(21, 5);
  });
});
