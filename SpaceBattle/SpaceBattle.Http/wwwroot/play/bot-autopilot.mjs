import { gamePath } from './api.mjs';
import { callGame, getSession, observeSession } from './session.mjs';

const observers = new Set();
const endpoint = session => gamePath(session.game) + '/program/autopilot';
let state = null;
let polling, timer, command;

export function observeAutopilot(observer) {
    observers.add(observer);
    observer(state);
}

function publish(next) {
    state = next;
    for (const observer of observers) observer(next);
}

function cancelPoll() {
    clearTimeout(timer);
    polling?.abort();
    polling = null;
}

async function refresh() {
    const session = getSession();
    if (!session || command) return;
    const request = new AbortController();
    polling = request;
    try {
        const { data } = await callGame(endpoint(session), {
            signal: AbortSignal.any([request.signal, AbortSignal.timeout(6000)])
        });
        if (session === getSession() && polling === request) publish(data);
    } catch {
        // Preserve the last confirmed mode across transient connection errors.
    } finally {
        if (session === getSession() && polling === request) {
            polling = null;
            timer = setTimeout(refresh, state?.enabled ? 900 : 2200);
        }
    }
}

export async function setAutopilot(enabled, signal) {
    const session = getSession();
    if (!session) return;
    cancelPoll();
    const request = {};
    command = request;
    try {
        const { data } = await callGame(endpoint(session), { method: enabled ? 'PUT' : 'DELETE', signal });
        if (session === getSession() && command === request) publish(data);
    } finally {
        if (command === request) {
            command = null;
            refresh();
        }
    }
}

observeSession(() => {
    cancelPoll();
    command = null;
    publish(null);
    refresh();
});
