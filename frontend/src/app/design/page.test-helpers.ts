/** Ayudas de test comunes para las pantallas (spec 014). */

/** Estado vacío de la pantalla: si tiene icono, su título y su texto. */
export function emptyState(page: HTMLElement): { icon: boolean; title?: string; text?: string } | null {
  const empty = page.querySelector('.empty-state');
  if (!empty) {
    return null;
  }
  return {
    icon: empty.querySelector('svg') !== null,
    title: empty.querySelector('h2')?.textContent?.trim(),
    text: empty.querySelector('p')?.textContent?.trim(),
  };
}

/** Tarjetas de resumen como pares [etiqueta, valor]. */
export function stats(page: HTMLElement): [string, string][] {
  return Array.from(page.querySelectorAll('.stat')).map((stat) => [
    stat.querySelector('.stat-label')?.textContent?.trim() ?? '',
    stat.querySelector('.stat-value')?.textContent?.replace(/\s+/g, ' ').trim() ?? '',
  ]);
}
