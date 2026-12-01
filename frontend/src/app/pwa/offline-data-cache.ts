import { Injectable } from '@angular/core';

/** Cachés del grupo de datos `driver` de ngsw-config.json (respuestas y su tabla de uso). */
const DRIVER_DATA = /:data:driver:/;

/**
 * Respuestas de la API que guarda el service worker para Mi ruta sin conexión (spec 020, CA-9).
 * Al cerrar sesión se vacían para que otra persona del mismo móvil no las vea.
 */
@Injectable({ providedIn: 'root' })
export class OfflineDataCache {
  async clear(): Promise<void> {
    const storage = (globalThis as { caches?: CacheStorage }).caches;
    if (!storage) {
      return;
    }

    try {
      const names = (await storage.keys()).filter((name) => DRIVER_DATA.test(name));
      for (const name of names) {
        // Se vacían en lugar de borrarlas: el service worker sigue usando la misma caché abierta,
        // y si se borrara seguiría sirviendo las respuestas desde ella hasta reiniciarse.
        const cache = await storage.open(name);
        for (const request of await cache.keys()) {
          await cache.delete(request);
        }
      }
    } catch {
      // Sin acceso a Cache Storage (modo privado): no hay nada guardado que borrar.
    }
  }
}
