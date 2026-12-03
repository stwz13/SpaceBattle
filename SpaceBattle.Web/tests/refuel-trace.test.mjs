import test from 'node:test';
import assert from 'node:assert/strict';
import { refuelEndpoints, refuelTrace } from '../wwwroot/play/refuel-trace.mjs';

test('only a confirmed refuel for the current pilot and battle draws a connection', () => {
    const order = { game: 'g', player: 'pilot', action: 'Refuel', status: 'Executed', unit: 'supply', target: 'ship' };
    const view = { mode: 'live', game: 'g', player: 'pilot' };
    assert.deepEqual(refuelTrace(order, view), { source: 'supply', target: 'ship' });
    assert.equal(refuelTrace({ ...order, status: 'Queued' }, view), null);
    assert.equal(refuelTrace({ ...order, target: 'supply' }, view), null);
    assert.equal(refuelTrace(order, { ...view, player: 'other' }), null);
    assert.equal(refuelTrace(order, { ...view, game: 'other' }), null);
    assert.equal(refuelTrace(order, { ...view, mode: 'replay' }), null);
});

test('the dashed connection follows interpolated ships and disappears without both visible objects', () => {
    const trace = { source: 'supply', target: 'ship' };
    const source = { id: 'supply', position: [3, 1] };
    const target = { id: 'ship', position: [6, 2] };
    const previous = new Map([['supply', { position: [1, 1] }]]);
    assert.deepEqual(refuelEndpoints(trace, [source, target], previous, .5), [[2, 1], [6, 2]]);
    assert.equal(refuelEndpoints(trace, [source, { ...target, destroyed: true }], previous, .5), null);
    assert.equal(refuelEndpoints(trace, [target], previous, .5), null);
});
