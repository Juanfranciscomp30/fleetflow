/** Spec 020, CA-1 y CA-2: manifest, iconos y configuración del service worker. */

interface Fs {
  readFileSync(path: string, enc?: string): string | Uint8Array;
  existsSync(path: string): boolean;
}

async function fs(): Promise<Fs> {
  const mod = 'node:fs';
  return (await import(/* @vite-ignore */ mod)) as Fs;
}

async function json<T>(path: string): Promise<T> {
  return JSON.parse((await fs()).readFileSync(path, 'utf8') as string) as T;
}

/** Ancho y alto de un PNG leídos de su cabecera IHDR. */
async function pngSize(path: string): Promise<[number, number]> {
  const bytes = (await fs()).readFileSync(path) as Uint8Array;
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  expect(view.getUint32(0)).toBe(0x89504e47);
  return [view.getUint32(16), view.getUint32(20)];
}

interface ManifestIcon {
  src: string;
  sizes: string;
  type: string;
  purpose?: string;
}

interface Manifest {
  name: string;
  short_name: string;
  lang: string;
  start_url: string;
  scope: string;
  display: string;
  theme_color: string;
  background_color: string;
  icons: ManifestIcon[];
}

describe('PWA: manifest e iconos (spec 020, CA-1)', () => {
  it('CA1_el_manifest_tiene_los_campos_que_piden_Android_e_iOS', async () => {
    const manifest = await json<Manifest>('public/manifest.webmanifest');

    expect(manifest).toMatchObject({
      name: 'FleetFlow',
      short_name: 'FleetFlow',
      lang: 'es',
      start_url: '/',
      scope: '/',
      display: 'standalone',
      theme_color: '#0b2327',
      background_color: '#0b2327',
    });
  });

  it('CA1_declara_iconos_de_192_y_512_any_y_512_maskable', async () => {
    const { icons } = await json<Manifest>('public/manifest.webmanifest');
    const has = (size: string, purpose: string) =>
      icons.some((i) => i.sizes === size && (i.purpose ?? 'any').split(' ').includes(purpose));

    expect(has('192x192', 'any')).toBe(true);
    expect(has('512x512', 'any')).toBe(true);
    expect(has('512x512', 'maskable')).toBe(true);
  });

  it('CA1_cada_icono_declarado_existe_con_el_tamano_que_dice', async () => {
    const { icons } = await json<Manifest>('public/manifest.webmanifest');

    for (const icon of icons) {
      const path = `public/${icon.src.replace(/^\//, '')}`;
      expect((await fs()).existsSync(path), path).toBe(true);
      const [w, h] = await pngSize(path);
      expect(`${w}x${h}`, path).toBe(icon.sizes);
    }
  });

  it('CA1_index_enlaza_el_manifest_y_el_apple_touch_icon_de_180', async () => {
    const html = (await fs()).readFileSync('src/index.html', 'utf8') as string;

    expect(html).toMatch(/<link rel="manifest" href="manifest.webmanifest"/);
    const touch = /<link rel="apple-touch-icon" href="([^"]+)"/.exec(html);
    expect(touch).not.toBeNull();
    expect(await pngSize(`public/${touch![1]}`)).toEqual([180, 180]);
    expect(html).toContain('name="apple-mobile-web-app-capable" content="yes"');
    expect(html).toContain('name="apple-mobile-web-app-title" content="FleetFlow"');
  });
});

interface NgswConfig {
  assetGroups: { name: string; installMode: string; resources: { files?: string[]; urls?: string[] } }[];
  dataGroups?: { name: string; urls: string[]; cacheConfig: { strategy: string; timeout?: string; maxAge: string; maxSize: number } }[];
}

describe('PWA: service worker (spec 020, CA-2 y CA-9)', () => {
  it('CA2_el_build_de_produccion_genera_el_service_worker_y_el_de_desarrollo_no', async () => {
    const angular = await json<{
      projects: { frontend: { architect: { build: { configurations: Record<string, { serviceWorker?: string }> } } } };
    }>('angular.json');
    const configs = angular.projects.frontend.architect.build.configurations;

    expect(configs['production'].serviceWorker).toBe('ngsw-config.json');
    expect(configs['development'].serviceWorker).toBeUndefined();
  });

  it('CA2_la_app_shell_se_precarga_y_no_se_cachean_teselas_de_OpenStreetMap', async () => {
    const config = await json<NgswConfig>('ngsw-config.json');
    const app = config.assetGroups.find((g) => g.name === 'app');

    expect(app?.installMode).toBe('prefetch');
    expect(app?.resources.files).toEqual(expect.arrayContaining(['/index.html', '/manifest.webmanifest', '/*.css', '/*.js']));
    expect(JSON.stringify(config)).not.toContain('openstreetmap');
  });

  it('CA9_solo_se_cachean_las_rutas_y_el_viaje_en_curso_del_conductor', async () => {
    const config = await json<NgswConfig>('ngsw-config.json');

    expect(config.dataGroups?.map((g) => g.name)).toEqual(['driver']);
    const driver = config.dataGroups![0];
    expect([...driver.urls].sort()).toEqual(['/api/routes/*/trips/current', '/api/routes/mine']);
    expect(driver.cacheConfig).toMatchObject({ strategy: 'freshness', timeout: '5s', maxAge: '12h', maxSize: 20 });
  });
});
