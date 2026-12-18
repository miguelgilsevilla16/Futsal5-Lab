//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;
using AnalizadorMatch.App.Scoreboard;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;
using SkiaSharp;

namespace Tests.App
{
	public class TestScoreboard
	{
		static string Sample (int n)
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !Directory.Exists (Path.Combine (d, "docs", "muestras")))
				d = Path.GetDirectoryName (d);
			return d == null ? null : Path.Combine (d, "docs", "muestras", "marcador-ejemplo-" + n + ".mp4");
		}

		/// <summary>Vídeo sintético: jugadores que se mueven, ruido y un reloj que cambia cada segundo salvo en las paradas.</summary>
		public class Synthetic : IFrameSource
		{
			public (int, int)[] Stops = new (int, int)[0];
			public int Frames;
			public int FlashMs;   // al encender la cámara cambia la exposición de toda la imagen
			public SKBitmap GetFrame (int ms)
			{
				Frames++;
				var bmp = new SKBitmap (new SKImageInfo (960, 540, SKColorType.Rgba8888, SKAlphaType.Premul));
				var rnd = new Random (ms);
				int stopped = Stops.Where (s => s.Item1 < ms).Sum (s => Math.Min (ms, s.Item2) - s.Item1);
				int tick = (ms - stopped) / 1000;
				using (var c = new SKCanvas (bmp)) {
					c.Clear (ms < FlashMs ? new SKColor ((byte)(60 + ms / 1000 * 40 % 120), 120, 90) : new SKColor (90, 120, 90));
					using (var p = new SKPaint ()) {
						p.Color = SKColors.Red;
						c.DrawRect (100 + ms / 20 % 500, 300, 20, 30, p);   // jugadores
						c.DrawRect (700 - ms / 25 % 400, 350, 20, 30, p);
						p.Color = new SKColor (30, 30, 30);
						c.DrawRect (400, 60, 80, 30, p);                    // caja del marcador
						p.Color = new SKColor ((byte)(60 + tick * 53 % 190), 200, 60);
						c.DrawRect (460, 66, 12, 18, p);                    // unidades de segundo
						p.Color = new SKColor (200, 200, 60);
						c.DrawRect (410, 66, 12, 18, p);                    // minutos (no cambia)
					}
				}
				var px = bmp.GetPixels ();
				for (int i = 0; i < 300; i++)                               // ruido de compresión
					System.Runtime.InteropServices.Marshal.WriteByte (px + rnd.Next (960 * 540 * 4), (byte)rnd.Next (256));
				return bmp;
			}
			public void Dispose () { }
		}

		[Test]
		public void FindsTheClockInSyntheticVideo ()
		{
			var info = ScoreboardDetector.Detect (new Synthetic (), 120000);
			Assert.That (info, Is.Not.Null);
			double cx = info.PulseX + info.PulseW / 2, cy = info.PulseY + info.PulseH / 2;
			Assert.That (cx, Is.EqualTo (466.0 / 960).Within (0.02));
			Assert.That (cy, Is.EqualTo (75.0 / 540).Within (0.03));
			Assert.That (info.X, Is.LessThan (info.PulseX), "full clock extends to the left");
		}

		[Test]
		public void NoClockMeansNotFound ()
		{
			var src = new Synthetic ();
			// Sin zona que cambie por segundo: reloj siempre parado
			src.Stops = new[] { (0, 10000000) };
			Assert.That (ScoreboardDetector.Detect (src, 120000), Is.Null);
		}

		[Test]
		public void ScanFindsStoppedIntervals ()
		{
			var src = new Synthetic { Stops = new[] { (20000, 45000), (80000, 90000) } };
			var info = ScoreboardDetector.Detect (new Synthetic (), 120000);
			var stops = ScoreboardDetector.ScanStops (src, info, 120000);
			Assert.That (stops.Count, Is.EqualTo (2), string.Join (" ", stops));
			Assert.That (stops [0].Start, Is.EqualTo (20000).Within (2000));
			Assert.That (stops [0].Stop, Is.EqualTo (45000).Within (2000));
			Assert.That (stops [1].Start, Is.EqualTo (80000).Within (2000));
			Assert.That (stops [1].Stop, Is.EqualTo (90000).Within (2000));
		}

		[Test]
		public void CameraExposureChangesAtStartAreNotTheClock ()
		{
			var src = new Synthetic { Stops = new [] { (0, 20000) }, FlashMs = 8000 };
			var info = ScoreboardDetector.Detect (new Synthetic (), 120000);
			var clock = ScoreboardDetector.ScanClock (() => src, false, info, 60000, 1);
			Assert.That (clock.StartMs, Is.InRange (18000, 22000));
		}

		[Test]
		public void FirstRunIsWhenTheClockStartsMoving ()
		{
			var running = new bool [30];
			for (int i = 14; i < 30; i++) running [i] = true;
			running [3] = running [4] = true;   // parpadeo suelto antes del inicio
			Assert.That (ScoreboardDetector.FirstRun (running, 1000), Is.EqualTo (14000));
			Assert.That (ScoreboardDetector.FirstRun (new bool [30], 1000), Is.Null);
			var pass = new bool [40];   // persona que pasa 3 s al encender la cámara, reloj parado, y arranca en 20 s
			pass [2] = pass [3] = pass [4] = true;
			for (int i = 20; i < 40; i++) pass [i] = true;
			Assert.That (ScoreboardDetector.FirstRun (pass, 1000, 6), Is.EqualTo (20000));
		}

		[Test]
		public void StoppedIntervalsIgnoreShortPauses ()
		{
			var ch = new bool[20];
			for (int i = 0; i < 20; i++) ch [i] = true;
			ch [5] = false; ch [6] = false;                 // 2 s: ignorada
			ch [10] = ch [11] = ch [12] = ch [13] = false;  // 4 s
			var r = ScoreboardDetector.StoppedIntervals (ch, 1000);
			Assert.That (r.Count, Is.EqualTo (1));
			Assert.That (r [0], Is.EqualTo ((9000, 13000)));
		}

		// Vídeos reales del usuario (docs/muestras). Zonas conocidas del reloj (fracción del fotograma de 1920x1080).
		[TestCase (1, 255, 432, 50, 22)]
		[TestCase (2, 1096, 268, 44, 18)]
		[TestCase (3, 1053, 200, 32, 12)]
		public void FindsTheClockInRealClips (int clip, int x, int y, int w, int h)
		{
			string path = Sample (clip);
			if (path == null || !File.Exists (path))
				Assert.Ignore ("muestra no disponible");
			AnalizadorMatch.App.Scoreboard.IFrameSource src;
			try {
				src = new GstFrameSource (path);
			} catch (Exception ex) {
				Assert.Ignore ("GStreamer no disponible: " + ex.Message);
				return;
			}
			using (src) {
				int dur = clip == 1 ? 16000 : clip == 2 ? 32000 : 29000;
				var sw = System.Diagnostics.Stopwatch.StartNew ();
				ScoreboardDetector.Log = m => TestContext.Progress.WriteLine ("   " + m);
				var info = ScoreboardDetector.Detect (() => new GstFrameSource (path), true, dur, 4);
				ScoreboardDetector.Log = null;
				TestContext.Progress.WriteLine ("clip {0}: {1} ms, info={2}", clip, sw.ElapsedMilliseconds,
					info == null ? "null" : string.Format ("pulse {0:0},{1:0} {2:0}x{3:0}", info.PulseX * 1920, info.PulseY * 1080, info.PulseW * 1920, info.PulseH * 1080));
				Assert.That (info, Is.Not.Null, "clock found");
				double cx = (info.PulseX + info.PulseW / 2) * 1920, cy = (info.PulseY + info.PulseH / 2) * 1080;
				Assert.That (cx, Is.InRange (x - 10, x + w + 10), "x inside the clock");
				Assert.That (cy, Is.InRange (y - 10, y + h + 10), "y inside the clock");
			}
		}

		[Test]
		public void ScanFindsInitialStopInRealClip2 ()
		{
			string path = Sample (2);
			if (path == null || !File.Exists (path) || Environment.GetEnvironmentVariable ("GSTREAMER_1_0_ROOT_MSVC_X86_64") == null && !File.Exists ("/usr/lib/x86_64-linux-gnu/libgstreamer-1.0.so.0"))
				Assert.Ignore ("sin muestra o GStreamer");
			using var src = new GstFrameSource (path);
			var info = new AnalizadorMatch.Core.Store.ScoreboardInfo { PulseX = 1120.0 / 1920, PulseY = 264.0 / 1080, PulseW = 32.0 / 1920, PulseH = 32.0 / 1080 };
			ScoreboardDetector.Log = m => TestContext.Progress.WriteLine ("   " + m);
			var clock = ScoreboardDetector.ScanClock (() => src, false, info, 32000, 1);
			var stops = clock.Stops;
			Assert.That (clock.StartMs, Is.InRange (12000, 16000), "el reloj empieza a correr hacia los 14 s");
			ScoreboardDetector.Log = null;
			TestContext.Progress.WriteLine ("stops: " + string.Join (", ", stops));
			Assert.That (stops.Count, Is.GreaterThanOrEqualTo (1));
			Assert.That (stops [0].Start, Is.LessThan (3000));
			Assert.That (stops [0].Stop, Is.InRange (9000, 16000));
		}

		/// <summary>Partido del usuario (zona ajustada como en su equipo): 20:00→19:59 y 19:59→19:58 son tenues y se perdían.</summary>
		[Test]
		public void PeriodStartsOnTheFirstSecondChange ()
		{
			string d = TestContext.CurrentContext.TestDirectory;
			while (d != null && !Directory.Exists (Path.Combine (d, "docs", "muestras")))
				d = Path.GetDirectoryName (d);
			string path = d == null ? null : Path.Combine (d, "docs", "muestras", "pilaristas-inicio.mp4");
			if (path == null || !File.Exists (path) || Environment.GetEnvironmentVariable ("GSTREAMER_1_0_ROOT_MSVC_X86_64") == null && !File.Exists ("/usr/lib/x86_64-linux-gnu/libgstreamer-1.0.so.0"))
				Assert.Ignore ("sin muestra o GStreamer");
			var info = new AnalizadorMatch.Core.Store.ScoreboardInfo { X = 1091.0 / 1910, Y = 268.0 / 1080, W = 46.0 / 1910, H = 18.0 / 1080 };
			var clock = ScoreboardDetector.ScanClockNative (() => new GstFrameSource (path), true, info, 1910, 1080, 187500, 2);
			// En pantalla: 20:00 hasta ~89,9 s y 19:59 a los 90,0 s; parado en 19:55 desde ~94 s
			Assert.That (clock.Ticks [0].Ms, Is.InRange (89500, 90100), "primer cambio = 20:00→19:59");
			Assert.That (clock.Ticks.Count (t => t.Ms < 95000), Is.EqualTo (5), "20:00 → 19:55");
		}

		/// <summary>Marcador LED blanco y borroso con pared clara al lado: la zona amplia no basta, se verifica la de los segundos.</summary>
		[Test]
		public void FindsBlurryWhiteLedClockAndItsStart ()
		{
			string path = Sample (2);
			if (path == null || !File.Exists (path) || Environment.GetEnvironmentVariable ("GSTREAMER_1_0_ROOT_MSVC_X86_64") == null && !File.Exists ("/usr/lib/x86_64-linux-gnu/libgstreamer-1.0.so.0"))
				Assert.Ignore ("sin muestra o GStreamer");
			var info = ScoreboardDetector.Detect (() => new GstFrameSource (path), true, 32000, 2, videoWidth: 1920, videoHeight: 1080);
			Assert.That (info, Is.Not.Null, "reloj encontrado y verificado");
			Assert.That ((info.X + info.W / 2) * 1920, Is.InRange (1096, 1150), "x en el reloj");
			Assert.That ((info.Y + info.H / 2) * 1080, Is.InRange (258, 290), "y en el reloj");
			var clock = ScoreboardDetector.ScanClockNative (() => new GstFrameSource (path), true, info, 1920, 1080, 32000, 2);
			Assert.That (clock.StartMs, Is.InRange (12000, 16000), "el reloj arranca hacia los 14 s");
			Assert.That (clock.Stops.Any (s => s.Start < 19000 && s.Stop is > 21000 and < 24000), "parada entre ~17 s y ~23 s");
		}

		/// <summary>Clip del usuario: la cámara ajusta la exposición al encender y el reloj (20:00) no arranca hasta ~101 s.</summary>
		[Test]
		public void StartIsFoundInUserClipWithExposureRampAndKeyframes ()
		{
			string d = AppContext.BaseDirectory;
			while (d != null && !Directory.Exists (Path.Combine (d, "docs", "muestras")))
				d = Path.GetDirectoryName (d);
			string path = d == null ? null : Path.Combine (d, "docs", "muestras", "prueba-largo.mp4");
			if (path == null || !File.Exists (path) || File.Exists ("/usr/lib/x86_64-linux-gnu/libgstreamer-1.0.so.0") == false && Environment.GetEnvironmentVariable ("GSTREAMER_1_0_ROOT_MSVC_X86_64") == null)
				Assert.Ignore ("sin muestra o GStreamer");
			var info = new AnalizadorMatch.Core.Store.ScoreboardInfo { Manual = true, X = 0.129, Y = 0.399, W = 0.028, H = 0.022, PulseX = 0.129 + 0.028 * 0.7, PulseY = 0.399, PulseW = 0.028 * 0.3, PulseH = 0.022 };
			var clock = ScoreboardDetector.ScanClock (() => new GstFrameSource (path), true, info, 139000, 4);
			Assert.That (clock.StartMs, Is.InRange (98000, 106000));
		}

		[Test]
		public void MissedSecondChangesAreFilledButRealStopsAreKept ()
		{
			ClockReader.Tick T (double ms) => new ClockReader.Tick (ms, 1, 1);
			var r = ScoreboardDetector.FillMissedTicks (new [] { T (1000), T (2000), T (4010), T (5000), T (12000) });
			Assert.That (r.Select (t => (int)Math.Round (t.Ms / 10) * 10), Is.EqualTo (new [] { 1000, 2000, 3000, 4010, 5000, 12000 }), "se rellena el hueco de 2 s y se respeta la parada de 7 s");
		}

		[Test]
		public void LastMinuteCountsRunningTimeAndEndsAtZero ()
		{
			// Último minuto: la cifra de las décimas (zona 56–78 % del ancho) cambia cuando el reloj corre
			const int W = 26, H = 12;
			var frames = new System.Collections.Generic.List<ClockReader.Frame> ();
			for (int ms = 0; ms <= 90000; ms += 100) {
				bool running = ms > 1000 && ms < 31000 || ms > 41000;   // corre 30 s, parado 10 s, corre hasta el final
				var rgb = new byte [W * H * 3];
				if (running && ms / 100 % 2 == 0)
					for (int y = 2; y < H - 2; y++)
						for (int x = 15; x < 19; x++)
							rgb [3 * (y * W + x)] = 200;
				frames.Add (new ClockReader.Frame (ms, rgb) { Width = W, Height = H });
			}
			var t = ScoreboardDetector.LastMinute (frames, W, H, 1000, 60);
			Assert.That (t.Count, Is.EqualTo (60));
			Assert.That (t [0].Ms, Is.InRange (1000, 1400), "59.9 nada más arrancar");
			Assert.That (t.Count (k => k.Ms < 31000), Is.InRange (30, 31), "30 s corriendo");
			Assert.That (t.Count (k => k.Ms > 31000 && k.Ms < 41000), Is.EqualTo (0), "parado no baja");
			Assert.That (t [^1].Ms, Is.InRange (69500, 71500), "llega a 0 tras 60 s en marcha");
		}
	}
}
