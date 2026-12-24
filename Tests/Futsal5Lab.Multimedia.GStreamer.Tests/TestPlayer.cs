//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Diagnostics;
using System.Threading;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Multimedia.GStreamer;
using NUnit.Framework;

namespace Tests.Multimedia
{
	[TestFixture]
	public class TestPlayer
	{
		const int FRAME_MS = 40; // 25 fps
		GstPlayer player;
		ManualResetEventSlim ready;

		[SetUp]
		public void SetUp ()
		{
			// Sumideros sincronizados con el reloj, sin pantalla ni tarjeta de sonido.
			player = new GstPlayer ("fakesink sync=true", "fakesink sync=true");
			ready = new ManualResetEventSlim ();
			player.ReadyToSeek += s => ready.Set ();
		}

		[TearDown]
		public void TearDown ()
		{
			player.Dispose ();
		}

		void OpenAndWait (MediaFile mf = null)
		{
			Assert.IsTrue (mf == null ? player.Open (TestMedia.Mp4) : player.Open (mf));
			Assert.IsTrue (ready.Wait (TimeSpan.FromSeconds (10)), "ReadyToSeek not emitted");
		}

		[Test]
		public void PreloadCanRunInTheBackgroundAndTwice ()
		{
			// Al arrancar la app se llama desde otro hilo; abrir después debe seguir funcionando
			var t = new Thread (GstPreload.Run);
			t.Start ();
			GstPreload.Run ();
			Assert.IsTrue (t.Join (TimeSpan.FromSeconds (30)));
			OpenAndWait ();
			Assert.AreEqual (10000, player.StreamLength.MSeconds, 100);
		}

		[Test]
		public void OpensAndReportsLength ()
		{
			OpenAndWait ();
			Assert.AreEqual (10000, player.StreamLength.MSeconds, 100);
			Assert.AreEqual (0, player.CurrentTime.MSeconds);
			Assert.IsFalse (player.Playing);
		}

		[Test]
		public void AccurateSeekLandsOnRequestedTime ()
		{
			OpenAndWait ();
			foreach (int ms in new[] { 3000, 7240, 520, 9000 }) {
				Assert.IsTrue (player.Seek (new Time (ms), true, true));
				Assert.AreEqual (ms, player.CurrentTime.MSeconds, 1, "seek to " + ms);
			}
		}

		[Test]
		public void KeyframeSeekLandsOnAKeyframe ()
		{
			OpenAndWait ();
			player.Seek (new Time (3500), false, true);
			// GOP de 25 fotogramas (1 s): el fotograma clave anterior está en 3 s
			Assert.AreEqual (3000, player.CurrentTime.MSeconds, FRAME_MS);
		}

		[Test]
		public void FrameSteppingForwardAndBackward ()
		{
			OpenAndWait ();
			player.Seek (new Time (3000), true, true);
			Assert.IsTrue (player.SeekToNextFrame ());
			Assert.AreEqual (3000 + FRAME_MS, player.CurrentTime.MSeconds, 1);
			Assert.IsTrue (player.SeekToNextFrame ());
			Assert.AreEqual (3000 + 2 * FRAME_MS, player.CurrentTime.MSeconds, 1);
			Assert.IsTrue (player.SeekToPreviousFrame ());
			Assert.AreEqual (3000 + FRAME_MS, player.CurrentTime.MSeconds, 1);
			Assert.IsTrue (player.SeekToPreviousFrame ());
			Assert.AreEqual (3000, player.CurrentTime.MSeconds, 1);
		}

		[Test]
		public void PlayPauseEmitsStateChangesAndAdvances ()
		{
			OpenAndWait ();
			int on = 0, off = 0;
			player.StateChange += (s, playing) => {
				if (playing)
					on++;
				else
					off++;
			};
			var sw = Stopwatch.StartNew ();
			player.Play ();
			Assert.IsTrue (player.Playing);
			Thread.Sleep (1000);
			player.Pause ();
			double elapsed = sw.ElapsedMilliseconds;
			Assert.IsFalse (player.Playing);
			Assert.AreEqual (1, on);
			Assert.AreEqual (1, off);
			Assert.AreEqual (elapsed, player.CurrentTime.MSeconds, 300, "real-time playback");
		}

		[Test]
		public void DoubleRatePlaysTwiceAsFast ()
		{
			OpenAndWait ();
			player.Rate = 2.0;
			player.Play ();
			Thread.Sleep (1000);
			player.Pause ();
			Assert.AreEqual (2000, player.CurrentTime.MSeconds, 400);
			Assert.AreEqual (2.0, player.Rate);
			Assert.Throws<ArgumentOutOfRangeException> (() => player.Rate = 0);
		}

		[Test]
		public void SlowMotionKeepsPosition ()
		{
			OpenAndWait ();
			player.Seek (new Time (4000), true, true);
			player.Rate = 0.5;
			Thread.Sleep (200);
			Assert.AreEqual (4000, player.CurrentTime.MSeconds, FRAME_MS, "changing rate must not jump");
			player.Play ();
			Thread.Sleep (1000);
			player.Pause ();
			Assert.AreEqual (4500, player.CurrentTime.MSeconds, 250);
		}

		[Test]
		public void EmitsEosAtTheEnd ()
		{
			OpenAndWait ();
			var eos = new ManualResetEventSlim ();
			player.Eos += s => eos.Set ();
			player.Seek (new Time (9700), true, true);
			player.Play ();
			Assert.IsTrue (eos.Wait (TimeSpan.FromSeconds (5)), "EOS not emitted");
			Assert.IsFalse (player.Playing);
		}

		[Test]
		public void FileOffsetIsApplied ()
		{
			// Desfase de sincronización entre ángulos (MediaFile.Offset)
			MediaFile mf = new MediaFile { FilePath = TestMedia.Mp4, Offset = new Time (2000) };
			OpenAndWait (mf);
			player.Seek (new Time (1000), true, true);
			Assert.AreEqual (1000, player.CurrentTime.MSeconds, 1);
			// El fotograma real mostrado es el de 3 s del fichero
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (TestMedia.Mp4);
				CollectionAssert.AreEqual (fc.GetFrame (new Time (3000), true).Serialize (),
					player.GetCurrentFrame ().Serialize ());
			}
		}

		[Test]
		public void VolumeIsClamped ()
		{
			OpenAndWait ();
			player.Volume = 0.3;
			Assert.AreEqual (0.3, player.Volume, 0.0001);
			player.Volume = 5;
			Assert.AreEqual (1.0, player.Volume);
		}

		[Test]
		public void InvalidFileRaisesError ()
		{
			var err = new ManualResetEventSlim ();
			string message = null;
			player.Error += (s, m) => {
				message = m;
				err.Set ();
			};
			bool opened = player.Open (TestMedia.NotAVideo);
			Assert.IsTrue (!opened || err.Wait (TimeSpan.FromSeconds (5)));
			if (opened)
				Assert.IsNotEmpty (message);
		}

		[Test]
		public void ReopenManyTimesWithoutLeakingThreads ()
		{
			OpenAndWait ();
			player.Close ();
			int threadsBefore = Process.GetCurrentProcess ().Threads.Count;
			for (int i = 0; i < 15; i++) {
				ready.Reset ();
				OpenAndWait ();
				player.Seek (new Time (1000 * (i % 9)), true, true);
				player.Close ();
			}
			Thread.Sleep (300);
			int threadsAfter = Process.GetCurrentProcess ().Threads.Count;
			Assert.LessOrEqual (threadsAfter, threadsBefore + 4, "threads leaked");
		}
	}
}
