import { displayedPosition } from './radar-model.mjs';

export function refuelTrace(order, view) {
    if (order.action !== 'Refuel' || order.status !== 'Executed' || !order.target || order.unit === order.target) return null;
    if (!['live', 'training'].includes(view?.mode) || order.game !== view.game || order.player !== view.player) return null;
    return { source: order.unit, target: order.target };
}

export function refuelEndpoints(trace, items, previous, fraction) {
    const source = items.find(item => item.id === trace.source && item.position && !item.destroyed);
    const target = items.find(item => item.id === trace.target && item.position && !item.destroyed);
    if (!source || !target) return null;
    return [displayedPosition(source, previous.get(source.id), fraction), displayedPosition(target, previous.get(target.id), fraction)];
}
