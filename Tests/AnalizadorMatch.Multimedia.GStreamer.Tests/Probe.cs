//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using AnalizadorMatch.Multimedia.GStreamer.Interop;
using NUnit.Framework;

namespace Tests.Multimedia
{
	/// <summary>Mide la duración real de las pistas de audio y vídeo decodificándolas.</summary>
	public static class Probe
	{
		public static double StreamDurationDifferenceMs (string file)
		{
			IntPtr error;
			IntPtr p = Native.gst_parse_launch (
				"filesrc name=src ! decodebin name=d d. ! video/x-raw ! queue ! fakesink name=v sync=false " +
				"d. ! audio/x-raw ! queue ! fakesink name=a sync=false", out error);
			Gst.ThrowIfError (error, "probe");
			try {
				IntPtr src = Native.gst_bin_get_by_name (p, "src");
				Native.gst_util_set_object_arg (src, "location", file);
				Native.gst_object_unref (src);
				IntPtr vpad = Track (p, "v"), apad = Track (p, "a");
				IntPtr bus = Native.gst_element_get_bus (p);
				Native.gst_element_set_state (p, GstState.Playing);
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 60UL * 1000000000UL, GstMessageType.Eos | GstMessageType.Error);
				Assert.AreNotEqual (IntPtr.Zero, msg);
				Assert.AreEqual (GstMessageType.Eos, Gst.MessageType (msg));
				Native.gst_mini_object_unref (msg);
				Native.gst_object_unref (bus);
				long v = Position (vpad), a = Position (apad);
				TestContext.Progress.WriteLine ("video={0}ms audio={1}ms", v / 1000000, a / 1000000);
				return Math.Abs (v - a) / 1e6;
			} finally {
				Native.gst_element_set_state (p, GstState.Null);
				Native.gst_object_unref (p);
			}
		}

		/// <summary>Fotogramas de vídeo decodificados de verdad (no lo que declara el contenedor).</summary>
		public static int VideoFrames (string file)
		{
			IntPtr error;
			IntPtr p = Native.gst_parse_launch (
				"filesrc name=src ! decodebin ! video/x-raw ! fakesink name=v sync=false", out error);
			Gst.ThrowIfError (error, "frames");
			try {
				IntPtr src = Native.gst_bin_get_by_name (p, "src");
				Native.gst_util_set_object_arg (src, "location", file);
				Native.gst_object_unref (src);
				IntPtr e = Native.gst_bin_get_by_name (p, "v");
				IntPtr pad = Native.gst_element_get_static_pad (e, "sink");
				Native.gst_object_unref (e);
				counts [pad] = 0;
				Native.gst_pad_add_probe (pad, 1 << 4, count, IntPtr.Zero, IntPtr.Zero);
				IntPtr bus = Native.gst_element_get_bus (p);
				Native.gst_element_set_state (p, GstState.Playing);
				IntPtr msg = Native.gst_bus_timed_pop_filtered (bus, 60UL * 1000000000UL, GstMessageType.Eos | GstMessageType.Error);
				Assert.AreEqual (GstMessageType.Eos, Gst.MessageType (msg));
				Native.gst_mini_object_unref (msg);
				Native.gst_object_unref (bus);
				int n;
				counts.TryRemove (pad, out n);
				Native.gst_object_unref (pad);
				return n;
			} finally {
				Native.gst_element_set_state (p, GstState.Null);
				Native.gst_object_unref (p);
			}
		}

		static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, int> counts =
			new System.Collections.Concurrent.ConcurrentDictionary<IntPtr, int> ();
		static readonly Native.PadProbeCallback count = (pad, info, data) => {
			counts.AddOrUpdate (pad, 1, (k, v) => v + 1);
			return Native.PROBE_OK;
		};

		// Fin real del contenido: máximo de (pts + duration) de los buffers que llegan.
		static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, long> ends =
			new System.Collections.Concurrent.ConcurrentDictionary<IntPtr, long> ();
		static readonly Native.PadProbeCallback track = (pad, info, data) => {
			IntPtr buf = System.Runtime.InteropServices.Marshal.PtrToStructure<GstPadProbeInfo> (info).data;
			// GstBuffer: GstMiniObject(64), pool(8), pts(72), dts(80), duration(88)
			long pts = System.Runtime.InteropServices.Marshal.ReadInt64 (buf, 72);
			long dur = System.Runtime.InteropServices.Marshal.ReadInt64 (buf, 88);
			if (pts >= 0 && dur >= 0)
				ends.AddOrUpdate (pad, pts + dur, (k, v) => Math.Max (v, pts + dur));
			return Native.PROBE_OK;
		};

		static IntPtr Track (IntPtr bin, string name)
		{
			IntPtr e = Native.gst_bin_get_by_name (bin, name);
			IntPtr pad = Native.gst_element_get_static_pad (e, "sink");
			Native.gst_object_unref (e);
			ends [pad] = 0;
			Native.gst_pad_add_probe (pad, 1 << 4, track, IntPtr.Zero, IntPtr.Zero);
			return pad;
		}

		static long Position (IntPtr pad)
		{
			long v;
			ends.TryRemove (pad, out v);
			Native.gst_object_unref (pad);
			return v;
		}
	}
}
