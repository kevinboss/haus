using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Haus.Tests.HassClient;

/// <summary>
/// Fakes an interface by method name. A call to a method without a handler fails the test,
/// so a fake only needs the methods the code under test is expected to call.
/// </summary>
[SuppressMessage(
    "Performance",
    "CA1852",
    Justification = "DispatchProxy.Create refuses a sealed proxy type."
)]
internal class InterfaceFake<T> : DispatchProxy
    where T : class
{
    private Dictionary<string, Func<object?[], object?>> _handlers = [];

    public static T Create(Dictionary<string, Func<object?[], object?>> handlers)
    {
        var proxy = DispatchProxy.Create<T, InterfaceFake<T>>();
        ((InterfaceFake<T>)(object)proxy)._handlers = handlers;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        _handlers.TryGetValue(targetMethod!.Name, out var handler)
            ? handler(args ?? [])
            : throw new NotSupportedException(
                $"{typeof(T).Name}.{targetMethod.Name} was called, but the fake has no handler for it."
            );
}
