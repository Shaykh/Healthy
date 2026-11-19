using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Décorateur générique d'interface (<see cref="DispatchProxy"/>) : exécute un point d'interception asynchrone avant chaque appel,
/// puis délègue à l'objet réel. Il sert à injecter un échec ou un délai (<c>MarkProcessedAsync</c> qui échoue une fois,
/// publication ralentie) sans dépendre de la signature exacte des méthodes de l'interface décorée : les tests restent
/// compilables quand ces signatures évoluent (renommage de <c>GetPendingAsync</c> en <c>ClaimPendingAsync</c>, paramètre <c>messageId</c>).
/// Les méthodes décorées doivent renvoyer <see cref="Task"/> ou <see cref="Task{TResult}"/>.
/// </summary>
public class InterceptingProxy : DispatchProxy
{
    private static readonly MethodInfo GenericInvoke =
        typeof(InterceptingProxy).GetMethod(nameof(InvokeTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private object _target = null!;
    private Func<MethodInfo, object?[], Task>? _before;

    /// <summary>Crée un proxy de <typeparamref name="T"/> qui délègue à <paramref name="target"/> après <paramref name="before"/>.</summary>
    /// <typeparam name="T">Interface décorée.</typeparam>
    /// <param name="target">Implémentation réelle.</param>
    /// <param name="before">Point d'interception (méthode appelée, arguments) ; une exception levée ici fait échouer l'appel.</param>
    public static T Create<T>(T target, Func<MethodInfo, object?[], Task>? before) where T : class
    {
        var proxy = Create<T, InterceptingProxy>();
        var self = (InterceptingProxy)(object)proxy;
        self._target = target;
        self._before = before;
        return proxy;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var method = targetMethod!;
        var arguments = args ?? [];
        if (method.ReturnType == typeof(Task))
            return InvokeVoidAsync(method, arguments);
        if (method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>))
            return GenericInvoke.MakeGenericMethod(method.ReturnType.GetGenericArguments()[0]).Invoke(this, [method, arguments]);
        throw new NotSupportedException($"InterceptingProxy only supports Task-returning methods ({method.Name}).");
    }

    private async Task InvokeVoidAsync(MethodInfo method, object?[] arguments)
    {
        if (_before is not null)
            await _before(method, arguments);
        await (Task)Dispatch(method, arguments)!;
    }

    private async Task<TResult> InvokeTypedAsync<TResult>(MethodInfo method, object?[] arguments)
    {
        if (_before is not null)
            await _before(method, arguments);
        return await (Task<TResult>)Dispatch(method, arguments)!;
    }

    private object? Dispatch(MethodInfo method, object?[] arguments)
    {
        try
        {
            return method.Invoke(_target, arguments);
        }
        catch (TargetInvocationException exception)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException!).Throw();
            throw;
        }
    }
}
