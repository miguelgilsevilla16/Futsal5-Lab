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
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer;
using AnalizadorMatch.Multimedia.GStreamer.Interop;
using NUnit.Framework;

namespace Tests.Multimedia
{
	[TestFixture]
	public class TestDiscoverer
	{
		[Test]
		public void InitReportsVersion ()
		{
			StringAssert.StartsWith ("GStreamer 1.", Gst.Version);
		}

		[Test]
		public void DiscoversMp4WithAudio ()
		{
			MediaFile mf = new GstDiscoverer ().DiscoverFile (TestMedia.Mp4);
			Assert.IsTrue (mf.HasVideo);
			Assert.IsTrue (mf.HasAudio);
			Assert.AreEqual (320, mf.VideoWidth);
			Assert.AreEqual (240, mf.VideoHeight);
			Assert.AreEqual (25, mf.Fps);
			Assert.AreEqual (1.0, mf.Par, 0.001);
			Assert.AreEqual (10000, mf.Duration.MSeconds, 100);
			Assert.IsNotNull (mf.Container);
			Assert.AreNotEqual (mf.VideoCodec, mf.Container);
			Assert.IsNotNull (mf.VideoCodec);
			Assert.IsNotNull (mf.AudioCodec);
			Assert.IsNotNull (mf.Preview, "thumbnail");
			Assert.LessOrEqual (mf.Preview.Width, 96);
			Assert.LessOrEqual (mf.Preview.Height, 72);
		}

		[Test]
		public void DiscoversMkvWithoutAudioAndNonSquarePixels ()
		{
			MediaFile mf = new GstDiscoverer ().DiscoverFile (TestMedia.Mkv, false);
			Assert.IsTrue (mf.HasVideo);
			Assert.IsFalse (mf.HasAudio);
			Assert.AreEqual (640, mf.VideoWidth);
			Assert.AreEqual (30, mf.Fps);
			Assert.AreEqual (4.0 / 3.0, mf.Par, 0.001);
			Assert.AreEqual (4000, mf.Duration.MSeconds, 100);
			Assert.IsNull (mf.Preview);
		}

		[Test]
		public void RejectsNonMediaAndMissingFiles ()
		{
			Assert.Throws<GstException> (() => new GstDiscoverer ().DiscoverFile (TestMedia.NotAVideo));
			Assert.Throws<GstException> (() => new GstDiscoverer ().DiscoverFile (Path.Combine (TestMedia.Dir, "no-existe.mp4")));
		}

		[Test]
		public void HandlesPathsWithSpacesAndAccents ()
		{
			string odd = Path.Combine (TestMedia.Dir, "Jornada 3 – Fútbol (ñ).mp4");
			File.Copy (TestMedia.Mp4, odd, true);
			MediaFile mf = new GstDiscoverer ().DiscoverFile (odd, false);
			Assert.IsTrue (mf.HasVideo);
			Assert.AreEqual (odd, mf.FilePath);
		}
	}

	[TestFixture]
	public class TestFramesCapturer
	{
		[Test]
		public void CapturesFramesAtRequestedSize ()
		{
			using (var fc = new GstFramesCapturer ()) {
				Assert.IsTrue (fc.Open (TestMedia.Mp4));
				Image full = fc.GetFrame (new Time (1000), true);
				Assert.AreEqual (320, full.Width);
				Assert.AreEqual (240, full.Height);
				Image small = fc.GetFrame (new Time (1000), true, 160, 160);
				Assert.AreEqual (160, small.Width);
				Assert.AreEqual (120, small.Height, "aspect ratio kept");
			}
		}

		[Test]
		public void DifferentPositionsGiveDifferentFrames ()
		{
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (TestMedia.Mp4);
				byte[] a = fc.GetFrame (new Time (500), true).Serialize ();
				byte[] b = fc.GetFrame (new Time (6500), true).Serialize ();
				byte[] a2 = fc.GetFrame (new Time (500), true).Serialize ();
				Assert.IsFalse (a.SequenceEqual (b), "moving ball + time overlay must change");
				Assert.IsTrue (a.SequenceEqual (a2), "accurate seek is deterministic");
			}
		}

		[Test]
		public void CorrectsNonSquarePixels ()
		{
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (TestMedia.Mkv);
				Image img = fc.GetFrame (new Time (1000), true);
				// 640x360 con PAR 4/3 se muestra como 853x360 (píxel cuadrado)
				Assert.AreEqual (360, img.Height);
				Assert.AreEqual (853, img.Width, 1);
			}
		}

		[Test]
		public void SeekPastEndReturnsLastFrame ()
		{
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (TestMedia.Mp4);
				Assert.IsNotNull (fc.GetFrame (new Time (60000), true));
			}
		}

		[Test]
		public void OpenFailsOnInvalidFile ()
		{
			using (var fc = new GstFramesCapturer ()) {
				Assert.Throws<GstException> (() => fc.Open (TestMedia.NotAVideo));
			}
		}
	}
}

namespace Tests.Multimedia
{
	/// <summary>
	/// Prueba opcional con un vídeo real (p. ej. un tutorial del Programa A):
	/// AM_SAMPLE_VIDEO=/ruta/video.mp4 dotnet test
	/// </summary>
	[TestFixture]
	public class TestRealVideo
	{
		[Test]
		public void DiscoversAndCapturesRealVideo ()
		{
			string path = Environment.GetEnvironmentVariable ("AM_SAMPLE_VIDEO");
			if (string.IsNullOrEmpty (path) || !File.Exists (path))
				Assert.Ignore ("AM_SAMPLE_VIDEO not set");
			MediaFile mf = new GstDiscoverer ().DiscoverFile (path);
			TestContext.Progress.WriteLine ("{0}: {1}x{2} {3}fps {4}ms container={5} video={6} audio={7}",
				Path.GetFileName (path), mf.VideoWidth, mf.VideoHeight, mf.Fps, mf.Duration.MSeconds,
				mf.Container, mf.VideoCodec, mf.AudioCodec);
			Assert.IsTrue (mf.HasVideo);
			Assert.Greater (mf.Duration.MSeconds, 0);
			Assert.IsNotNull (mf.Preview);
			using (var fc = new GstFramesCapturer ()) {
				fc.Open (path);
				Assert.IsNotNull (fc.GetFrame (new Time (mf.Duration.MSeconds / 2), true));
			}
		}
	}
}

namespace Tests.Multimedia
{
	[TestFixture]
	public class TestInteropEncoding
	{
		/// <summary>
		/// GStreamer espera UTF-8. En Windows el marshalling por defecto usa la página de códigos
		/// ANSI y rompía rutas y títulos con acentos («SalidaPresión.mp4»).
		/// </summary>
		[Test]
		public void AllNativeStringParametersAreUtf8 ()
		{
			var native = typeof (GstDiscoverer).Assembly.GetType ("AnalizadorMatch.Multimedia.GStreamer.Interop.Native");
			foreach (var m in native.GetMethods (System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public))
				foreach (var p in m.GetParameters ())
					if (p.ParameterType == typeof (string)) {
						var attr = (System.Runtime.InteropServices.MarshalAsAttribute)Attribute.GetCustomAttribute (p, typeof (System.Runtime.InteropServices.MarshalAsAttribute));
						Assert.IsNotNull (attr, m.Name + "." + p.Name);
						Assert.AreEqual (System.Runtime.InteropServices.UnmanagedType.LPUTF8Str, attr.Value, m.Name + "." + p.Name);
					}
		}
	}
}
