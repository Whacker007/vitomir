// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
namespace Vitomir.Platform.Modules;

/// <summary>
/// The door a module uses to reach the platform's shared services (saves, strings, audio, the story and the rest). Services are
/// asked for by type and provided by the program; a module never constructs a platform service itself.
/// </summary>
public interface IServices
{
    /// <summary>Returns the service of that type, or null when this platform or this game offers none.</summary>
    T? Find<T>() where T : class;

    /// <summary>Returns the service of that type; throws, naming the service, when there is none.</summary>
    T Get<T>() where T : class;
}

/// <summary>
/// The program's set of services behind the door (<see cref="IServices"/>): one instance per type, added before the modules are
/// configured. It holds only what the program adds.
/// </summary>
[Preview]
public sealed class ServiceSet : IServices
{
    readonly Dictionary<Type, object> services = [];

    /// <summary>No services.</summary>
    public static ServiceSet Empty => new();

    /// <summary>Adds <paramref name="service"/> as the service of type <typeparamref name="T"/>; throws when that type already has one.</summary>
    public ServiceSet Add<T>(T service) where T : class
    {
        ArgumentNullException.ThrowIfNull(service);
        if (!services.TryAdd(typeof(T), service)) throw new InvalidOperationException($"the service {typeof(T).Name} is offered twice");
        return this;
    }

    /// <summary>Adds every service of <paramref name="other"/>; throws when a type already has one.</summary>
    [Preview]
    public ServiceSet AddAll(ServiceSet other)
    {
        foreach (var (type, service) in other.services)
            if (!services.TryAdd(type, service)) throw new InvalidOperationException($"the service {type.Name} is offered twice");
        return this;
    }

    public T? Find<T>() where T : class => services.TryGetValue(typeof(T), out var s) ? (T)s : null;

    public T Get<T>() where T : class =>
        Find<T>() ?? throw new InvalidOperationException($"the service {typeof(T).Name} is not offered by this platform or game");

    /// <summary>The types offered, by full name, in order (for the log).</summary>
    public IReadOnlyList<string> Offered => [.. services.Keys.Select(t => t.FullName ?? t.Name).Order(StringComparer.Ordinal)];
}
