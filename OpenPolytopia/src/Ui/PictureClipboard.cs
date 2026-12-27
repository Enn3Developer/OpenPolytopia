namespace OpenPolytopia;

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Godot;

// cspell:ignore LPUTF libobjc objc xclip SYSLIB
/// <summary>
/// Puts a picture where every other program can paste it from. The engine only knows how to do that with words, so this asks the
/// computer itself, and every kind of computer in its own way.
/// </summary>
internal static class PictureClipboard {
  // What the compiler would like to have instead needs unsafe code in the whole game, and that for a picture that somebody copies once a week.
#pragma warning disable SYSLIB1054, CA2101
  /// <summary>Whether the picture can be pasted now. Where nobody knows how to do it, nothing has changed.</summary>
  public static bool TryCopy(Image picture) {
    ArgumentNullException.ThrowIfNull(picture);
    if (DisplayServer.GetName() == "headless" || picture.IsEmpty()) return false;
    try {
      return OS.GetName() switch {
        "macOS" => Mac.Copy(picture.SavePngToBuffer()),
        "Windows" => Windows.Copy(picture, (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle)),
        "Linux" => Linux.Copy(picture.SavePngToBuffer()),
        _ => false
      };
    }
    catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or Win32Exception or InvalidOperationException) {
      GD.PushWarning($"The picture can't be copied here: {e.Message}");
      return false;
    }
  }

  /// <summary>The pasteboard only speaks Objective-C.</summary>
  internal static class Mac {
    private const string RUNTIME = "/usr/lib/libobjc.A.dylib", SEND = "objc_msgSend", PNG = "public.png";

    [DllImport(RUNTIME, EntryPoint = "objc_getClass")] private static extern nint ClassOf([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(RUNTIME, EntryPoint = "sel_registerName")] private static extern nint Word([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(RUNTIME, EntryPoint = SEND)] private static extern nint Tell(nint who, nint word);
    [DllImport(RUNTIME, EntryPoint = SEND)] private static extern nint Tell(nint who, nint word, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
    [DllImport(RUNTIME, EntryPoint = SEND)] private static extern nint Tell(nint who, nint word, byte[] bytes, nuint length);
    [DllImport(RUNTIME, EntryPoint = SEND)] private static extern nint Tell(nint who, nint word, nint what);
    [DllImport(RUNTIME, EntryPoint = SEND)] private static extern byte Ask(nint who, nint word, nint what, nint how);

    private static nint Text(string text) => Tell(ClassOf("NSString"), Word("stringWithUTF8String:"), text);

    /// <param name="png">The picture.</param>
    /// <param name="board">Where to put it, if not where everybody else puts their things.</param>
    internal static bool Copy(byte[] png, nint board = 0) {
      if (board == 0) board = Tell(ClassOf("NSPasteboard"), Word("generalPasteboard"));
      if (board == 0) return false;
      var data = Tell(ClassOf("NSData"), Word("dataWithBytes:length:"), png, (nuint)png.Length);
      Tell(board, Word("clearContents"));
      return Ask(board, Word("setData:forType:"), data, Text(PNG)) != 0;
    }

    /// <summary>A board of one's own, to try things out without touching what somebody has copied.</summary>
    internal static nint Another() => Tell(ClassOf("NSPasteboard"), Word("pasteboardWithUniqueName"));

    /// <summary>How many bytes there are on a board, if it's a picture.</summary>
    internal static long SizeOn(nint board) {
      var data = Tell(board, Word("dataForType:"), Text(PNG));
      return data == 0 ? 0 : Tell(data, Word("length"));
    }

    internal static void ThrowAway(nint board) => Tell(board, Word("releaseGlobally"));
  }

  /// <summary>Programs look for different things there: the newest ones for a PNG, all the others for a plain bitmap.</summary>
  internal static class Windows {
    private const uint BITMAP = 8, MOVABLE = 2;
    private const int HEADER = 40, TRIES = 10;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "RegisterClipboardFormatW")] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalFree(nint memory);

    internal static bool Copy(Image picture, nint owner) {
      var (png, bitmap) = (picture.SavePngToBuffer(), Bitmap(picture));
      // Somebody else may be looking at it right now, but never for long.
      for (var i = 0; !OpenClipboard(owner); i++) {
        if (i == TRIES) return false;
        Thread.Sleep(5);
      }
      try {
        if (!EmptyClipboard()) return false;
        var isThere = Put(BITMAP, bitmap);
        return Put(RegisterClipboardFormat("PNG"), png) || isThere;
      }
      finally { CloseClipboard(); }
    }

    private static bool Put(uint format, byte[] bytes) {
      var memory = format == 0 ? 0 : GlobalAlloc(MOVABLE, (nuint)bytes.Length);
      if (memory == 0) return false;
      var at = GlobalLock(memory);
      if (at != 0) {
        Marshal.Copy(bytes, 0, at, bytes.Length);
        GlobalUnlock(memory);
        // From here on it belongs to Windows.
        if (SetClipboardData(format, memory) != 0) return true;
      }
      GlobalFree(memory);
      return false;
    }

    /// <summary>A bitmap without the header of its file: blue comes first, and the last line too.</summary>
    internal static byte[] Bitmap(Image picture) {
      var plain = (Image)picture.Duplicate();
      plain.Decompress();
      plain.Convert(Image.Format.Rgba8);
      var (width, height, data) = (plain.GetWidth(), plain.GetHeight(), plain.GetData());
      var bytes = new byte[HEADER + (width * height * 4)];
      foreach (var (at, number) in ((int, int)[])[(0, HEADER), (4, width), (8, height), (12, 1 | (32 << 16)), (20, width * height * 4)]) BitConverter.TryWriteBytes(bytes.AsSpan(at), number);
      for (var y = 0; y < height; y++) {
        var (from, to) = (y * width * 4, HEADER + ((height - 1 - y) * width * 4));
        for (var x = 0; x < width * 4; x += 4) (bytes[to + x], bytes[to + x + 1], bytes[to + x + 2], bytes[to + x + 3]) = (data[from + x + 2], data[from + x + 1], data[from + x], 255);
      }
      return bytes;
    }
  }

  /// <summary>There whoever has copied something has to stay around until it's pasted: two small programs do that for a living.</summary>
  internal static class Linux {
    /// <summary>The game stands still for as long as one of them takes, so they had better be quick.</summary>
    internal const int PATIENCE_MS = 1000;

    internal static bool Copy(byte[] png) {
      var isWayland = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
      return (isWayland && Run("wl-copy", png, "--type", "image/png")) || Run("xclip", png, "-selection", "clipboard", "-t", "image/png", "-i");
    }

    internal static bool Run(string program, byte[] png, params string[] arguments) {
      try {
        // It stays around when the game is gone. With the output of the game in its hands, whoever had started the game would wait for it.
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
        if (process == null) return false;
        var since = Stopwatch.StartNew();
        // Somebody who doesn't read would keep whoever writes waiting forever.
        var pouring = Task.Run(() => {
          process.StandardInput.BaseStream.Write(png);
          process.StandardInput.Close();
        });
        if (pouring.Wait(PATIENCE_MS) && process.WaitForExit(Math.Max(1, PATIENCE_MS - (int)since.ElapsedMilliseconds))) return process.ExitCode == 0;
        process.Kill();
        return false;
      }
      // It isn't installed, or it went away before it had the whole picture.
      catch (Exception e) when (e is Win32Exception or IOException or AggregateException) { return false; }
    }
  }
}
