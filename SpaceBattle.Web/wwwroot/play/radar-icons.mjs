const iconFile = /^[a-zA-Z0-9][a-zA-Z0-9.-]*\.(?:png|webp)$/;
const directory = new URL('.', import.meta.url);

export function radarIconEntries(manifest) {
    if (!manifest || typeof manifest !== 'object' || Array.isArray(manifest)) return [];
    return Object.entries(manifest).filter(([kind, file]) => kind && typeof file === 'string' && iconFile.test(file));
}

export async function loadRadarIcons(show) {
    try {
        const response = await fetch(new URL('radar-icons.json', directory), { cache: 'no-cache' });
        if (!response.ok) return;
        for (const [kind, file] of radarIconEntries(await response.json())) {
            const image = new Image();
            image.onload = () => show(kind, image);
            image.src = new URL(file, directory).href;
        }
    } catch {
        // The standard icons are available when the manifest cannot be loaded.
    }
}
