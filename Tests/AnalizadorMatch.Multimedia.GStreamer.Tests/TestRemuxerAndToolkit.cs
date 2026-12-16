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
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Multimedia.GStreamer;
using AnalizadorMatch.Multimedia.GStreamer.Interop;
using NUnit.Framework;

namespace Tests.Multimedia
{
	[TestFixture]
	public class TestRemuxerAndToolkit
	{
		static string MakeTs ()
		{
			// Simula el vídeo de una videocámara: MPEG-2 Transport Stream con H.264 + AAC
			string ts = Path.Combine (TestMedia.Dir, "camara.ts");
			if (File.Exists (ts))
				return ts;
			IntPtr error;
			IntPtr p = Native.gst_parse_launch (
				"filesrc name=in ! qtdemux name=d d.video_0 ! queue ! h264parse ! mpegtsmux name=m ! filesink name=out " +
				"d.audio_0 ! queue ! aacparse ! m.", out error);
			Gst.ThrowIfError (error, "ts");
			try {
				IntPtr e = Native.gst_bin_get_by_name (p, "in");
				Native.gst_util_set_object_arg (e, "location", TestMedia.Mp4);
				Native.gst_object_unref (e);
				e = Native.gst_bin_get_by_name (p, "out");
				Native.gst_util_set_object_arg (e, "location", ts);
				Native.gst_object_unref (e);
				IntPtr bus = Native.gst_element_get_bus (p);
				Native.gst_element_set_state (p, GstState.Playing);
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 30UL * 1000000000UL, GstMessageType.Eos | GstMessageType.Error);
				Assert.AreEqual (GstMessageType.Eos, Gst.MessageType (msg));
				Native.gst_mini_object_unref (msg);
				Native.gst_object_unref (bus);
			} finally {
				Native.gst_element_set_state (p, GstState.Null);
				Native.gst_object_unref (p);
			}
			return ts;
		}

		[Test]
		public void TransportStreamNeedsRemuxAndIsRemuxedWithoutReencoding ()
		{
			var toolkit = new MultimediaToolkit ();
			MediaFile ts = toolkit.DiscoverFile (MakeTs (), false);
			Assert.IsTrue (toolkit.FileNeedsRemux (ts), ts.Container);
			Assert.IsFalse (toolkit.FileNeedsRemux (toolkit.DiscoverFile (TestMedia.Mp4, false)));

			string remuxed = toolkit.RemuxFile (ts, null);
			Assert.IsNotNull (remuxed);
			MediaFile mf = toolkit.DiscoverFile (remuxed, false);
			StringAssert.Contains ("Matroska", mf.Container);
			Assert.AreEqual (ts.VideoCodec, mf.VideoCodec, "video not re-encoded");
			Assert.IsTrue (mf.HasAudio);
			Assert.AreEqual (10000, mf.Duration.MSeconds, 150);
			Assert.IsFalse (toolkit.FileNeedsRemux (mf));
		}

		[Test]
		public void RemuxFailureIsReported ()
		{
			var r = new GstRemuxer (TestMedia.NotAVideo, Path.Combine (TestMedia.Dir, "x.mkv"), VideoMuxerType.Matroska);
			string error = null;
			float last = 0;
			r.Error += (s, m) => error = m;
			r.Progress += p => last = p;
			r.Start ();
			Assert.IsTrue (r.Wait (TimeSpan.FromSeconds (30)));
			Assert.IsNotNull (error);
			Assert.AreEqual ((float)EditorState.ERROR, last);
			Assert.IsFalse (File.Exists (Path.Combine (TestMedia.Dir, "x.mkv")));
		}

		[Test]
		public void ToolkitProvidesWorkingComponents ()
		{
			var toolkit = new MultimediaToolkit ();
			Assert.IsInstanceOf<GstPlayer> (toolkit.GetPlayer ());
			Assert.IsInstanceOf<GstVideoEditor> (toolkit.GetVideoEditor ());
			Assert.IsInstanceOf<GstVideoEditor> (toolkit.GetVideoConverter ("x.mp4"));
			using (var fc = (GstFramesCapturer)toolkit.GetFramesCapturer ())
				Assert.IsTrue (fc.Open (TestMedia.Mp4));
			// Fase 4: no se finge disponibilidad
			Assert.Throws<NotSupportedException> (() => toolkit.GetCapturer ());
			Assert.Throws<NotSupportedException> (() => toolkit.GetMultiPlayer ());
			Assert.IsEmpty (toolkit.VideoDevices);
		}

		[Test]
		public void CustomRuntimePathCanBeSetAndRetrieved ()
		{
			string previous = Gst.CustomRuntimePath;
			try {
				string samplePath = @"C:\CustomGStreamerPath";
				Gst.CustomRuntimePath = samplePath;
				Assert.AreEqual (samplePath, Gst.CustomRuntimePath);
			} finally {
				Gst.CustomRuntimePath = previous;
			}
		}
	}
}
