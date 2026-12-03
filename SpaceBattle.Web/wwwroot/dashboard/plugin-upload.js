const base = new URL('plugins/', import.meta.url);
const panel = document.getElementById('plugin-upload-panel');
const form = document.getElementById('plugin-upload-form');
const button = form.querySelector('button[type=submit]');
const output = document.getElementById('plugin-upload-status');

async function prepare() {
    const response = await fetch(base, { cache: 'no-store' });
    if (!response.ok) return;
    const { maxBytes } = await response.json();
    panel.hidden = false;
    document.getElementById('plugin-upload-nav').hidden = false;
    form.addEventListener('submit', async event => {
        event.preventDefault();
        const file = form.elements.library.files[0];
        if (!file) return;
        if (!/\.dll$/i.test(file.name) || file.size > maxBytes) {
            output.textContent = `Выберите DLL размером до ${maxBytes / 1048576} МиБ.`;
            return;
        }
        output.textContent = 'Загружаю…';
        button.disabled = true;
        try {
            const url = new URL(encodeURIComponent(file.name), base);
            const response = await fetch(url, {
                method: 'POST',
                headers: { 'Content-Type': 'application/octet-stream', 'X-SpaceBattle-Plugin': '1' },
                body: file
            });
            const data = await response.json().catch(() => null);
            if (!response.ok) throw new Error(data?.error ?? `Загрузка отклонена (${response.status}).`);
            output.textContent = `Сохранено: ${data.file}. Добавьте DLL в настройки сервера и перезапустите его.`;
            form.reset();
        } catch (error) {
            output.textContent = error.message;
        } finally {
            button.disabled = false;
        }
    });
}

prepare().catch(() => {});
