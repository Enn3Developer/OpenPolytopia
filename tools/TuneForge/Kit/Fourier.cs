namespace TuneForge.Kit;

/// <summary>Fast Fourier transform, for sounds that go through long echoes.</summary>
public sealed class Fourier {
  private readonly int _size;
  private readonly double[] _cos;
  private readonly double[] _sin;

  /// <param name="size">Samples at a time, a power of two.</param>
  public Fourier(int size) {
    _size = size;
    _cos = new double[size / 2];
    _sin = new double[size / 2];
    for (var i = 0; i < size / 2; i++) (_sin[i], _cos[i]) = Math.SinCos(-2 * Math.PI * i / size);
  }

  /// <summary>Turns time into frequency, in place; <paramref name="back"/> does the opposite.</summary>
  public void Transform(double[] real, double[] imaginary, bool back = false) {
    for (int i = 1, j = 0; i < _size; i++) {
      var bit = _size >> 1;
      for (; (j & bit) != 0; bit >>= 1) j ^= bit;
      j ^= bit;
      if (i >= j) continue;
      (real[i], real[j]) = (real[j], real[i]);
      (imaginary[i], imaginary[j]) = (imaginary[j], imaginary[i]);
    }
    for (var length = 2; length <= _size; length <<= 1) {
      var (half, stride) = (length / 2, _size / length);
      for (var start = 0; start < _size; start += length) {
        for (var k = 0; k < half; k++) {
          var (cos, sin) = (_cos[k * stride], back ? -_sin[k * stride] : _sin[k * stride]);
          var (a, b) = (start + k, start + k + half);
          var x = (real[b] * cos) - (imaginary[b] * sin);
          var y = (real[b] * sin) + (imaginary[b] * cos);
          (real[b], imaginary[b]) = (real[a] - x, imaginary[a] - y);
          (real[a], imaginary[a]) = (real[a] + x, imaginary[a] + y);
        }
      }
    }
    if (!back) return;
    for (var i = 0; i < _size; i++) (real[i], imaginary[i]) = (real[i] / _size, imaginary[i] / _size);
  }

  /// <summary>
  /// The sound of <paramref name="sound"/> inside something that answers a click with <paramref name="answer"/>.
  /// </summary>
  public static float[] Convolve(float[] sound, float[] answer, bool loops) {
    var size = 32768;
    while (size < answer.Length * 2) size *= 2;
    var fourier = new Fourier(size);
    var (answerReal, answerImaginary) = (new double[size], new double[size]);
    for (var i = 0; i < answer.Length; i++) answerReal[i] = answer[i];
    fourier.Transform(answerReal, answerImaginary);

    var step = size - answer.Length;
    var pieces = new float[(sound.Length + step - 1) / step][];
    Parallel.For(0, pieces.Length, block => {
      var (real, imaginary) = (new double[size], new double[size]);
      var from = block * step;
      for (var i = 0; i < step && from + i < sound.Length; i++) real[i] = sound[from + i];
      fourier.Transform(real, imaginary);
      for (var i = 0; i < size; i++) {
        (real[i], imaginary[i]) = (
          (real[i] * answerReal[i]) - (imaginary[i] * answerImaginary[i]),
          (real[i] * answerImaginary[i]) + (imaginary[i] * answerReal[i]));
      }
      fourier.Transform(real, imaginary, back: true);
      pieces[block] = Array.ConvertAll(real, x => (float)x);
    });
    var result = new float[sound.Length];
    for (var block = 0; block < pieces.Length; block++) Sound.Add(result, pieces[block], block * step, 1, loops);
    return result;
  }
}
