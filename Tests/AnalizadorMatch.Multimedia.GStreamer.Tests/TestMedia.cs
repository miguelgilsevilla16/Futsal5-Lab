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
using AnalizadorMatch.Multimedia.GStreamer.Interop;
using NUnit.Framework;

namespace Tests.Multimedia
{
	/// <summary>
	/// Genera vídeos sintéticos con GStreamer para las pruebas (sin ficheros binarios en el repo).
	/// </summary>
	[SetUpFixture]
	public class TestMedia
	{
		public static string Dir { get; private set; }
		/// <summary>10 s, 25 fps, 320x240, H.264/MPEG-4 + audio, en MP4.</summary>
		public static string Mp4 { get; private set; }
		/// <summary>4 s, 30 fps, 640x360, píxel no cuadrado (PAR 4/3), sin audio, Matroska.</summary>
		public static string Mkv { get; private set; }
		public static string NotAVideo { get; private set; }

		[OneTimeSetUp]
		public void Create ()
		{
			Gst.Init ();
			Dir = Path.Combine (Path.GetTempPath (), "am-media-" + Guid.NewGuid ().ToString ("N"));
			Directory.CreateDirectory (Dir);
			string enc = Gst.HasElement ("x264enc") ? "x264enc speed-preset=ultrafast key-int-max=25" :
				Gst.HasElement ("openh264enc") ? "openh264enc" : "avenc_mpeg4";
			string aenc = Gst.HasElement ("avenc_aac") ? "avenc_aac" : "voaacenc";

			Mp4 = Path.Combine (Dir, "partido.mp4");
			Run (string.Format (
				"videotestsrc num-buffers=250 pattern=ball ! video/x-raw,width=320,height=240,framerate=25/1 ! " +
				"timeoverlay ! videoconvert ! {0} ! h264parse ! mp4mux name=m ! filesink location=\"{1}\" " +
				"audiotestsrc num-buffers=430 ! audioconvert ! {2} ! m.",
				enc, Mp4.Replace ("\\", "/"), aenc).Replace ("! h264parse ", enc.StartsWith ("avenc") ? "" : "! h264parse "));

			Mkv = Path.Combine (Dir, "camara2.mkv");
			Run (string.Format (
				"videotestsrc num-buffers=120 pattern=smpte ! video/x-raw,width=640,height=360,framerate=30/1,pixel-aspect-ratio=4/3 ! " +
				"videoconvert ! {0} ! matroskamux ! filesink location=\"{1}\"", enc, Mkv.Replace ("\\", "/")));

			NotAVideo = Path.Combine (Dir, "notas.txt");
			File.WriteAllText (NotAVideo, "esto no es un vídeo");
		}

		[OneTimeTearDown]
		public void Cleanup ()
		{
			try {
				Directory.Delete (Dir, true);
			} catch {
			}
		}

		static void Run (string description)
		{
			IntPtr error;
			IntPtr pipeline = Native.gst_parse_launch (description, out error);
			Gst.ThrowIfError (error, "Test pipeline");
			IntPtr bus = Native.gst_element_get_bus (pipeline);
			try {
				Native.gst_element_set_state (pipeline, GstState.Playing);
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 60UL * 1000000000UL,
					GstMessageType.Eos | GstMessageType.Error);
				Assert.AreNotEqual (IntPtr.Zero, msg, "Timeout generating test media");
				try {
					if (Gst.MessageType (msg) == GstMessageType.Error)
						throw Gst.ParseError (msg);
				} finally {
					Native.gst_mini_object_unref (msg);
				}
			} finally {
				Native.gst_element_set_state (pipeline, GstState.Null);
				Native.gst_object_unref (bus);
				Native.gst_object_unref (pipeline);
			}
		}
	}
}
