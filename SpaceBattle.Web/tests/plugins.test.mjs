import test from 'node:test';
import assert from 'node:assert/strict';
import { pluginPayload } from '../wwwroot/play/plugin-model.mjs';
import { radarIconEntries } from '../wwwroot/play/radar-icons.mjs';

test('the selected object takes precedence over the target in plugin arguments', () => {
    const command = { name: 'Repair', targetArgument: 'shipId' };
    assert.deepEqual(pluginPayload('demo', command, 'selected', '{"shipId":"other","amount":3}'), {
        gameId: 'demo', command: 'Repair', args: { shipId: 'selected', amount: 3 }
    });
    for (const input of ['[1]', 'null', 'broken']) assert.throws(() => pluginPayload('demo', command, 'selected', input));
    assert.throws(() => pluginPayload('demo', command, null, '{}'));
});

test('radar icons use local raster file names and case-sensitive kinds', () => {
    assert.deepEqual(radarIconEntries({ Cruiser: 'cruiser.png', Scout: 'scout.webp', '': 'empty.png',
        External: '//example.com/item.png', Traversal: '../item.png', Script: 'item.svg', Other: true }),
    [['Cruiser', 'cruiser.png'], ['Scout', 'scout.webp']]);
    assert.deepEqual(radarIconEntries(['item.png']), []);
});
