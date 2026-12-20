using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

internal sealed record Provider(string Module, Type Contract, Type Implementation,
    Lifetime Lifetime, int Version, bool Multiple, Func<object>? Factory = null)
{
    internal ConstructorInfo Constructor => Implementation.GetConstructors() is [var constructor] && !Implementation.IsAbstract
        ? constructor : throw new InvalidOperationException($"{Module}/{Implementation.Name} requires one public constructor.");
}
