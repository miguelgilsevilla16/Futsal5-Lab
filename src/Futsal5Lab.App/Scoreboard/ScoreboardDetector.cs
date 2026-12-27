//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.Scoreboard
{
	/// <summary>Fotograma en escala de grises.</summary>
	public class Gray
	{
		public int W, H;
		public byte[] Data;

		public static Gray From (SKBitmap bmp)
		{
			var g = new Gray { W = bmp.Width, H = bmp.Height, Data = new byte[bmp.Width * bmp.Height] };
			var px = bmp.Bytes; // RGBA o BGRA: el peso de R y B es parecido, no importa para detectar cambios
			int stride = bmp.RowBytes;
			for (int y = 0; y < g.H; y++)
				for (int x = 0; x < g.W; x++) {
					int i = y * stride + x * 4;
					g.Data [y * g.W + x] = (byte)((px [i] * 77 + px [i + 1] * 150 + px [i + 2] * 29) >> 8);
				}
			return g;
		}
	}

	/// <summary>Origen de fotogramas del vídeo (GStreamer en la aplicación, sintético en las pruebas).</summary>
	public interface IFrameSource : IDisposable
	{
		/// <summary>Fotograma RGBA en la posición dada (≤ 960 px de ancho), o null si no se puede leer.</summary>
		SKBitmap GetFrame (int ms);

		/// <summary>Fotogramas count desde startMs cada stepMs. Por defecto uno a uno; los lectores de vídeo real lo hacen de seguido, mucho más rápido.</summary>
		IEnumerable<SKBitmap> Sequence (int startMs, int count, int stepMs)
		{
			for (int i = 0; i < count; i++)
				yield return GetFrame (startMs + i * stepMs);
		}
	}

	public struct Box
	{
		public int X, Y, W, H;
		public override string ToString () => X + "," + Y + " " + W + "x" + H;
	}

	/// <summary>
	/// Busca el reloj de un marcador: una zona que cambia exactamente una vez por segundo
	/// (la cifra de las unidades de segundo) mientras el resto de la imagen no lo hace con ese ritmo.
	/// Con la cámara fija, esa señal es mucho más fiable que leer dígitos diminutos.
	/// </summary>
	/// <summary>Lector que sabe entregar una zona del vídeo a resolución nativa (el reloj).</summary>
	public interface ICropSource : IFrameSource
	{
		IEnumerable<ClockReader.Frame> Clock (int left, int top, int width, int height, int videoWidth, int videoHeight, int startMs, int endMs, int stepMs);
	}

	public static class ScoreboardDetector
	{
		/// <summary>Traza de diagnóstico (opcional).</summary>
		public static Action<string> Log;

		public const int STEP_MS = 250;          // 4 muestras por segundo
		public const int BLOCK = 4;              // lado del bloque (px del fotograma analizado)
		const double HIT = 5;                    // cambio medio mínimo (niveles de gris) para contar como pulso

		/// <summary>Posiciones (ms) de las ventanas de análisis para un vídeo de esa duración.</summary>
		public static List<(int Start, int Frames)> Windows (int durationMs)
		{
			int len = Math.Min (10000, durationMs / 3);
			int frames = len / STEP_MS + 1;
			var list = new List<(int, int)> ();
			foreach (double f in new[] { 0.05, 0.38, 0.70 }) {
				int start = (int)(durationMs * f);
				if (start + (frames - 1) * STEP_MS >= durationMs)
					start = Math.Max (0, durationMs - (frames - 1) * STEP_MS - 1);
				list.Add ((start, frames));
			}
			return list;
		}

		/// <summary>Bloques con pulso de 1 Hz en una ventana de fotogramas tomados cada STEP_MS.</summary>
		public static float[] PulseBlocks (IReadOnlyList<Gray> frames, out int bw, out int bh)
		{
			int w = frames [0].W, h = frames [0].H;
			bw = w / BLOCK;
			bh = h / BLOCK;
			int n = frames.Count - 1;
			var d = new float [bw * bh * n];
			for (int t = 0; t < n; t++) {
				var a = frames [t].Data; var b = frames [t + 1].Data;
				for (int by = 0; by < bh; by++)
					for (int bx = 0; bx < bw; bx++) {
						int sum = 0;
						for (int y = 0; y < BLOCK; y++) {
							int o = (by * BLOCK + y) * w + bx * BLOCK;
							for (int x = 0; x < BLOCK; x++)
								sum += Math.Abs (a [o + x] - b [o + x]);
						}
						d [(by * bw + bx) * n + t] = sum / (float)(BLOCK * BLOCK);
					}
			}
			int perSec = 1000 / STEP_MS;
			var result = new float [bw * bh];
			for (int blk = 0; blk < bw * bh; blk++) {
				// Pulso = cambio brusco. El reloj repite el pulso exactamente cada segundo (4 muestras);
				// el movimiento de los jugadores no.
				var phase = new int [perSec];
				int pulses = 0;
				for (int t = 0; t < n; t++)
					if (d [blk * n + t] >= HIT) {
						pulses++;
						phase [t % perSec]++;
					}
				int best = phase.Max ();
				// Un reloj pulsa siempre en la misma fase del segundo; el movimiento, en cualquiera.
				if (best >= 3 && best >= 0.7 * pulses && pulses <= 0.4 * n)
					result [blk] = best;
			}
			return result;
		}

		/// <summary>
		/// Mejor grupo de bloques con pulso. Un grupo demasiado grande (cambio global por segundo,
		/// p. ej. fotogramas clave) o minúsculo se descarta.
		/// </summary>
		
		/// <summary>
		/// El sello de fecha/hora de la cámara también cambia cada segundo: se descarta lo que cae en las
		/// esquinas superiores o inferiores del fotograma, donde las cámaras ponen ese texto.
		/// </summary>
		public static bool IsCameraOverlay (Box b, int bw, int bh)
		{
			double cx = (b.X + b.W / 2.0) / bw, cy = (b.Y + b.H / 2.0) / bh;
			return (cy < 0.08 || cy > 0.92) && (cx < 0.35 || cx > 0.65);
		}

		/// <summary>Grupos de bloques con pulso, de mayor a menor, sin el sello de la cámara.</summary>
		public static List<(Box Box, int Score)> Regions (float[] scores, int bw, int bh)
		{
			var hits = scores.Select (x => x > 0).ToArray ();
			var seen = new bool [hits.Length];
			var found = new List<(Box, int)> ();
			for (int i = 0; i < hits.Length; i++) {
				if (!hits [i] || seen [i])
					continue;
				var stack = new Stack<int> ();
				stack.Push (i); seen [i] = true;
				int count = 0, sum = 0, x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
				while (stack.Count > 0) {
					int c = stack.Pop ();
					int cx = c % bw, cy = c / bw;
					count++;
					sum += (int)scores [c];
					x0 = Math.Min (x0, cx); x1 = Math.Max (x1, cx); y0 = Math.Min (y0, cy); y1 = Math.Max (y1, cy);
					for (int dy = -2; dy <= 2; dy++)       // vecindad ancha: las cifras no son continuas
						for (int dx = -2; dx <= 2; dx++) {
							int nx = cx + dx, ny = cy + dy;
							if (nx < 0 || ny < 0 || nx >= bw || ny >= bh)
								continue;
							int ni = ny * bw + nx;
							if (hits [ni] && !seen [ni]) { seen [ni] = true; stack.Push (ni); }
						}
				}
				int boxW = x1 - x0 + 1, boxH = y1 - y0 + 1;
				var box = new Box { X = x0, Y = y0, W = boxW, H = boxH };
				if (count < 1 || boxW * boxH > bw * bh / 200 || boxW > bw / 10 || boxH > bh / 12 || IsCameraOverlay (box, bw, bh))
					continue;
				found.Add ((box, sum));
			}
			return found.OrderByDescending (f => f.Item2).ToList ();
		}

		/// <summary>
		/// Lee fotogramas en paralelo (un lector por hilo, cada uno con un tramo contiguo del vídeo,
		/// porque cada búsqueda en el vídeo es lo más lento).
		/// </summary>
		public static Gray[] Grab (Func<IFrameSource> make, bool own, int start, int count, int step, Func<Gray, Gray> post, int workers,
			IProgress<double> progress, System.Threading.CancellationToken ct)
		{
			var result = new Gray [count];
			workers = Math.Max (1, Math.Min (workers, count));
			int done = 0, chunk = (count + workers - 1) / workers;
			System.Threading.Tasks.Parallel.For (0, workers, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, w => {
				int from = w * chunk, n = Math.Min (count, from + chunk) - from;
				if (n <= 0)
					return;
				var src = make ();
				try {
					int i = from;
					foreach (var bmp in src.Sequence (start + from * step, n, step)) {
						ct.ThrowIfCancellationRequested ();
						using (bmp) {
							if (bmp != null)
								result [i] = post (Gray.From (bmp));
						}
						i++;
						progress?.Report (System.Threading.Interlocked.Increment (ref done) / (double)count);
					}
				} finally {
					if (own)
						src.Dispose ();
				}
			});
			return result;
		}

		public static ScoreboardInfo Detect (IFrameSource source, int durationMs, IProgress<double> progress = null,
			System.Threading.CancellationToken ct = default) =>
			Detect (() => source, false, durationMs, 1, progress, ct);

		/// <summary>Busca el marcador. Devuelve la zona del pulso en fracciones del fotograma o null.</summary>
		public static ScoreboardInfo Detect (Func<IFrameSource> make, bool own, int durationMs, int workers, IProgress<double> progress = null,
			System.Threading.CancellationToken ct = default, int videoWidth = 0, int videoHeight = 0)
		{
			var windows = Windows (durationMs);
			var votes = new List<(Box Box, int Score, int W, int H, int Start)> ();
			var tops = new List<(double X, double Y)> ();
			int total = windows.Sum (w => w.Frames), read = 0;
			// Las ventanas se leen a la vez (un lector por ventana) y después se miran en orden
			var grabbed = new List<Gray> [windows.Count];
			var parallel = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max (1, workers), CancellationToken = ct };
			System.Threading.Tasks.Parallel.For (0, windows.Count, parallel, i => {
				grabbed [i] = Grab (make, own, windows [i].Start, windows [i].Frames, STEP_MS, g => {
					progress?.Report (0.8 * System.Threading.Interlocked.Increment (ref read) / total);
					return g;
				}, 1, null, ct).Where (g => g != null).ToList ();
			});
			for (int win = 0; win < windows.Count; win++) {
				int start = windows [win].Start;
				var list = grabbed [win];
				if (list.Count < 9 || list.Any (g => g.W != list [0].W || g.H != list [0].H))
					continue;
				var hits = PulseBlocks (list, out int bw, out int bh);
				var regs = Regions (hits, bw, bh);
				foreach (var r in regs.Take (3))
					votes.Add ((r.Box, r.Score, bw, bh, start));
				Log?.Invoke (string.Format ("ventana {0}: {1}", start, string.Join (" | ", regs.Take (4).Select (r => r.Box + " x" + r.Score))));
				// Dos ventanas distintas que coinciden en la misma zona: no hace falta mirar más
				if (regs.Count > 0) {
					var t = regs [0].Box;
					double cx = (t.X + t.W / 2.0) / bw, cy = (t.Y + t.H / 2.0) / bh;
					if (tops.Any (o => Math.Abs (o.X - cx) < 0.02 && Math.Abs (o.Y - cy) < 0.03)) {
						break;
					}
					tops.Add ((cx, cy));
				}
			}
			if (votes.Count == 0)
				return null;
			// Una misma zona que pulsa en varias ventanas suma: el reloj aparece en todo el vídeo, el ruido en una ventana
			var clusters = new List<List<(Box Box, int Score, int W, int H, int Start)>> ();
			foreach (var vote in votes.OrderByDescending (x => x.Score)) {
				double cx = (vote.Box.X + vote.Box.W / 2.0) / vote.W, cy = (vote.Box.Y + vote.Box.H / 2.0) / vote.H;
				var c = clusters.FirstOrDefault (l => Math.Abs ((l [0].Box.X + l [0].Box.W / 2.0) / l [0].W - cx) < 0.02 &&
					Math.Abs ((l [0].Box.Y + l [0].Box.H / 2.0) / l [0].H - cy) < 0.03);
				if (c == null)
					clusters.Add (new List<(Box, int, int, int, int)> { vote });
				else
					c.Add (vote);
			}
			var ranked = clusters.OrderByDescending (l => l.Sum (x => x.Score) * (1 + 0.25 * (l.Select (x => x.Start).Distinct ().Count () - 1))).ToList ();
			var info = ToInfo (ranked [0] [0]);
			// Verificación a resolución nativa: el reloj de verdad da un cambio cada segundo, exacto
			if (videoWidth > 0 && videoHeight > 0 && ranked.Count > 1) {
				int bestTicks = -1;
				bool verified = false;
				int Count (ScoreboardInfo cand, int from)
				{
					try {
						var src = make () as ICropSource;
						if (src == null)
							return -1;
						verified = true;
						try {
							int left = (int)Math.Round (cand.X * videoWidth), top = (int)Math.Round (cand.Y * videoHeight);
							int w = Math.Max (20, (int)Math.Round (cand.W * videoWidth)), h = Math.Max (10, (int)Math.Round (cand.H * videoHeight));
							var frames = src.Clock (left, top, w, h, videoWidth, videoHeight, from, Math.Min (durationMs, from + 20000), 100).ToList ();
							return frames.Count > 20 ? ClockReader.Detect (frames, frames [0].Width, frames [0].Height).Length : 0;
						} finally {
							if (own)
								src.Dispose ();
						}
					} catch (Exception ex) when (!(ex is OperationCanceledException)) {
						return 0;
					}
				}
				var top = ranked.Take (4).ToList ();
				var checkedZones = new (ScoreboardInfo Zone, int Ticks) [top.Count];
				System.Threading.Tasks.Parallel.For (0, top.Count, parallel, i => {
					var c = top [i];
					var cand = ToInfo (c [0]);
					int ticks = Count (cand, c [0].Start);
					// Zona amplia con mucho fondo (LED borroso, pared clara): se prueba solo la zona de los segundos
					if (ticks >= 0 && ticks < 3) {
						var tight = new ScoreboardInfo { PulseX = cand.PulseX, PulseY = cand.PulseY, PulseW = cand.PulseW, PulseH = cand.PulseH,
							X = Math.Max (0, cand.PulseX - cand.PulseW), Y = cand.PulseY, W = 2 * cand.PulseW, H = cand.PulseH };
						int t2 = Count (tight, c [0].Start);
						if (t2 > ticks) {
							ticks = t2;
							cand = tight;
						}
					}
					Log?.Invoke ("candidato " + c [0].Box + " x" + c.Sum (x => x.Score) + ": " + ticks + " cambios de segundo (" + (int)(cand.X * videoWidth) + "," + (int)(cand.Y * videoHeight) + " " + (int)(cand.W * videoWidth) + "x" + (int)(cand.H * videoHeight) + ")");
					checkedZones [i] = (cand, ticks);
				});
				foreach (var (zone, ticks) in checkedZones)
					if (ticks > bestTicks) {
						bestTicks = ticks;
						info = zone;
					}
				// Ningún candidato cambia cada segundo: mejor pedir que se dibuje que proponer una zona que no es el reloj
				if (verified && bestTicks < 3)
					return null;
			}
			return info;
		}

		/// <summary>Zona del reloj (MM:SS) a partir del grupo de bloques que pulsa (las unidades de segundo).</summary>
		static ScoreboardInfo ToInfo ((Box Box, int Score, int W, int H, int Start) v)
		{
			// Pulso: bloque(s) detectados con un pequeño margen
			double fx = (v.Box.X - 1.0) / v.W, fy = (v.Box.Y - 1.0) / v.H, fw = (v.Box.W + 2.0) / v.W, fh = (v.Box.H + 2.0) / v.H;
			var info = new ScoreboardInfo { PulseX = Math.Max (0, fx), PulseY = Math.Max (0, fy), PulseW = fw, PulseH = fh };
			// Reloj completo: las unidades de segundo son la última cifra; se extiende a la izquierda (mm:ss) con margen
			double dw = Math.Max (fw, 0.006);
			info.X = Math.Max (0, info.PulseX - 3.6 * dw);
			info.W = Math.Min (1 - info.X, info.PulseX + fw + 0.4 * dw - info.X);
			info.Y = Math.Max (0, info.PulseY - 0.25 * fh);
			info.H = Math.Min (1 - info.Y, fh * 1.5);
			return info;
		}

		// ---- Estado del reloj a lo largo del vídeo ----

		/// <summary>Paradas del reloj [inicio, fin) a partir de «cambió / no cambió» cada STEP ms.</summary>
		public static List<(int Start, int Stop)> StoppedIntervals (bool[] changed, int stepMs, int minStopped = 3)
		{
			var list = new List<(int, int)> ();
			int i = 0;
			while (i < changed.Length) {
				if (changed [i]) { i++; continue; }
				int j = i;
				while (j < changed.Length && !changed [j]) j++;
				if (j - i >= minStopped) // muestra i = primera sin cambio: el reloj se paró entre i-1 e i
					list.Add (((i - 1) * stepMs, j < changed.Length ? (j - 1) * stepMs : changed.Length * stepMs));
				i = j;
			}
			return list.Select (x => (Math.Max (0, x.Item1), x.Item2)).ToList ();
		}

		/// <summary>
		/// Recorre el vídeo cada segundo: si la zona del reloj cambia entre dos muestras, el reloj corre.
		/// Devuelve los intervalos con el reloj parado (≥ 3 s).
		/// </summary>
		public static List<(int Start, int Stop)> ScanStops (IFrameSource source, ScoreboardInfo info, int durationMs,
			IProgress<double> progress = null, System.Threading.CancellationToken ct = default) =>
			ScanStops (() => source, false, info, durationMs, 1, progress, ct);

		public static List<(int Start, int Stop)> ScanStops (Func<IFrameSource> make, bool own, ScoreboardInfo info, int durationMs,
			int workers, IProgress<double> progress = null, System.Threading.CancellationToken ct = default) =>
			ScanClock (make, own, info, durationMs, workers, progress, ct).Stops;

		/// <summary>Primer instante en que el reloj corre de forma sostenida (≥ minRun muestras seguidas en marcha).</summary>
		public static int? FirstRun (bool[] running, int stepMs, int minRun = 4)
		{
			int run = 0;
			for (int i = 0; i < running.Length; i++) {
				run = running [i] ? run + 1 : 0;
				if (run >= minRun)
					return (i - minRun + 1) * stepMs;
			}
			return null;
		}

		/// <summary>Paradas del reloj y momento en que empieza a correr por primera vez (el inicio del partido).</summary>
		public static (List<(int Start, int Stop)> Stops, int? StartMs) ScanClock (Func<IFrameSource> make, bool own, ScoreboardInfo info, int durationMs,
			int workers, IProgress<double> progress = null, System.Threading.CancellationToken ct = default)
		{
			const int STEP = 1000;
			int n = durationMs / STEP;
			var crops = Grab (make, own, 0, n + 1, STEP, g => CropWithControl (g, info), workers, progress, ct);
			// Reloj en marcha = cambian de golpe varios píxeles de la zona (un LED se enciende o se apaga).
			// El ruido de compresión mueve pocos píxeles y poco, por eso no se usa la diferencia media.
			var changed = new double [crops.Length];
			var ctlLog = new System.Text.StringBuilder ();
			Gray prev = null;
			for (int i = 0; i < crops.Length; i++) {
				var crop = crops [i];
				if (prev == null || crop == null || crop.W != prev.W || crop.H != prev.H) {
					changed [i] = double.NaN;
				} else {
					int half = crop.W / 2;
					// Si también cambia la zona de control (persona delante, exposición de la cámara…), no es el reloj
					int ctl = ChangedPixels (prev, crop, half, half), clk = ChangedPixels (prev, crop, 0, half);
					bool disturbed = ctl >= 3;
					changed [i] = disturbed ? 0 : clk;
					if (Log != null)
						ctlLog.Append (i).Append (':').Append (clk).Append ('/').Append (ctl).Append (' ');
				}
				prev = crop ?? prev;
			}
			var raw = changed.Select (c => double.IsNaN (c) || c >= 6).ToArray ();
			// Mediana de 3 muestras: un fallo suelto no corta una parada ni una racha en marcha
			var running = raw.Select ((v, i) => (raw [Math.Max (0, i - 1)] ? 1 : 0) + (v ? 1 : 0) + (raw [Math.Min (raw.Length - 1, i + 1)] ? 1 : 0) >= 2).ToArray ();
			Log?.Invoke ("reloj/control: " + ctlLog);
			Log?.Invoke ("píxeles que cambian por segundo (mediana): " + changed.Where (c => !double.IsNaN (c)).OrderBy (c => c).ElementAtOrDefault (changed.Length / 2));
			progress?.Report (1);
			var stops = StoppedIntervals (running, STEP);
			// Si el vídeo empieza con el reloj parado, el inicio es cuando termina esa primera parada
			// Inicio = fin de la parada más larga anterior a la primera racha sostenida (6 s) del reloj.
			// Alguien que pasa por delante al encender la cámara mueve la zona 1-3 s y no cuenta como racha.
			int? run = FirstRun (running, STEP, 6);
			var first = stops.Where (x => x.Stop - x.Start >= 8000 && (run == null || x.Start < run)).OrderByDescending (x => x.Stop - x.Start).Select (x => (int?)x.Stop).FirstOrDefault ();
			// Una parada larga (≥ 20 s) al principio del vídeo es el calentamiento con el reloj en 20:00: manda sobre rachas
			// sueltas (rampa de exposición de la cámara al encender).
			int? pre = stops.Where (x => x.Stop - x.Start >= 20000 && x.Start <= 300000).Select (x => (int?)(x.Stop - STEP / 2)).FirstOrDefault ();
			int? start = pre ?? first ?? run;
			Log?.Invoke ("paradas: " + string.Join (", ", stops) + " | rachas: " + string.Join ("", running.Select (r => r ? "1" : "0")) + " | inicio " + start);
			return (stops, start);
		}

		/// <summary>
		/// Separa «reloj parado» (ruido) de «reloj en marcha» (cambio de cifra) con 2-medias en escala
		/// logarítmica. Si no hay dos grupos claramente distintos, se considera que el reloj corre siempre.
		/// </summary>
		public static bool[] Classify (IList<double> diffs)
		{
			var vals = diffs.Where (x => !double.IsNaN (x)).Select (x => Math.Log (x + 0.5)).ToList ();
			if (vals.Count < 10)
				return diffs.Select (x => true).ToArray ();
			double lo = vals.Min (), hi = vals.Max ();
			for (int it = 0; it < 20; it++) {
				double mid = (lo + hi) / 2;
				var l = vals.Where (v => v < mid).ToList (); var h = vals.Where (v => v >= mid).ToList ();
				if (l.Count == 0 || h.Count == 0)
					break;
				lo = l.Average (); hi = h.Average ();
			}
			double loD = Math.Exp (lo) - 0.5, hiD = Math.Exp (hi) - 0.5;
			bool separated = hiD >= 2.5 && hiD >= 2 * Math.Max (loD, 0.3);
			double thr = Math.Exp ((lo + hi) / 2) - 0.5;
			Log?.Invoke (string.Format ("reloj parado≈{0:0.00} en marcha≈{1:0.00} separados={2}", loD, hiD, separated));
			return diffs.Select (x => double.IsNaN (x) || !separated || x >= thr).ToArray ();
		}

		static Gray Crop (Gray g, double fx, double fy, double fw, double fh)
		{
			int x0 = Math.Max (0, (int)(fx * g.W)), y0 = Math.Max (0, (int)(fy * g.H));
			int w = Math.Max (2, Math.Min (g.W - x0, (int)Math.Ceiling (fw * g.W))), h = Math.Max (2, Math.Min (g.H - y0, (int)Math.Ceiling (fh * g.H)));
			var c = new Gray { W = w, H = h, Data = new byte [w * h] };
			for (int y = 0; y < h; y++)
				Buffer.BlockCopy (g.Data, (y0 + y) * g.W + x0, c.Data, y * w, w);
			return c;
		}

		/// <summary>Píxeles que cambian al menos 12 niveles de gris entre dos recortes.</summary>
		static int ChangedPixels (Gray a, Gray b, int x0, int w)
		{
			int n = 0;
			for (int y = 0; y < a.H; y++)
				for (int x = x0; x < x0 + w; x++)
					if (Math.Abs (a.Data [y * a.W + x] - b.Data [y * a.W + x]) >= 12)
						n++;
			return n;
		}

		/// <summary>Recorte del pulso (mitad izquierda) junto a un recorte de control de su mismo tamaño en una zona vecina (mitad derecha).</summary>
		static Gray CropWithControl (Gray g, ScoreboardInfo info)
		{
			var pulse = Crop (g, info.PulseX, info.PulseY, info.PulseW, info.PulseH);
			// Fuera del reloj: al arrancar cambian todas sus cifras a la vez (20:00 → 19:59). Encima (el rótulo del marcador)
			// o, si no cabe, debajo.
			double cy = info.PulseY - 2.2 * info.PulseH;
			if (cy < 0)
				cy = info.PulseY + 3.2 * info.PulseH;
			var ctl = Crop (g, info.PulseX, cy, info.PulseW, info.PulseH);
			if (ctl.W != pulse.W || ctl.H != pulse.H)
				ctl = pulse;
			var c = new Gray { W = pulse.W * 2, H = pulse.H, Data = new byte [pulse.W * 2 * pulse.H] };
			for (int y = 0; y < pulse.H; y++) {
				Buffer.BlockCopy (pulse.Data, y * pulse.W, c.Data, y * c.W, pulse.W);
				Buffer.BlockCopy (ctl.Data, y * pulse.W, c.Data, y * c.W + pulse.W, pulse.W);
			}
			return c;
		}

		static double MeanAbsDiff (Gray a, Gray b)
		{
			long s = 0;
			for (int i = 0; i < a.Data.Length; i++)
				s += Math.Abs (a.Data [i] - b.Data [i]);
			return s / (double)a.Data.Length;
		}

		/// <summary>
		/// Si entre dos cambios de segundo consecutivos pasan 2 o 3 s casi exactos, no es una parada (las del pabellón duran más):
		/// es un cambio que el detector no vio (compresión, destello). Se añaden los intermedios para que el reloj no vaya adelantado.
		/// </summary>
		public static ClockReader.Tick [] FillMissedTicks (ClockReader.Tick [] ticks)
		{
			var res = new List<ClockReader.Tick> ();
			for (int i = 0; i < ticks.Length; i++) {
				if (i > 0) {
					double gap = ticks [i].Ms - ticks [i - 1].Ms;
					int k = (int)Math.Round (gap / 1000);
					if (k >= 2 && k <= 3 && Math.Abs (gap - k * 1000) <= 250)
						for (int j = 1; j < k; j++)
							res.Add (new ClockReader.Tick (ticks [i - 1].Ms + gap * j / k, 0, 0));
				}
				res.Add (ticks [i]);
			}
			return res.ToArray ();
		}

		/// <summary>
		/// La zona encontrada automáticamente suele abarcar más que los dígitos del tiempo. Busca los píxeles que cambian en cada
		/// cambio de segundo (las cifras MM:SS) y recorta las imágenes a ese rectángulo, más la cifra de las decenas de minuto a la
		/// izquierda. Devuelve null si no encuentra un rectángulo claro.
		/// </summary>
		public static (List<ClockReader.Frame> Frames, int Width, int Height) TightenToDigits (List<ClockReader.Frame> frames, int fw, int fh, ClockReader.Tick [] ticks, int periodS = 1200)
		{
			int w = fw - 4, h = fh - 4;
			var heat = new double [w * h];
			int Near (double ms)
			{
				int lo = 0, hi = frames.Count - 1;
				while (lo < hi) {
					int mid = (lo + hi) / 2;
					if (frames [mid].Ms < ms) lo = mid + 1; else hi = mid;
				}
				return lo;
			}
			foreach (var t in ticks) {
				var a = frames [Math.Max (0, Near (t.Ms - 300) - 1)];
				var b = frames [Near (t.Ms + 300)];
				for (int y = 0; y < h; y++)
					for (int x = 0; x < w; x++) {
						int k = 3 * ((y + 2) * fw + x + 2);
						heat [y * w + x] += Math.Abs (a.RGB [k] + a.RGB [k + 1] + a.RGB [k + 2] - b.RGB [k] - b.RGB [k + 1] - b.RGB [k + 2]);
					}
			}
			double max = heat.Max ();
			if (max <= 0)
				return (null, 0, 0);
			// Columnas: la de más cambio es la cifra de las unidades de segundo; su borde derecho es el final de MM:SS
			var colSum = new double [w];
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
					colSum [x] += heat [y * w + x];
			double cmax = colSum.Max ();
			int xc = Array.IndexOf (colSum, cmax), x0 = xc, x1 = xc;
			while (x0 > 0 && colSum [x0 - 1] >= 0.15 * cmax) x0--;
			while (x1 < w - 1 && colSum [x1 + 1] >= 0.15 * cmax) x1++;
			// Filas: dentro de esas columnas, tramo alrededor del máximo con al menos la mitad
			var rowSum = new double [h];
			for (int y = 0; y < h; y++)
				for (int x = x0; x <= x1; x++)
					rowSum [y] += heat [y * w + x];
			double rmax = rowSum.Max ();
			int yc = Array.IndexOf (rowSum, rmax), y0 = yc, y1 = yc;
			while (y0 > 0 && rowSum [y0 - 1] >= 0.5 * rmax) y0--;
			while (y1 < h - 1 && rowSum [y1 + 1] >= 0.5 * rmax) y1++;
			int bh = y1 - y0 + 1;
			if (bh < 4 || x1 - x0 + 1 < 4)
				return (null, 0, 0);
			List<ClockReader.Frame> Crop (int cx, int cw)
			{
				int nw = cw + 4, nh = bh + 4;
				var res = new List<ClockReader.Frame> (frames.Count);
				foreach (var f in frames) {
					var rgb = new byte [nw * nh * 3];
					for (int y = 0; y < nh; y++) {
						int sy = Math.Clamp (y0 - 2 + y, 0, fh - 1);
						for (int x = 0; x < nw; x++) {
							int sx = Math.Clamp (cx + x, 0, fw - 1);
							Buffer.BlockCopy (f.RGB, 3 * (sy * fw + sx), rgb, 3 * (y * nw + x), 3);
						}
					}
					res.Add (new ClockReader.Frame (f.Ms, rgb) { Width = nw, Height = nh });
				}
				return res;
			}
			(List<ClockReader.Frame> F, int W, int H) best = (null, 0, 0);
			double bestCorr = double.NegativeInfinity;
			foreach (double k in new [] { 2.4, 2.75, 3.1, 3.5 }) {
				int cw = (int)Math.Round (bh * k);
				int cx = x1 + 1 - cw;   // en coordenadas con borde: x1+2 es la última columna útil
				if (cw < 16 || cx + 2 < 0)
					continue;
				var cand = Crop (cx, cw);
				double corr = 0;
				// Prueba de lectura sobre el tramo más largo de cambios seguidos que da esta zona
				var ct = ClockReader.Detect (cand, cw + 4, bh + 4);
				int ri = -1, rj = -1;
				for (int i = 0, j; i < ct.Length; i = j + 1) {
					j = i;
					while (j + 1 < ct.Length && ct [j + 1].Ms - ct [j].Ms < 1600) j++;
					if (j - i > rj - ri) { ri = i; rj = j; }
				}
				if (ri >= 0 && rj - ri + 1 >= 5) {
					rj = Math.Min (rj, ri + 37);
					var t = ct.Skip (ri).Take (rj - ri + 1).ToArray ();
					double from = ri > 0 ? Math.Max (ct [ri - 1].Ms + 100, t [0].Ms - 3000) : t [0].Ms - 1000;
					double end = rj + 1 < ct.Length ? Math.Min (ct [rj + 1].Ms - 100, t [^1].Ms + 3000) : t [^1].Ms + 1000;
					try {
						corr = ClockReader.Read (cand.Where (f => f.Ms >= from && f.Ms < end).ToList (), cw + 4, bh + 4, t, end, 0, periodS).Correlation;
					} catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) {
					}
				}
				Log?.Invoke ($"reloj: probando zona {cw}x{bh} px, lectura {corr:0.00}");
				if (corr > bestCorr) { bestCorr = corr; best = (cand, cw + 4, bh + 4); }
			}
			return best;
		}

		/// <summary>
		/// Corrige el recuento de cambios de segundo leyendo los dígitos (MM:SS) al principio de cada tramo en que el reloj corre.
		/// Solo busca cerca del valor esperado (±20 s), así una lectura dudosa no puede dar saltos grandes; si la lectura no es
		/// clara, se conserva el recuento. Si faltan cambios se añaden al final del tramo anterior; si sobran, se quitan de ahí.
		/// Con menos de un minuto el marcador pasa a segundos y décimas: ahí no se corrige.
		/// </summary>
		public static ClockReader.Tick [] AnchorWithDigits (ClockReader.Tick [] ticks, List<ClockReader.Frame> frames, int w, int h, int periodS = 1200)
		{
			const int RADIUS = 20;
			var res = new List<ClockReader.Tick> ();
			int i = 0, fixes = 0;
			while (i < ticks.Length) {
				int j = i;
				while (j + 1 < ticks.Length && ticks [j + 1].Ms - ticks [j].Ms < 1600)
					j++;
				int expected = periodS - res.Count;   // valor del reloj antes del primer cambio del tramo
				int last = Math.Min (j, i + 37);
				if (last - i + 1 >= 3 && expected > 60 + RADIUS) {
					double from = i > 0 ? Math.Max (ticks [i - 1].Ms + 100, ticks [i].Ms - 3000) : ticks [i].Ms - 1000;
					double end = last + 1 < ticks.Length ? Math.Min (ticks [last + 1].Ms - 100, ticks [last].Ms + 3000) : ticks [last].Ms + 1000;
					var fr = frames.Where (f => f.Ms >= from && f.Ms < end).ToList ();
					try {
						var win = ClockReader.Read (fr, w, h, ticks.Skip (i).Take (last - i + 1).ToArray (), end, expected - RADIUS, Math.Min (periodS, expected + RADIUS));
						int? read = win.Values [0].RemainingSeconds;
						if (read is int v && v != expected && win.Correlation >= 0.6 && win.Margin >= 0.02) {
							int d = expected - v;   // >0: faltan cambios; <0: sobran
							int prev = res.Count;
							if (d > 0) {
								double at = prev > 0 ? res [prev - 1].Ms : ticks [i].Ms - 1000 * (d + 1);
								for (int k = 1; k <= d; k++)
									res.Add (new ClockReader.Tick (Math.Min (at + 1000 * k, ticks [i].Ms - 100 * (d - k + 1)), 0, 0));
							} else
								res.RemoveRange (Math.Max (0, prev + d), Math.Min (prev, -d));
							fixes++;
							Log?.Invoke ("reloj: corrección " + (d > 0 ? "+" : "") + d + " s en " + (int)ticks [i].Ms + " ms (lee " + v + ", esperado " + expected + ")");
						}
					} catch (ArgumentException) {
					} catch (InvalidOperationException) {
					}
				}
				for (int k = i; k <= j; k++)
					res.Add (ticks [k]);
				i = j + 1;
			}
			return res.ToArray ();
		}

		/// <summary>
		/// Lectura del reloj a resolución nativa y 10 Hz con el detector de cambios de ClockReader: da el instante exacto de cada
		/// cambio de segundo, el inicio del partido y las paradas. Divide el vídeo en tramos que se leen en paralelo.
		/// </summary>
		public static (List<(int Start, int Stop)> Stops, int? StartMs, ClockReader.Tick[] Ticks, List<ClockReader.Frame> Frames, List<int> Starts) ScanClockNative (Func<IFrameSource> make, bool own,
			ScoreboardInfo info, int videoWidth, int videoHeight, int durationMs, int workers, IProgress<double> progress = null,
			System.Threading.CancellationToken ct = default, List<LastMinuteTrack> minutes = null, int periodS = 1200)
		{
			const int STEP = 100;
			int left = (int)Math.Round (info.X * videoWidth), top = (int)Math.Round (info.Y * videoHeight);
			int width = Math.Max (20, (int)Math.Round (info.W * videoWidth)), height = Math.Max (10, (int)Math.Round (info.H * videoHeight));
			workers = Math.Max (1, workers);
			int chunk = (durationMs + workers - 1) / workers;
			var parts = new List<ClockReader.Frame> [workers];
			long done = 0;
			System.Threading.Tasks.Parallel.For (0, workers, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, w => {
				var list = new List<ClockReader.Frame> ();
				parts [w] = list;
				var src = (ICropSource)make ();
				try {
					int from = w * chunk, to = Math.Min (durationMs, from + chunk);
					foreach (var f in src.Clock (left, top, width, height, videoWidth, videoHeight, from, to, STEP)) {
						ct.ThrowIfCancellationRequested ();
						if (list.Count == 0 || f.Ms > list [list.Count - 1].Ms)
							list.Add (f);
						if (list.Count % 50 == 0)
							progress?.Report (Math.Min (1.0, System.Threading.Interlocked.Add (ref done, 50) / (double)(durationMs / STEP)));
					}
				} finally {
					if (own)
						src.Dispose ();
				}
			});
			// Los fragmentos de GStreamer pueden compartir el PTS de la frontera.
			var frames = parts.SelectMany (p => p).OrderBy (f => f.Ms).DistinctBy (f => f.Ms).ToList ();
			progress?.Report (1);
			if (frames.Count < 3)
				return (new List<(int, int)> (), null, new ClockReader.Tick [0], frames, new List<int> ());
			int fw = frames [0].Width, fh = frames [0].Height;
			frames = frames.Where (f => f.Width == fw && f.Height == fh).ToList ();
			var raw = ClockReader.Detect (frames, fw, fh);
			Log?.Invoke ($"reloj: zona {left},{top} {width}x{height} px ({(info.Manual ? "dibujada" : "automática")}), {raw.Length} cambios");
			if (raw.Length >= 20 && TightenToDigits (frames, fw, fh, raw, periodS) is var (tf, tw, th) && tf != null) {
				var tighter = ClockReader.Detect (tf, tw, th);
				Log?.Invoke ("reloj: zona ajustada a " + (tw - 4) + "x" + (th - 4) + " px, " + tighter.Length + " cambios (antes " + raw.Length + ")");
				if (tighter.Length >= raw.Length * 0.9) {
					frames = tf; fw = tw; fh = th; raw = tighter;
				}
			}
			var raw0 = raw;
			raw = ClockReader.ExtendRunStarts (frames, fw, fh, raw);
			Log?.Invoke ("reloj: recuperados al empezar la parte: " + string.Join (" ", raw.Where (t => !raw0.Contains (t)).Select (t => (int)t.Ms)));
			var tracks = new List<LastMinuteTrack> ();
			var (ticks, starts) = Periods (raw, frames, fw, fh, tracks, periodS);
			minutes?.AddRange (tracks);
			var stops = new List<(int, int)> ();
			int? start = null;
			foreach (var fr in ClockReader.Freezes (ticks, durationMs)) {
				// Cambio de cifra visible en a y b: la parada real queda entre a+0,5 s y b-0,5 s
				int a = (int)fr.FromMs + (fr.FromMs == 0 ? 0 : 500), b = (int)fr.UntilMs - (fr.UntilMs >= durationMs ? 0 : 500);
				if (b > a)
					stops.Add ((a, b));
			}
			// Sustituir las paradas aproximadas del minuto final por los huecos medidos.
			foreach (var track in tracks) {
				int cut = track.MinuteMs;
				int until = starts.FirstOrDefault (p => p > cut, durationMs);
				var keep = new List<(int, int)> ();
				foreach (var (a, b) in stops) {
					if (a < cut) keep.Add ((a, Math.Min (b, cut)));
					if (b > until) keep.Add ((Math.Max (a, until), b));
				}
				if (track.RemainingMs (until) == 0) {
					int cursor = cut;
					foreach (var r in track.Runs) {
						if (cursor < r.StartMs) keep.Add ((cursor, r.StartMs));
						cursor = r.EndMs;
					}
					if (cursor < until) keep.Add ((cursor, until));
				}
				stops = keep.OrderBy (x => x.Item1).ToList ();
			}
			if (starts.Count > 0)
				start = starts [0];
			Log?.Invoke ("reloj nativo: " + ticks.Length + " cambios, partes " + string.Join (", ", starts) + ", paradas " + string.Join (", ", stops));
			return (stops, start, ticks, frames, starts);
		}

		/// <summary>
		/// Reparte los cambios de segundo en partes de 20:00: recuento corregido con los dígitos, último minuto por tiempo en marcha
		/// (el marcador pasa a segundos y décimas) y fin de la parte en 0. Los cambios del descanso no cuentan; la 2ª parte empieza
		/// cuando el marcador vuelve a leerse en 20:00 y empieza a bajar.
		/// </summary>
		public static (ClockReader.Tick [] Ticks, List<int> Starts) Periods (ClockReader.Tick [] raw, List<ClockReader.Frame> frames, int fw, int fh, List<LastMinuteTrack> minutes = null, int periodS = 1200)
		{
			int PERIOD_S = periodS;
			const int LAST_S = 60;
			var all = new List<ClockReader.Tick> ();
			var starts = new List<int> ();
			int from = 0;
			while (from < raw.Length && starts.Count < 2) {
				var part = AnchorWithDigits (FillMissedTicks (raw.Skip (from).ToArray ()), frames, fw, fh, PERIOD_S);
				if (part.Length == 0)
					break;
				int target = PERIOD_S - LAST_S;
				int start = Math.Max (0, (int)part [0].Ms - 500);
				int lower = part.Length > target - 20 ? (int)part [target - 20].Ms : start;
				int upper = part.Length > target + 20 ? (int)part [target + 20].Ms : int.MaxValue;
				// No aceptar un reloj del descanso como último minuto por haber perdido el tick 1140.
				int? switchAt = TenthsDetector.FindTransition (frames, fw, fh, lower, upper);
				var prefix = part.Take (target).ToList ();
				bool clip = false;
				if (switchAt is int change) {
					var before = part.TakeWhile (k => k.Ms < change - 250).ToList ();
					if (before.Count > 0 && before.Count <= target + 20) {
						// Un extracto corto no contiene el comienzo del partido. No fabricar 1140 ticks.
						clip = starts.Count == 0 && change < target * 1000 && before.Count < target - 20;
						if (clip)
							start = 0;
						prefix = before;
						// No inventar segundos en paradas anteriores. El cambio visual fija el nuevo origen.
					}
				}
				starts.Add (start);
				all.AddRange (prefix);
				if (prefix.Count < target && switchAt == null)
					break;
				double t60 = prefix [^1].Ms;
				var track = TenthsDetector.Analyze (frames, fw, fh, (int)Math.Round (t60), start);
				if (track.Runs.Count == 0 && clip) {
					// Un recorte dudoso no autoriza a inventar la hora de inicio.
					Log?.Invoke ("reloj: clip parcial sin cierre confirmado, se omiten las décimas");
				}
				if (clip)
					track.ClipInitialSeconds = LAST_S + prefix.Count;
				minutes?.Add (track);
				var last = TenthsDetector.Ticks (track);
				all.AddRange (last);
				double end = last.Count > 0 ? last [^1].Ms : t60;
				Log?.Invoke ($"reloj: parte {starts.Count}, 1:00 en {t60:F0}, tramos {track.Runs.Count}, anclas {track.Anchors}, fin verificado {last.Count == 60}");
				from = NextPeriod (raw, frames, fw, fh, end + 60000, PERIOD_S);
				if (from < 0)
					break;
			}
			return (all.ToArray (), starts);
		}

		/// <summary>API anterior de cambios enteros. Conserva el modo de movimiento sin OCR para pruebas y consumidores antiguos.</summary>
		public static List<ClockReader.Tick> LastMinute (List<ClockReader.Frame> frames, int fw, int fh, double fromMs, int seconds)
		{
			if (seconds != 60)
				throw new ArgumentOutOfRangeException (nameof (seconds));
			return TenthsDetector.Ticks (TenthsDetector.Analyze (frames, fw, fh, (int)Math.Round (fromMs), 0, false));
		}

		/// <summary>Inicio de una nueva parte verificado mediante el reloj de 20:00.</summary>
		static int NextPeriod (ClockReader.Tick [] raw, List<ClockReader.Frame> frames, int fw, int fh, double afterMs, int periodS)
		{
			for (int i = 0, j; i < raw.Length; i = j + 1) {
				j = i;
				while (j + 1 < raw.Length && raw [j + 1].Ms - raw [j].Ms < 1600)
					j++;
				if (raw [i].Ms <= afterMs || j - i + 1 < 3)
					continue;
				int last = Math.Min (j, i + 37);
				var t = raw.Skip (i).Take (last - i + 1).ToArray ();
				double from = i > 0 ? Math.Max (raw [i - 1].Ms + 100, t [0].Ms - 3000) : t [0].Ms - 1000;
				double end = last + 1 < raw.Length ? Math.Min (raw [last + 1].Ms - 100, t [^1].Ms + 3000) : t [^1].Ms + 1000;
				try {
					var win = ClockReader.Read (frames.Where (f => f.Ms >= from && f.Ms < end).ToList (), fw, fh, t, end, periodS - 40, periodS);
					if (win.Values [0].RemainingSeconds >= periodS - 2 && win.Correlation >= 0.65 && win.Margin >= 0.02)
						return i;
				} catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) {
				}
			}
			return -1;
		}
	}
}
