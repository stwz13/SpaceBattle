export function pluginPayload(game, command, item, source) {
    if (!game || !command?.name || !command.targetArgument || !item) throw new Error('Выберите команду и свой объект.');
    let args;
    try { args = JSON.parse(source); }
    catch { throw new Error('Проверьте синтаксис JSON.'); }
    if (!args || typeof args !== 'object' || Array.isArray(args)) throw new Error('Аргументы должны быть объектом JSON.');
    return { gameId: game, command: command.name, args: { ...args, [command.targetArgument]: item } };
}
