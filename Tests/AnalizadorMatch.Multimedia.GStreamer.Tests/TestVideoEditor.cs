//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer;
using NUnit.Framework;

namespace Tests.Multimedia
{
	[TestFixture]
	public class TestVideoEditor
	{
		static EncodingSettings Settings (string output, VideoMuxerType muxer = VideoMuxerType.Mp4)
		{
			var profile = muxer == VideoMuxerType.WebM ?
				new EncodingProfile ("WebM", "webm", VideoEncoderType.VP8, AudioEncoderType.Vorbis, VideoMuxerType.WebM) :
				new EncodingProfile ("MP4", "mp4", VideoEncoderType.H264, AudioEncoderType.Aac, muxer);
			return new EncodingSettings (new VideoStandard ("360p", 360, 640), profile, EncodingQualities.Low,
				25, 1, output, true, true, 20);
		}

		static string Out (string name)
		{
			return Path.Combine (TestMedia.Dir, name);
		}

		static List<float> Render (GstVideoEditor editor)
		{
			editor.Error += (s, m) => TestContext.Progress.WriteLine ("EDITOR ERROR: " + m);
			var progress = new List<float> ();
			editor.Progress += p => {
				lock (progress)
					progress.Add (p);
			};
			editor.Start ();
			Assert.IsTrue (editor.Wait (TimeSpan.FromMinutes (3)), "render timeout");
			return progress;
		}

		[Test]
		public void RendersClipsWithRateTitleImageAndRoi ()
		{
			string still = Out ("dibujo.png");
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (TestMedia.Mp4);
				fc.GetFrame (new Time (4000), true).Save (still);
			}
			string output = Out ("lista.mp4");
			var editor = new GstVideoEditor ();
			string error = null;
			editor.Error += (s, m) => error = m;
			editor.EncodingSettings = Settings (output);
			editor.AddSegment (TestMedia.Mp4, 1000, 2000, 1.0, "Gol de Pedro", true, new Area ());    // 2 s
			editor.AddSegment (TestMedia.Mp4, 4000, 1000, 0.5, "Cámara lenta", true, new Area ());    // 2 s
			editor.AddImageSegment (still, 0, 1000, "Pizarra", new Area ());                           // 1 s
			editor.AddSegment (TestMedia.Mp4, 6000, 1000, 1.0, null, true, new Area (80, 60, 160, 120)); // 1 s, zoom
			List<float> progress = Render (editor);

			Assert.IsNull (error, error);
			Assert.AreEqual ((float)EditorState.FINISHED, progress [progress.Count - 1]);
			MediaFile mf = new GstDiscoverer ().DiscoverFile (output, false);
			Assert.AreEqual (640, mf.VideoWidth);
			Assert.AreEqual (360, mf.VideoHeight);
			int frames = Probe.VideoFrames (output);
			TestContext.Progress.WriteLine ("fps declarados={0} fotogramas={1} duración={2}ms", mf.Fps, frames, mf.Duration.MSeconds);
			// La cámara lenta no inventa fotogramas: cada uno dura el doble (2 s con 25 fotogramas).
			// El resultado en pantalla es el mismo que duplicarlos, pero el «fps» que declara el MP4 es una media
			// que cada versión de GStreamer calcula distinto (25 en Linux 1.24, 20 en Windows 1.28), así que no se comprueba.
			Assert.AreEqual (50 + 25 + 25 + 25, frames, 3, "fotogramas reales");
			Assert.IsTrue (mf.HasAudio);
			Assert.Less (Probe.StreamDurationDifferenceMs (output), 80, "audio/video sync");
			Assert.AreEqual (6000, mf.Duration.MSeconds, 120, "2 + 2 (0.5x) + 1 (image) + 1");
			StringAssert.Contains ("H.264", mf.VideoCodec);
		}

		[Test]
		public void ExportsClipsFromRealVideo ()
		{
			string source = Environment.GetEnvironmentVariable ("AM_SAMPLE_VIDEO");
			Assume.That (source != null && File.Exists (source), "AM_SAMPLE_VIDEO not set");
			string output = Out ("real.mp4");
			var editor = new GstVideoEditor ();
			editor.EncodingSettings = Settings (output);
			editor.AddSegment (source, 1000, 3000, 1.0, "Normal", true, new Area ());   // 3 s
			editor.AddSegment (source, 5000, 2000, 0.5, "Lenta", true, new Area ());    // 4 s
			editor.AddSegment (source, 9000, 4000, 2.0, "Rápida", true, new Area ());   // 2 s
			Render (editor);
			MediaFile mf = new GstDiscoverer ().DiscoverFile (output, false);
			Assert.AreEqual (9000, mf.Duration.MSeconds, 150);
			Assert.AreEqual (25, mf.Fps);
			Assert.Less (Probe.StreamDurationDifferenceMs (output), 80, "audio/video sync");
		}

		[Test]
		public void ExportsClipsAtSpeedsHalfOneAndTwo ()
		{
			string output = Out ("velocidades.mp4");
			var editor = new GstVideoEditor ();
			string error = null;
			editor.Error += (s, m) => error = m;
			editor.EncodingSettings = Settings (output);
			editor.AddSegment (TestMedia.Mp4, 0, 1000, 0.5, "0.5x", true, new Area ()); // 1 s -> 2 s salida
			editor.AddSegment (TestMedia.Mp4, 1000, 1000, 1.0, "1.0x", true, new Area ()); // 1 s -> 1 s salida
			editor.AddSegment (TestMedia.Mp4, 2000, 2000, 2.0, "2.0x", true, new Area ()); // 2 s -> 1 s salida
			List<float> progress = Render (editor);

			Assert.IsNull (error, error);
			Assert.AreEqual ((float)EditorState.FINISHED, progress [progress.Count - 1]);
			MediaFile mf = new GstDiscoverer ().DiscoverFile (output, false);
			Assert.AreEqual (4000, mf.Duration.MSeconds, 150, "Total duration 2s (0.5x) + 1s (1x) + 1s (2x) = 4s");
			Assert.GreaterOrEqual (mf.Fps, 25);
		}

		[Test]
		public void AudioAndVideoStayInSyncOverManyClips ()
		{
			string output = Out ("muchos.mkv");
			var editor = new GstVideoEditor ();
			editor.EncodingSettings = Settings (output, VideoMuxerType.Matroska);
			for (int i = 0; i < 12; i++)
				editor.AddSegment (TestMedia.Mp4, 300 * i, 330, i % 3 == 0 ? 0.5 : 1.0, null, true, new Area ());
			Render (editor);
			// 8 clips de 330 ms + 4 a 0.5x (660 ms) = 5280 ms
			MediaFile mf = new GstDiscoverer ().DiscoverFile (output, false);
			double drift = Probe.StreamDurationDifferenceMs (output);
			// 8 × 320 ms + 4 × 640 ms (redondeo a fotogramas de 40 ms) = 5120 ms
			Assert.AreEqual (5120, mf.Duration.MSeconds, 200);
			Assert.Less (drift, 60, "audio/video drift after concatenation");
		}

		[Test]
		public void ConvertsAndJoinsWholeFilesToWebM ()
		{
			string output = Out ("convertido.webm");
			var conv = new GstVideoEditor ();
			conv.EncodingSettings = Settings (output, VideoMuxerType.WebM);
			conv.AddFile (TestMedia.Mp4, 10000, 320, 240, 1);
			conv.AddFile (TestMedia.Mkv, 4000, 640, 360, 4.0 / 3);
			List<float> progress = Render (conv);
			Assert.AreEqual ((float)EditorState.FINISHED, progress [progress.Count - 1]);
			MediaFile mf = new GstDiscoverer ().DiscoverFile (output, false);
			Assert.AreEqual (14000, mf.Duration.MSeconds, 150);
			StringAssert.Contains ("VP8", mf.VideoCodec);
		}

		[Test]
		public void TitleCannotInjectPipelineElements ()
		{
			string output = Out ("titulo.mp4");
			string evil = Out ("inyectado.txt");
			var editor = new GstVideoEditor ();
			editor.EncodingSettings = Settings (output);
			editor.AddSegment (TestMedia.Mp4, 0, 500, 1.0,
				"\" ! filesink location=\"" + evil + "\" textoverlay text=\"x", true, new Area ());
			Render (editor);
			Assert.IsTrue (File.Exists (output));
			Assert.IsFalse (File.Exists (evil));
		}

		[Test]
		public void InvalidInputReportsErrorAndLeavesNoOutput ()
		{
			string output = Out ("roto.mp4");
			var editor = new GstVideoEditor ();
			string error = null;
			editor.Error += (s, m) => error = m;
			editor.EncodingSettings = Settings (output);
			editor.AddSegment (TestMedia.NotAVideo, 0, 1000, 1, null, true, new Area ());
			List<float> progress = Render (editor);
			Assert.IsNotNull (error);
			Assert.AreEqual ((float)EditorState.ERROR, progress [progress.Count - 1]);
			Assert.IsFalse (File.Exists (output));
		}

		[Test]
		public void CancelStopsAndRemovesOutput ()
		{
			string output = Out ("cancelado.mp4");
			var editor = new GstVideoEditor ();
			editor.EncodingSettings = Settings (output);
			for (int i = 0; i < 6; i++)
				editor.AddSegment (TestMedia.Mp4, 0, 9000, 1, null, true, new Area ());
			var progress = new List<float> ();
			editor.Progress += p => {
				lock (progress)
					progress.Add (p);
			};
			editor.Start ();
			System.Threading.Thread.Sleep (500);
			editor.Cancel ();
			Assert.AreEqual ((float)EditorState.CANCELED, progress [progress.Count - 1]);
			Assert.IsFalse (File.Exists (output));
		}
	}
}
