import { gamePath } from './api.mjs';
import { getBattle, getSelection, observeBattle, observeSelection } from './battle-state.mjs';
import { pluginPayload } from './plugin-model.mjs';
import { callGame, getSession, observeSession } from './session.mjs';
import { byId } from './shell.mjs';

const panel = byId('plugin-orders');
const form = byId('plugin-command-form');
const select = byId('plugin-command');
const button = form.querySelector('button[type=submit]');
const output = byId('plugin-command-status');
let commands = [];
let loadError = '';
let submitting = false;

function selectedItem() {
    const view = getBattle();
    if (view.mode !== 'live' || !view.frame || view.frame.archived || view.frame.progress?.isFinished) return null;
    return view.frame.items.find(item => item.id === getSelection() && item.owner === view.player && !item.destroyed) ?? null;
}

function render() {
    panel.hidden = getBattle().mode !== 'live' || (!commands.length && !loadError);
    form.hidden = !commands.length;
    const item = selectedItem();
    button.disabled = !item || submitting;
    button.textContent = item ? `Отправить · ${item.id}` : 'Выберите свой объект';
}

function feedback(message, error = false) {
    output.textContent = message;
    output.dataset.error = String(error);
}

observeSession(async session => {
    commands = [];
    loadError = '';
    form.reset();
    select.replaceChildren();
    feedback('');
    render();
    if (!session) return;
    try {
        const { data } = await callGame(gamePath(session.game) + '/plugins');
        if (session !== getSession()) return;
        commands = data?.commands ?? [];
        select.replaceChildren(...commands.map(command => new Option(command.name, command.name)));
    } catch (error) {
        if (session !== getSession() || error.status === 404) return;
        loadError = 'Не удалось получить команды плагинов.';
        feedback(loadError, true);
    }
    render();
});

form.addEventListener('submit', async event => {
    event.preventDefault();
    const session = getSession();
    const item = selectedItem();
    if (!session || !item || submitting) return;
    submitting = true;
    render();
    try {
        const command = commands.find(value => value.name === select.value);
        const data = pluginPayload(session.game, command, item.id, form.elements.args.value);
        await callGame('/messages', { method: 'POST', data });
        if (session === getSession()) feedback(`${command.name}: команда поставлена в очередь.`);
    } catch (error) {
        if (session === getSession()) feedback(error.message, true);
    } finally {
        submitting = false;
        render();
    }
});

observeBattle(render);
observeSelection(render);
