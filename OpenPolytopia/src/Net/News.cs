namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common.Network.Packets;

/// <summary>Who wants to hear what. Everybody hears the kinds of packets that they have asked for, one after the other.</summary>
public sealed class News {
  private readonly Dictionary<Type, Action<IPacket>?> _listeners = [];

  /// <summary>Listens to one kind of packet.</summary>
  /// <returns>How to stop.</returns>
  public Action On<T>(Action<T> hear) where T : IPacket {
    void Hear(IPacket packet) => hear((T)packet);
    _listeners[typeof(T)] = _listeners.GetValueOrDefault(typeof(T)) + Hear;
    return () => _listeners[typeof(T)] -= Hear;
  }

  public void Tell(IPacket packet) => _listeners.GetValueOrDefault(packet.GetType())?.Invoke(packet);
}

/// <summary>Everything that somebody listens to. When they leave, all of it stops at once.</summary>
/// <param name="news">Where to hear what the server says.</param>
internal sealed class Ears(News news) : IDisposable {
  private readonly List<Action> _stops = [];

  /// <summary>Listens to one kind of packet.</summary>
  public void On<T>(Action<T> hear) where T : IPacket => _stops.Add(news.On(hear));

  /// <summary>Listens to anything else.</summary>
  /// <param name="begin">How to begin.</param>
  /// <param name="stop">How to stop.</param>
  public void To(Action begin, Action stop) {
    begin();
    _stops.Add(stop);
  }

  public void Dispose() {
    foreach (var stop in _stops) stop();
    _stops.Clear();
  }
}
