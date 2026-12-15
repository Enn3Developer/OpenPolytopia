namespace OpenPolytopia.Common.Network;

using Packets;

/// <summary>Routes packets to handlers registered by exact runtime type.</summary>
public class PacketDispatcher<TContext> {
  private readonly Dictionary<Type, Func<TContext, IPacket, Task>> _handlers = new(32);

  public void Register<T>(Func<TContext, T, Task> handler) where T : IPacket =>
    _handlers.Add(typeof(T), (context, packet) => handler(context, (T)packet));

  public void Register<T>(Action<TContext, T> handler) where T : IPacket =>
    _handlers.Add(typeof(T), (context, packet) => {
      handler(context, (T)packet);
      return Task.CompletedTask;
    });

  public bool Dispatch(TContext context, IPacket packet) {
    if (!_handlers.TryGetValue(packet.GetType(), out var handler)) return false;
    var task = handler(context, packet);
    if (!task.IsCompleted)
      throw new InvalidOperationException(
        $"An asynchronous handler is registered for {packet.GetType().Name}, dispatch it with DispatchAsync");
    task.GetAwaiter().GetResult();
    return true;
  }

  public async Task<bool> DispatchAsync(TContext context, IPacket packet) {
    if (!_handlers.TryGetValue(packet.GetType(), out var handler)) return false;
    await handler(context, packet);
    return true;
  }
}
